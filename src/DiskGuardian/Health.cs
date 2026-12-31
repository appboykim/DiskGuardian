using System;
using System.Collections.Generic;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    enum Verdict { Unknown, Good, Caution, Bad }

    class SmartRow
    {
        public int Id, Current, Worst, Threshold;
        public long Raw;
    }

    // 못 읽은 값은 null 로 두고 화면과 보고서에 N/A 로 적는다.
    class Health
    {
        public Verdict Verdict = Verdict.Unknown;
        public List<string> Reasons = new List<string>();
        public int? Temp, LifeLeft;
        public long? Hours, PowerCycles, Reallocated, Pending, Uncorrectable, CrcErrors, MediaErrors, WrittenBytes;
        public List<SmartRow> Rows = new List<SmartRow>();

        public static string Name(Verdict v) { return v == Verdict.Good ? "정상" : v == Verdict.Caution ? "주의" : v == Verdict.Bad ? "위험" : "확인 불가"; }

        public void Raise(Verdict v, string why)
        {
            if (v > Verdict) Verdict = v;
            Reasons.Add(why);
        }
    }

    static class HealthReader
    {
        public static Health Read(Disk d)
        {
            var none = new Health();
            if (d.Bus == 7) { none.Reasons.Add("USB 연결은 상태 정보를 읽지 않습니다. SATA 나 M.2 로 직접 연결해 확인하세요."); return none; }
            using (SafeFileHandle h = Native.Open(DiskScanner.DevicePath(d.Number), d.Bus == 17 ? 0 : Native.Read | Native.Write, 0))
            {
                if (h.IsInvalid) { none.Reasons.Add(Program.IsAdmin ? "디스크를 열지 못해 상태를 읽지 못했습니다." : "상태를 읽으려면 관리자 권한으로 실행하세요."); return none; }
                if (d.Bus == 17)
                {
                    var dev = new HandleDevice(h);
                    byte[] log = Nvme.Query(dev, 50, 2, 2, 512) ?? Nvme.Query(dev, 49, 2, 2, 512);
                    if (log != null) return ParseNvme(log);
                }
                else
                {
                    byte[] data = Smart(h, 0xD0), limits = Smart(h, 0xD1);
                    if (data != null) return ParseAta(data, limits, d.Model, d.Rotates == true);
                }
            }
            none.Reasons.Add("이 디스크나 드라이버가 상태 정보를 알려주지 않습니다.");
            return none;
        }

        private static void Put(byte[] b, int at, int v) { BitConverter.GetBytes(v).CopyTo(b, at); }

        private static byte[] Smart(SafeFileHandle h, byte feature)
        {
            var i = new byte[33];
            Put(i, 0, 512);
            i[4] = feature; i[5] = 1; i[6] = 1; i[7] = 0x4F; i[8] = 0xC2; i[9] = 0xA0; i[10] = 0xB0;
            var o = new byte[16 + 512];
            int n;
            if (Native.Control(h, Native.SmartReceive, i, o, out n) != 0 || n < 16 + 362 || o[4] != 0) return null;
            var r = new byte[512];
            Array.Copy(o, 16, r, 0, 512);
            return r;
        }

        internal static Health ParseNvme(byte[] b)
        {
            var h = new Health { Verdict = Verdict.Good };
            int warning = b[0], kelvin = BitConverter.ToUInt16(b, 1), spare = b[3], spareLimit = b[4], used = b[5];
            if (kelvin > 0) h.Temp = kelvin - 273;
            h.LifeLeft = Math.Max(0, 100 - used);
            h.WrittenBytes = Big(b, 48, 512000);
            h.PowerCycles = Big(b, 112, 1);
            h.Hours = Big(b, 128, 1);
            h.MediaErrors = Big(b, 160, 1);
            if ((warning & 0x01) != 0 || spare < spareLimit) h.Raise(Verdict.Bad, "예비 영역이 한계 아래입니다 (" + spare + "%)");
            if ((warning & 0x04) != 0) h.Raise(Verdict.Bad, "디스크가 신뢰성 저하를 보고했습니다");
            if ((warning & 0x08) != 0) h.Raise(Verdict.Bad, "읽기 전용 상태로 바뀌었습니다");
            if ((warning & 0x10) != 0) h.Raise(Verdict.Bad, "전원 보호 장치가 고장났습니다");
            if ((warning & 0x02) != 0 || h.Temp >= 70) h.Raise(Verdict.Caution, "온도가 높습니다" + (h.Temp == null ? "" : " (" + h.Temp + "°C)"));
            if (used >= 100) h.Raise(Verdict.Caution, "제조사 보증 수명을 다 썼습니다 (" + used + "%)");
            else if (used >= 90) h.Raise(Verdict.Caution, "수명이 얼마 남지 않았습니다 (" + (100 - used) + "%)");
            if (h.MediaErrors > 0) h.Raise(Verdict.Caution, "데이터 오류 " + h.MediaErrors + "건");
            return h;
        }

        private static long Big(byte[] b, int at, long unit)
        {
            double v = (BitConverter.ToUInt64(b, at) + BitConverter.ToUInt64(b, at + 8) * 18446744073709551616.0) * unit;
            return v >= long.MaxValue ? long.MaxValue : (long)v;
        }

        internal static Health ParseAta(byte[] data, byte[] limits, string model, bool hdd)
        {
            var h = new Health();
            for (int i = 2; i + 12 <= 362; i += 12)
            {
                if (data[i] == 0) continue;
                long raw = 0;
                for (int r = 5; r >= 0; r--) raw = raw << 8 | data[i + 5 + r];
                var row = new SmartRow { Id = data[i], Current = data[i + 3], Worst = data[i + 4], Raw = raw };
                if (limits != null)
                    for (int t = 2; t + 12 <= 362; t += 12) if (limits[t] == row.Id) row.Threshold = limits[t + 1]; // 번호 바로 다음이 임계값
                h.Rows.Add(row);
            }
            if (h.Rows.Count == 0) { h.Reasons.Add("디스크가 빈 상태 정보를 돌려줬습니다."); return h; }

            h.Verdict = Verdict.Good;
            h.Hours = Raw(h, 0x09, 0xFFFFFFFF); // 위쪽 바이트에 다른 값을 넣는 제조사가 있다
            h.PowerCycles = Raw(h, 0x0C, 0xFFFFFFFF);
            h.Reallocated = Raw(h, 0x05, 0xFFFFFFFF);
            h.Pending = Raw(h, 0xC5, 0xFFFFFFFF);
            h.Uncorrectable = Raw(h, 0xC6, 0xFFFFFFFF);
            h.CrcErrors = Raw(h, 0xC7, 0xFFFFFFFF);
            long? temp = Raw(h, 0xC2, 0xFF) ?? Raw(h, 0xBE, 0xFF); // 최저·최고 온도가 함께 들어 있어 맨 아래 바이트만 쓴다
            if (temp > 0 && temp < 120) h.Temp = (int)temp;

            // 수명과 쓰기량은 제조사마다 뜻이 달라 확실한 것만 쓴다
            if (!hdd)
            {
                string m = model.ToUpperInvariant();
                int life = m.Contains("SAMSUNG") ? 0xB1 : m.StartsWith("CT") || m.Contains("CRUCIAL") ? 0xCA : m.Contains("INTEL") ? 0xE9 : 0;
                SmartRow l = Row(h, life);
                if (l != null && l.Current <= 100) h.LifeLeft = l.Current;
                SmartRow w = m.Contains("SAMSUNG") ? Row(h, 0xF1) : null;
                if (w != null) h.WrittenBytes = w.Raw * 512;
            }

            foreach (SmartRow r in h.Rows)
                if (r.Threshold > 0 && r.Threshold < 254 && r.Current > 0 && r.Current <= r.Threshold)
                    h.Raise(Verdict.Bad, "SMART " + r.Id.ToString("X2") + " 항목이 고장 기준에 도달 (" + r.Current + " / 기준 " + r.Threshold + ")");
            if (h.Pending > 0) h.Raise(Verdict.Caution, "읽기 불안정 섹터 " + h.Pending + "개");
            if (h.Uncorrectable > 0) h.Raise(Verdict.Caution, "복구 못 한 섹터 " + h.Uncorrectable + "개");
            if (h.Reallocated > 0) h.Raise(Verdict.Caution, "재할당 섹터 " + h.Reallocated + "개");
            if (h.LifeLeft <= 10) h.Raise(Verdict.Caution, "수명이 얼마 남지 않았습니다 (" + h.LifeLeft + "%)");
            if (h.Temp >= (hdd ? 55 : 70)) h.Raise(Verdict.Caution, "온도가 높습니다 (" + h.Temp + "°C)");
            if (h.CrcErrors > 0) h.Reasons.Add("전송 오류 누적 " + h.CrcErrors + "건. 늘어나면 케이블을 확인하세요.");
            if (limits == null) h.Reasons.Add("고장 기준값을 읽지 못해 섹터와 온도로만 판정했습니다.");
            return h;
        }

        private static SmartRow Row(Health h, int id) { return h.Rows.Find(delegate(SmartRow r) { return r.Id == id; }); }
        private static long? Raw(Health h, int id, long mask) { SmartRow r = Row(h, id); return r == null ? (long?)null : r.Raw & mask; }
    }
}
