using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DiskGuardian
{
    // 실제 디스크를 건드리지 않는 시험. 소거는 메모리에 만든 가짜 디스크로만 한다.
    class FakeDisk : IDevice
    {
        public byte[] Data = new byte[24 << 20];
        public HashSet<long> BadSectors = new HashSet<long>();   // 쓰기 실패하는 4KB 칸
        public long GoneAfter = long.MaxValue, StuckAt = -1;     // StuckAt: 써도 바뀌지 않는 칸
        public Action<long> OnWrite = delegate { };
        public List<string> Log = new List<string>();
        // ATA
        public bool Security = true, Frozen, FailErase, HoldPassword, EraseDoesNothing;
        private bool enabled, prepared;
        // NVMe
        public int SaniCap = 3, SanitizeError, SanitizeEnd = 1, Polls;

        public FakeDisk() { new Random(7).NextBytes(Data); }
        public long Size { get { return Data.Length; } }
        public int Sector { get { return 512; } }
        public void Dispose() { }

        public int Transfer(bool write, long at, IntPtr buf, int len)
        {
            if (at < 0 || at + len > Size || at % 512 != 0 || len % 512 != 0) return 87;
            if (!write) { Marshal.Copy(Data, (int)at, buf, len); return 0; }
            OnWrite(at);
            if (at >= GoneAfter) return 1167;
            for (long s = at / 4096; s < (at + len + 4095) / 4096; s++) if (BadSectors.Contains(s)) return 1117;
            var keep = new byte[4096];
            if (StuckAt >= 0) Array.Copy(Data, StuckAt * 4096, keep, 0, 4096);
            Marshal.Copy(buf, Data, (int)at, len);
            if (StuckAt >= 0) Array.Copy(keep, 0, Data, StuckAt * 4096, 4096);
            return 0;
        }

        public int Control(uint code, byte[] i, byte[] o, out int n)
        {
            n = o == null ? 0 : o.Length;
            if (code == Native.DeleteLayout) { Log.Add("layout"); return 0; }
            if (code == Native.ReinitializeMedia)
            {
                Log.Add("sanitize" + BitConverter.ToInt32(i, 12));
                if (SanitizeError != 0) return SanitizeError;
                Array.Clear(Data, 0, Data.Length);
                return 0;
            }
            if (code == Native.StorageQueryProperty)
            {
                Array.Copy(i, o, 48);
                if (i[12] == 1) { BitConverter.GetBytes(SaniCap).CopyTo(o, 48 + 328); return 0; }
                BitConverter.GetBytes((ushort)30000).CopyTo(o, 48);
                o[48 + 2] = (byte)(Polls-- > 0 ? 2 : SanitizeEnd);
                return 0;
            }
            if (code != Native.AtaPassThrough) return 1;
            int head = BitConverter.ToUInt16(i, 0), task = head - 8;
            Array.Copy(i, o, head);
            byte cmd = i[task + 6];
            o[task] = 0; o[task + 6] = 0x50;
            string pw = i.Length >= head + 34 ? Encoding.ASCII.GetString(i, head + 2, 32).TrimEnd('\0') : "";
            bool bad = false;
            if (cmd == Ata.Identify)
            {
                BitConverter.GetBytes((ushort)((Security ? 1 : 0) | (enabled ? 2 : 0) | (Frozen ? 8 : 0))).CopyTo(o, head + 256);
                BitConverter.GetBytes((ushort)4).CopyTo(o, head + 178);
                return 0;
            }
            Log.Add(cmd.ToString("X2"));
            if (cmd == Ata.SetPassword) { bad = pw != Ata.WindowsPassword || Frozen; enabled = !bad; }
            else if (cmd == Ata.ErasePrepare) prepared = true;
            else if (cmd == Ata.EraseUnit)
            {
                bad = !prepared || !enabled || pw != Ata.WindowsPassword || FailErase;
                if (!bad) { if (!EraseDoesNothing) Array.Clear(Data, 0, Data.Length); enabled = false; }
            }
            else if (cmd == Ata.DisablePassword) { bad = HoldPassword; if (!bad) enabled = false; }
            if (bad) { o[task] = 4; o[task + 6] = 0x51; }
            return 0;
        }

        public bool AllZero { get { foreach (byte b in Data) if (b != 0) return false; return true; } }
    }

    static class Tests
    {
        static int failed;
        static void Is(string name, bool ok, string info)
        {
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + name + (string.IsNullOrEmpty(info) ? "" : "  [" + info + "]"));
            if (!ok) failed++;
        }

        static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Program.DataDir = Path.Combine(Path.GetTempPath(), "dg-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Program.DataDir);
            try
            {
                string only = args.Length == 0 ? "all" : args[0];
                if (only == "all" || only == "logic") { HealthTests(); TargetTests(); OverwriteTests(); SanitizeTests(); SecureEraseTests(); ReportTests(); }
                if (only == "all" || only == "system") ScanTests();
                if (only == "all" || only == "bench") BenchTests();
            }
            finally { Directory.Delete(Program.DataDir, true); }
            Console.WriteLine(failed == 0 ? "모두 통과" : failed + "개 실패");
            return failed;
        }

        // ---------------- 상태 판정 ----------------
        static byte[] Attr(params long[] v) // 번호, 현재, 최악, 원시값 순서
        {
            var b = new byte[512];
            for (int i = 0; i < v.Length; i += 4)
            {
                int at = 2 + i / 4 * 12;
                b[at] = (byte)v[i]; b[at + 3] = (byte)v[i + 1]; b[at + 4] = (byte)v[i + 2];
                for (int r = 0; r < 6; r++) b[at + 5 + r] = (byte)(v[i + 3] >> (8 * r));
            }
            return b;
        }
        static byte[] Limit(params int[] v) { var b = new byte[512]; for (int i = 0; i < v.Length; i += 2) { b[2 + i / 2 * 12] = (byte)v[i]; b[3 + i / 2 * 12] = (byte)v[i + 1]; } return b; }

        static void HealthTests()
        {
            Health h = HealthReader.ParseAta(Attr(5, 100, 100, 0, 9, 90, 90, 0x7B0000001234, 0xC2, 64, 50, 0x002D00140024, 0xC5, 100, 100, 0), Limit(5, 10, 9, 0), "ST2000DM006", true);
            Is("정상 HDD", h.Verdict == Verdict.Good && h.Temp == 36 && h.Hours == 0x1234, h.Temp + "도 " + h.Hours + "시간");
            h = HealthReader.ParseAta(Attr(5, 9, 9, 500), Limit(5, 10), "X", true);
            Is("임계값 도달은 위험", h.Verdict == Verdict.Bad, h.Reasons[0]);
            h = HealthReader.ParseAta(Attr(5, 100, 100, 0, 0xC5, 100, 100, 8), Limit(5, 10), "X", true);
            Is("불안정 섹터는 주의", h.Verdict == Verdict.Caution, h.Reasons[0]);
            h = HealthReader.ParseAta(new byte[512], null, "X", true);
            Is("빈 SMART 는 확인 불가", h.Verdict == Verdict.Unknown && h.Temp == null, "");
            h = HealthReader.ParseAta(Attr(0xB1, 87, 87, 200, 0xF1, 99, 99, 2000000000), Limit(5, 10), "Samsung SSD 860 EVO", false);
            Is("삼성 SSD 수명과 쓰기량", h.LifeLeft == 87 && h.WrittenBytes == 1024000000000L, "");

            var n = new byte[512];
            BitConverter.GetBytes((ushort)313).CopyTo(n, 1); n[3] = 100; n[4] = 10; n[5] = 7; n[48] = 100; n[128] = 50;
            h = HealthReader.ParseNvme(n);
            Is("정상 NVMe", h.Verdict == Verdict.Good && h.Temp == 40 && h.LifeLeft == 93 && h.WrittenBytes == 51200000 && h.Hours == 50, "");
            n[0] = 4; Is("NVMe 신뢰성 경고는 위험", HealthReader.ParseNvme(n).Verdict == Verdict.Bad, "");
            n[0] = 0; n[5] = 130; h = HealthReader.ParseNvme(n);
            Is("NVMe 수명 초과는 주의", h.Verdict == Verdict.Caution && h.LifeLeft == 0, h.Reasons[0]);
        }

        // ---------------- 대상 보호 ----------------
        static Disk D(int n, string serial) { return new Disk { Number = n, Model = "M", Serial = serial, Size = 1000, Bus = 11, Path = "p" + serial }; }
        static bool Throws(Action a) { try { a(); return false; } catch (EraseException) { return true; } }

        static void TargetTests()
        {
            Is("같은 디스크는 통과", !Throws(delegate { Eraser.CheckTarget(D(3, "A1"), D(3, "A1")); }), "");
            Is("같은 번호의 다른 디스크는 차단", Throws(delegate { Eraser.CheckTarget(D(3, "A1"), D(3, "B2")); }), "");
            Is("사라진 디스크는 차단", Throws(delegate { Eraser.CheckTarget(D(3, "A1"), null); }), "");
            Disk p = D(3, "A1"); p.Protected = "x";
            Is("그사이 보호된 디스크는 차단", Throws(delegate { Eraser.CheckTarget(D(3, "A1"), p); }), "");

            var disks = new List<Disk> { D(0, "WIN"), D(1, "USB"), D(2, "EXE"), D(3, "BOOTWIM") };
            var vols = new List<Volume> {
                new Volume { Letter = "C:", Disks = new List<int> { 0 }, HasWindows = true }, new Volume { Letter = "D:", Disks = new List<int> { 1 } },
                new Volume { Letter = "E:", Disks = new List<int> { 2 } }, new Volume { Letter = "F:", Disks = new List<int> { 3 }, HasPeImage = true } };
            // 시험 PC 의 Windows 드라이브 문자와 겹치지 않게 바꾼다
            string sys = Environment.SystemDirectory.Substring(0, 2);
            foreach (Volume v in vols) if (v.Letter == sys) v.Letter = "Q:";
            DiskScanner.ProtectPe(disks, vols, "d:", "E:");
            Is("PE: Windows 디스크는 소거 가능", disks[0].Protected == "", disks[0].Protected);
            Is("PE: 부팅 매체, 프로그램, boot.wim 디스크는 차단", disks[1].Protected != "" && disks[2].Protected != "" && disks[3].Protected != "", "");

            Is("확인 입력은 시리얼 끝 4자리", EraseDialog.Code(new Disk { Serial = "WD-1234 ABCD" }) == "ABCD", "");
            Is("시리얼이 없으면 용량", EraseDialog.Code(new Disk { Serial = "", Size = 500107862016 }) == "500", "");
        }

        // ---------------- 소거 ----------------
        static EraseResult Go(FakeDisk d, EraseMethod m, Eraser e)
        {
            var r = new EraseResult { Method = m, MethodText = Eraser.MethodName(m) };
            try { e.Execute(d, m, r); }
            catch (EraseException ex) { r.Status = EraseStatus.Failed; r.Message = ex.Message; }
            catch (OperationCanceledException) { r.Status = EraseStatus.Cancelled; }
            return r;
        }

        static void OverwriteTests()
        {
            var d = new FakeDisk { Data = new byte[(9 << 20) + 512 * 3] };
            new Random(1).NextBytes(d.Data);
            EraseResult r = Go(d, EraseMethod.Overwrite1, new Eraser());
            Is("1회 덮어쓰기, 끝 조각까지 0", r.Status == EraseStatus.Complete && d.AllZero && r.Written == d.Size, r.Verify);

            d = new FakeDisk();
            var first = new List<byte>();
            d.OnWrite = delegate(long at) { if (at == 4 << 20) first.Add(d.Data[0]); };
            r = Go(d, EraseMethod.Overwrite3, new Eraser());
            Is("3회 덮어쓰기는 실제로 세 번", r.Status == EraseStatus.Complete && d.AllZero && r.Written == d.Size * 3 && first.Count == 3 && first[0] == 0xFF && first[2] == 0, "");

            d = new FakeDisk(); d.BadSectors.Add(1500);
            r = Go(d, EraseMethod.Overwrite1, new Eraser());
            Is("못 쓴 곳이 있으면 불완전", r.Status == EraseStatus.Incomplete && r.BadBlocks == 1 && r.Written == d.Size - 4096, r.Message);

            d = new FakeDisk { StuckAt = 0 };
            r = Go(d, EraseMethod.Overwrite1, new Eraser());
            Is("썼지만 안 바뀐 곳을 찾아냄", r.Status == EraseStatus.Incomplete, r.Verify);

            d = new FakeDisk { GoneAfter = 8 << 20 };
            r = Go(d, EraseMethod.Overwrite1, new Eraser());
            Is("도중에 뽑히면 실패", r.Status == EraseStatus.Failed, r.Message);

            d = new FakeDisk(); var e = new Eraser();
            d.OnWrite = delegate(long at) { if (at >= 8 << 20) e.Cancel = true; };
            r = Go(d, EraseMethod.Overwrite1, e);
            Is("취소하면 중단으로 기록", r.Status == EraseStatus.Cancelled && !d.AllZero, r.Title);
        }

        static void SanitizeTests()
        {
            var d = new FakeDisk { Polls = 2 };
            EraseResult r = Go(d, EraseMethod.NvmeSanitize, new Eraser());
            Is("Sanitize 완료 보고까지 기다림", r.Status == EraseStatus.Complete && d.AllZero && d.Log[0] == "sanitize1" && d.Polls < 0, r.MethodText + ", " + r.Verify);
            d = new FakeDisk { SaniCap = 1 };
            r = Go(d, EraseMethod.NvmeSanitize, new Eraser());
            Is("Block 미지원이면 Crypto", r.MethodText.Contains("Crypto") && d.Log[0] == "sanitize2", "");
            d = new FakeDisk { SaniCap = 0 };
            Is("미지원 SSD 에는 명령을 보내지 않음", Go(d, EraseMethod.NvmeSanitize, new Eraser()).Status == EraseStatus.Failed && d.Log.Count == 0, "");
            d = new FakeDisk { SanitizeError = 50 };
            Is("Windows 가 거부하면 실패", Go(d, EraseMethod.NvmeSanitize, new Eraser()).Status == EraseStatus.Failed, "");
            d = new FakeDisk { SanitizeEnd = 3 };
            Is("SSD 가 실패를 보고하면 실패", Go(d, EraseMethod.NvmeSanitize, new Eraser()).Status == EraseStatus.Failed, "");
            d = new FakeDisk { SanitizeEnd = 0 };
            Is("완료 보고가 없으면 불완전", Go(d, EraseMethod.NvmeSanitize, new Eraser()).Status == EraseStatus.Incomplete, "");
        }

        static void SecureEraseTests()
        {
            var d = new FakeDisk();
            EraseResult r = Go(d, EraseMethod.SecureErase, new Eraser());
            Is("Secure Erase 순서 F1, F3, F4", r.Status == EraseStatus.Complete && d.AllZero && string.Join(",", d.Log.ToArray()) == "F1,F3,F4", r.Verify);
            d = new FakeDisk { Frozen = true };
            r = Go(d, EraseMethod.SecureErase, new Eraser());
            Is("Frozen 이면 명령을 보내지 않음", r.Status == EraseStatus.Failed && d.Log.Count == 0, r.Message);
            d = new FakeDisk { FailErase = true };
            r = Go(d, EraseMethod.SecureErase, new Eraser());
            Is("실패하면 암호를 풀어 놓음", r.Status == EraseStatus.Failed && d.Log[d.Log.Count - 1] == "F6" && !r.Message.Contains(Ata.WindowsPassword), "");
            d = new FakeDisk { FailErase = true, HoldPassword = true };
            r = Go(d, EraseMethod.SecureErase, new Eraser());
            Is("암호가 남으면 알려줌", r.Message.Contains(Ata.WindowsPassword), "");
            d = new FakeDisk { EraseDoesNothing = true };
            r = Go(d, EraseMethod.SecureErase, new Eraser());
            Is("성공이라 해도 데이터가 남으면 불완전", r.Status == EraseStatus.Incomplete, r.Verify);

            var ssd = new Disk { Bus = 11, Rotates = false };
            List<EraseOption> o = Eraser.Options(ssd, new FakeDisk(), false);
            Is("일반 Windows 에서는 Secure Erase 사용 불가", o[0].Blocked != null && o[1].Recommended, o[0].Blocked);
            o = Eraser.Options(ssd, new FakeDisk(), true);
            Is("PE 에서는 Secure Erase 추천", o[0].Blocked == null && o[0].Recommended, o[0].Note);
        }

        static void ReportTests()
        {
            var d = new Disk { Model = "<b>SSD", Serial = "S1", Bus = 11, Rotates = false, Size = 1000 };
            var r = new EraseResult { Method = EraseMethod.Overwrite1, MethodText = "전체 덮어쓰기 1회 (0)", Status = EraseStatus.Complete };
            string html = Report.ForErase(d, r).BuildHtml(), text = Report.ForErase(d, r).BuildText();
            Is("보고서 글자 처리", html.Contains("&lt;b&gt;SSD") && !html.Contains("<b>SSD"), "");
            Is("SSD 덮어쓰기는 완전 소거가 아니라고 적음", text.Contains("완전 소거를 뜻하지 않습니다"), "");
            Is("못 읽은 값은 N/A", Report.ForDisk(d).BuildText().Contains("온도: N/A"), "");
        }

        // ---------------- 이 PC 에서 읽기만 하는 시험 ----------------
        static void ScanTests()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            List<Disk> l = DiskScanner.Scan(true);
            string sys = Environment.SystemDirectory.Substring(0, 2);
            Disk win = l.Find(delegate(Disk d) { return d.Letters.Contains(sys); });
            Is("Windows 디스크를 찾아 보호", win != null && win.Protected.Length > 0, win == null ? "" : win.Protected);
            Console.WriteLine("      읽는 데 " + clock.ElapsedMilliseconds + "ms");
            foreach (Disk d in l)
                Console.WriteLine("      " + d.Number + " " + d.Model + " / " + d.Kind + " / " + Disk.SizeText(d.Size) + " / " + d.Letters + " / " + Health.Name(d.Health.Verdict) + " " + d.Health.Temp + "C / 보호: " + (d.Protected.Length > 0 ? d.Protected : "없음"));
        }

        static void BenchTests()
        {
            var b = new Bench { SecondsPerTest = 2 };
            string dir = Program.DataDir;
            BenchResult r = b.Run(dir, 256L << 20);
            Is("속도 측정", r.SeqRead > 0 && r.SeqWrite > 0 && r.RandRead > 0 && r.RandWrite > 0, BenchResult.Text(r.SeqRead) + ", " + BenchResult.Text(r.SeqWrite) + ", " + BenchResult.Text(r.RandRead) + ", " + BenchResult.Text(r.RandWrite));
            Is("임시 파일을 지움", Directory.GetFiles(dir, "*.tmp").Length == 0, "");
            b = new Bench { SecondsPerTest = 2, Cancel = true };
            bool stopped = false;
            try { b.Run(dir, 256L << 20); } catch (OperationCanceledException) { stopped = true; }
            Is("측정 취소", stopped && Directory.GetFiles(dir, "*.tmp").Length == 0, "");
        }
    }
}
