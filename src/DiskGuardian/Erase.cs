using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    class EraseException : Exception { public EraseException(string m) : base(m) { } }

    enum EraseMethod { Overwrite1, Overwrite3, NvmeSanitize, SecureErase }
    enum EraseStatus { Complete, Incomplete, Failed, Cancelled }

    class EraseOption
    {
        public EraseMethod Method;
        public string Name = "", Note = "";
        public string Blocked; // null 이면 쓸 수 있음
        public bool Recommended;
    }

    class EraseResult
    {
        public EraseStatus Status = EraseStatus.Failed;
        public EraseMethod Method;
        public string MethodText = "", Message = "", Verify = "하지 않음";
        public DateTime Start, End;
        public long Written, BadBlocks;
        public List<string> Notes = new List<string>();

        public string Title
        {
            get
            {
                return Status == EraseStatus.Complete ? "소거 완료" : Status == EraseStatus.Incomplete ? "소거 불완전" : Status == EraseStatus.Cancelled ? "소거 중단" : "소거 실패";
            }
        }
    }

    class EraseProgress
    {
        public string Phase = "";
        public double Fraction;   // 음수면 장치가 진행률을 알려주지 않음
        public double Speed;      // MB/s, 0 이면 표시하지 않음
        public TimeSpan? Left;
        public bool CanCancel = true;
    }

    class Eraser
    {
        private const int Block = 4 << 20;
        internal const int SampleSize = 64 << 10;
        internal int Samples = 2000;

        public volatile bool Cancel;
        public Action<EraseProgress> Progress = delegate { };

        public static string MethodName(EraseMethod m)
        {
            return m == EraseMethod.Overwrite1 ? "전체 덮어쓰기 1회 (0)" : m == EraseMethod.Overwrite3 ? "전체 덮어쓰기 3회 (FF, 난수, 0)"
                : m == EraseMethod.NvmeSanitize ? "NVMe Sanitize" : "ATA Secure Erase";
        }

        // 디스크에 맞는 방식 목록. 못 쓰는 방식은 이유와 함께 돌려준다.
        public static List<EraseOption> Options(Disk disk, IDevice d, bool pe)
        {
            bool nvme = disk.Bus == 17, sata = disk.Bus == 11 || disk.Bus == 3, hdd = disk.Rotates == true;
            var list = new List<EraseOption>();
            if (nvme)
            {
                int s = Nvme.SanitizeSupport(d);
                list.Add(new EraseOption { Method = EraseMethod.NvmeSanitize, Note = "SSD 가 예비 영역까지 스스로 지웁니다. 시작하면 멈출 수 없습니다.", Blocked = s == 0 ? "이 SSD 는 Sanitize 를 지원하지 않거나 확인되지 않습니다" : null });
            }
            if (sata)
            {
                string why = null;
                int minutes = 0;
                if (!pe) why = "일반 Windows 에서는 막혀 있습니다. PE용으로 실행하세요";
                else
                {
                    AtaSecurity a = AtaSecurity.Read(d);
                    why = a == null ? "디스크 정보를 읽지 못했습니다" : a.Blocked();
                    if (a != null) minutes = a.Minutes;
                }
                list.Add(new EraseOption { Method = EraseMethod.SecureErase, Note = "디스크가 스스로 전체를 지웁니다" + (minutes > 0 ? " (예상 " + minutes + "분)" : "") + ". 끝날 때까지 전원을 끄면 안 됩니다.", Blocked = why });
            }
            string ssd = hdd ? "" : " SSD 의 예비 영역에는 닿지 않습니다.";
            list.Add(new EraseOption { Method = EraseMethod.Overwrite1, Note = "처음부터 끝까지 0으로 쓰고 표본을 읽어 확인합니다." + ssd });
            list.Add(new EraseOption { Method = EraseMethod.Overwrite3, Note = "세 번 쓰므로 시간이 3배 걸립니다." + ssd });
            foreach (EraseOption o in list) o.Name = MethodName(o.Method);
            EraseOption best = hdd ? list.Find(delegate(EraseOption o) { return o.Method == EraseMethod.Overwrite1; }) : list.Find(delegate(EraseOption o) { return o.Blocked == null; });
            best.Recommended = true;
            return list;
        }

        // 실제 디스크 소거. 대상 확인, 볼륨 잠금까지 끝난 뒤에만 쓴다.
        public EraseResult Run(Disk chosen, EraseMethod method)
        {
            var locks = new List<SafeFileHandle>();
            var r = new EraseResult { Method = method, MethodText = MethodName(method), Start = DateTime.Now };
            Native.SetThreadExecutionState(0x80000001); // 절전 방지
            try
            {
                Report("대상 확인", 0);
                Disk now = DiskScanner.Scan(false).Find(delegate(Disk x) { return x.Number == chosen.Number; });
                CheckTarget(chosen, now);
                using (var d = new RawDevice(chosen.Number))
                {
                    // 앞으로 쓰는 것은 모두 이 핸들로 한다. 핸들은 장치에 묶여 있어 도중에 번호가 바뀌어도 다른 디스크로 가지 않는다.
                    d.Info.Path = now.Path;
                    if (d.Info.Identity != chosen.Identity) throw new EraseException("선택한 디스크와 다른 디스크가 연결돼 있습니다. 새로고침 후 다시 고르세요.");
                    foreach (Volume v in now.Volumes) locks.Add(Lock(v));
                    Execute(d, method, r);
                    int n;
                    d.Control(Native.UpdateProperties, null, null, out n);
                }
            }
            catch (EraseException ex) { r.Message = ex.Message; }
            catch (OperationCanceledException) { r.Status = EraseStatus.Cancelled; r.Message = "사용자가 중단했습니다. 일부 데이터가 남아 있을 수 있습니다."; }
            catch (Exception ex) { Program.LogException(ex); r.Message = ex.Message; }
            finally
            {
                foreach (SafeFileHandle h in locks) h.Dispose();
                Native.SetThreadExecutionState(0x80000000);
                r.End = DateTime.Now;
            }
            return r;
        }

        internal static void CheckTarget(Disk chosen, Disk now)
        {
            if (now == null) throw new EraseException("선택한 디스크가 보이지 않습니다. 연결을 확인하고 새로고침하세요.");
            if (now.Identity != chosen.Identity) throw new EraseException("선택한 디스크와 다른 디스크가 연결돼 있습니다. 새로고침 후 다시 고르세요.");
            if (now.Protected.Length > 0) throw new EraseException("보호된 디스크입니다: " + now.Protected);
        }

        private static SafeFileHandle Lock(Volume v)
        {
            string name = v.Letter.Length > 0 ? v.Letter : "문자 없는 파티션";
            SafeFileHandle h = Native.Open(v.Name, Native.Read | Native.Write, 0);
            if (h.IsInvalid) throw new EraseException(name + " 볼륨을 열지 못했습니다. " + Native.Message(Marshal.GetLastWin32Error()));
            int e = 0;
            for (int i = 0; i < 10; i++)
            {
                e = Native.Control(h, Native.LockVolume);
                if (e == 0) break;
                Thread.Sleep(300);
            }
            if (e == 0) e = Native.Control(h, Native.DismountVolume);
            if (e == 0) return h;
            h.Dispose();
            throw new EraseException(name + " 를 다른 프로그램이 쓰고 있습니다. 열린 파일과 탐색기 창을 닫고 다시 시도하세요.");
        }

        internal void Execute(IDevice d, EraseMethod m, EraseResult r)
        {
            if (m == EraseMethod.NvmeSanitize) Sanitize(d, r);
            else if (m == EraseMethod.SecureErase) SecureErase(d, r);
            else Overwrite(d, m, r);
        }

        private void Report(string phase, double f) { Progress(new EraseProgress { Phase = phase, Fraction = f }); }
        private void Stop() { if (Cancel) throw new OperationCanceledException(); }

        // ---------------- 덮어쓰기 ----------------
        private void Overwrite(IDevice d, EraseMethod m, EraseResult r)
        {
            Stop();
            int n, e = d.Control(Native.DeleteLayout, null, null, out n);
            if (e != 0) r.Notes.Add("파티션 표를 미리 지우지 못해 덮어쓰기로 지웠습니다.");
            int passes = m == EraseMethod.Overwrite3 ? 3 : 1;
            using (var buf = new AlignedBuffer(Block))
                for (int p = 0; p < passes; p++)
                {
                    var data = new byte[Block];
                    if (passes == 3 && p == 0) for (int i = 0; i < data.Length; i++) data[i] = 0xFF;
                    if (passes == 3 && p == 1) using (var rng = new RNGCryptoServiceProvider()) rng.GetBytes(data);
                    buf.Fill(data);
                    WritePass(d, buf, r, p, passes);
                }
            VerifyZero(d, r);
            if (r.BadBlocks > 0)
            {
                r.Status = EraseStatus.Incomplete;
                r.Message = "쓰지 못한 곳이 " + r.BadBlocks + "군데 있습니다. 이 디스크는 물리적으로 파기하는 것이 안전합니다.";
            }
        }

        private void WritePass(IDevice d, AlignedBuffer buf, EraseResult r, int pass, int passes)
        {
            string phase = passes == 1 ? "덮어쓰는 중" : "덮어쓰는 중 " + (pass + 1) + "/" + passes;
            var clock = Stopwatch.StartNew();
            double shown = -1, lastTime = 0, speed = 0;
            long lastPos = 0;
            for (long pos = 0; pos < d.Size; )
            {
                Stop();
                int len = (int)Math.Min(Block, d.Size - pos);
                int e = d.Transfer(true, pos, buf.Ptr, len);
                if (e != 0) WriteSmall(d, buf, pos, len, r, e); else r.Written += len;
                pos += len;
                double t = clock.Elapsed.TotalSeconds;
                if (t - shown < 0.25 && pos < d.Size) continue;
                shown = t;
                if (t - lastTime >= 2 || speed == 0) { speed = (pos - lastPos) / 1e6 / Math.Max(0.001, t - lastTime); lastTime = t; lastPos = pos; }
                double left = (d.Size - pos + (double)d.Size * (passes - pass - 1)) / Math.Max(1, pos / Math.Max(0.001, t));
                Progress(new EraseProgress { Phase = phase, Fraction = (pass + (double)pos / d.Size) / passes, Speed = speed, Left = TimeSpan.FromSeconds(left) });
            }
        }

        // 큰 덩어리가 실패하면 작게 나눠 쓸 수 있는 곳은 모두 쓴다
        private void WriteSmall(IDevice d, AlignedBuffer buf, long pos, int len, EraseResult r, int first)
        {
            if (Gone(first)) throw new EraseException("소거 중 디스크 연결이 끊겼습니다. " + Native.Message(first));
            if (first == 5 || first == 19) throw new EraseException("쓰기가 거부됐습니다. " + Native.Message(first));
            int step = Math.Max(4096, d.Sector);
            for (int o = 0; o < len; )
            {
                Stop();
                int l = Math.Min(step, len - o);
                int e = d.Transfer(true, pos + o, buf.Ptr, l);
                if (Gone(e)) throw new EraseException("소거 중 디스크 연결이 끊겼습니다. " + Native.Message(e));
                if (e != 0) { if (++r.BadBlocks >= 10000) throw new EraseException("쓰기 오류가 너무 많아 멈췄습니다. 디스크 고장으로 보입니다."); }
                else r.Written += l;
                o += l;
            }
        }

        private static bool Gone(int e) { return e == 2 || e == 6 || e == 21 || e == 55 || e == 433 || e == 1167 || e == 1617; }

        private List<long> SamplePlaces(IDevice d)
        {
            var l = new List<long>();
            long slots = d.Size / SampleSize;
            int count = (int)Math.Min(Samples, slots);
            var rnd = new Random();
            for (int i = 0; i < count; i++)
            {
                long a = slots * i / count, b = slots * (i + 1) / count; // 고르게 나눈 구간마다 한 곳
                l.Add((i == 0 ? 0 : i == count - 1 ? slots - 1 : a + (long)(rnd.NextDouble() * (b - a))) * SampleSize);
            }
            return l;
        }

        private void VerifyZero(IDevice d, EraseResult r)
        {
            List<long> places = SamplePlaces(d);
            int wrong = 0, unread = 0;
            var data = new byte[SampleSize];
            using (var buf = new AlignedBuffer(SampleSize))
                for (int i = 0; i < places.Count; i++)
                {
                    Stop();
                    if (d.Transfer(false, places[i], buf.Ptr, SampleSize) != 0) unread++;
                    else
                    {
                        Marshal.Copy(buf.Ptr, data, 0, SampleSize);
                        if (Uniform(data) != 0) wrong++;
                    }
                    if (i % 20 == 0) Report("확인하는 중", (double)i / places.Count);
                }
            r.Verify = string.Format("표본 {0:N0}곳 읽음, 0이 아닌 곳 {1}, 못 읽은 곳 {2}", places.Count, wrong, unread);
            r.Status = EraseStatus.Complete;
            if (wrong + unread == 0) return;
            r.Status = EraseStatus.Incomplete;
            r.Message = "덮어쓴 뒤 확인에서 문제가 있었습니다. 데이터가 남아 있을 수 있습니다.";
        }

        // 모두 같은 바이트면 그 값, 아니면 -1
        private static int Uniform(byte[] b)
        {
            for (int i = 1; i < b.Length; i++) if (b[i] != b[0]) return -1;
            return b[0];
        }

        // ---------------- 장치 명령 ----------------
        // 지우기 전 표본의 지문을 남겨 두고, 끝난 뒤 같은 내용이 하나라도 남았는지 본다
        private Dictionary<long, string> Fingerprints(IDevice d, IEnumerable<long> places, out int unread)
        {
            var r = new Dictionary<long, string>();
            unread = 0;
            var data = new byte[SampleSize];
            using (var sha = new SHA256CryptoServiceProvider())
            using (var buf = new AlignedBuffer(SampleSize))
                foreach (long p in places)
                {
                    if (d.Transfer(false, p, buf.Ptr, SampleSize) != 0) { unread++; continue; }
                    Marshal.Copy(buf.Ptr, data, 0, SampleSize);
                    if (Uniform(data) < 0) r[p] = Convert.ToBase64String(sha.ComputeHash(data));
                }
            return r;
        }

        private void CompareAfter(IDevice d, Dictionary<long, string> before, EraseResult r)
        {
            Report("확인하는 중", -1);
            if (before.Count == 0) { r.Verify = "지우기 전 표본이 모두 빈 영역이라 비교하지 못함"; return; }
            int unread, same = 0;
            Dictionary<long, string> after = Fingerprints(d, before.Keys, out unread);
            foreach (var p in after) if (before[p.Key] == p.Value) same++;
            r.Verify = string.Format("데이터가 있던 표본 {0:N0}곳 비교, 그대로 남은 곳 {1}, 못 읽은 곳 {2}", before.Count, same, unread);
            if (same > 0) { r.Status = EraseStatus.Incomplete; r.Message = "명령은 끝났지만 이전 데이터가 남아 있습니다."; }
            else if (unread > 0) { r.Status = EraseStatus.Incomplete; r.Message = "명령은 끝났지만 일부를 읽지 못해 확인을 마치지 못했습니다."; }
        }

        // 오래 걸리는 명령을 다른 스레드에서 보내고 그동안 진행 상황을 알린다
        private void Wait(string phase, Func<double> fraction, Action send)
        {
            Exception error = null;
            var t = new Thread(delegate() { try { send(); } catch (Exception ex) { error = ex; } });
            t.IsBackground = true;
            t.Start();
            do Progress(new EraseProgress { Phase = phase, Fraction = fraction(), CanCancel = false });
            while (!t.Join(500));
            if (error != null) throw error;
        }

        private void Sanitize(IDevice d, EraseResult r)
        {
            int support = Nvme.SanitizeSupport(d);
            if (support == 0) throw new EraseException("이 SSD 는 Sanitize 를 지원하지 않거나 확인되지 않습니다.");
            bool block = (support & 2) != 0;
            r.MethodText = "NVMe Sanitize (" + (block ? "Block Erase" : "Crypto Erase") + ")";
            Report("지우기 전 표본 읽는 중", 0);
            int unread;
            Dictionary<long, string> before = Fingerprints(d, SamplePlaces(d), out unread);
            Stop();
            int e = 0;
            Wait("Sanitize 진행 중", delegate { return -1; }, delegate { e = Nvme.Sanitize(d, block, 4 * 3600); });
            if (e != 0) throw new EraseException("Sanitize 명령이 실패했습니다. " + Native.Message(e) + " Windows 11 이나 최신 PE 에서 다시 시도하세요.");
            // 명령이 먼저 돌아오는 드라이버가 있어 장치가 끝났다고 할 때까지 기다린다
            int[] s = Nvme.SanitizeStatus(d);
            var clock = Stopwatch.StartNew();
            while (s != null && s[1] == 2)
            {
                if (clock.Elapsed.TotalHours > 4) throw new EraseException("Sanitize 가 끝나지 않았습니다. PC 를 켜 둔 채 새로고침해 확인하세요.");
                Progress(new EraseProgress { Phase = "Sanitize 진행 중", Fraction = s[0] / 65536.0, CanCancel = false });
                Thread.Sleep(500);
                s = Nvme.SanitizeStatus(d);
            }
            if (s != null && s[1] == 3) throw new EraseException("SSD 가 Sanitize 실패를 보고했습니다.");
            if (s != null && (s[1] == 1 || s[1] == 4)) { r.Status = EraseStatus.Complete; r.Notes.Add("SSD 가 Sanitize 완료를 보고했습니다."); }
            else { r.Status = EraseStatus.Incomplete; r.Message = "명령은 받아들여졌지만 SSD 의 완료 보고를 확인하지 못했습니다."; }
            CompareAfter(d, before, r);
        }

        private void SecureErase(IDevice d, EraseResult r)
        {
            AtaSecurity a = AtaSecurity.Read(d);
            if (a == null) throw new EraseException("디스크 정보를 읽지 못했습니다.");
            if (a.Blocked() != null) throw new EraseException(a.Blocked() + ".");
            Report("지우기 전 표본 읽는 중", 0);
            int unread;
            Dictionary<long, string> before = Fingerprints(d, SamplePlaces(d), out unread);
            Stop();

            var pw = new byte[512];
            System.Text.Encoding.ASCII.GetBytes(Ata.WindowsPassword).CopyTo(pw, 2);
            string fail = Ata.Send(d, Ata.SetPassword, pw, true, 30);
            if (fail == null)
            {
                fail = Ata.Send(d, Ata.ErasePrepare, null, true, 30);
                if (fail == null)
                {
                    uint limit = a.Minutes > 0 ? (uint)(a.Minutes * 60 * 2 + 1800) : 24 * 3600;
                    var clock = Stopwatch.StartNew();
                    Wait("Secure Erase 진행 중 (예상 시간 기준)", delegate { return a.Minutes > 0 ? Math.Min(0.99, clock.Elapsed.TotalMinutes / a.Minutes) : -1; },
                        delegate { fail = Ata.Send(d, Ata.EraseUnit, pw, true, limit); });
                }
            }
            AtaSecurity now = AtaSecurity.Read(d);
            if (now == null || now.Enabled)
            {
                Ata.Send(d, Ata.DisablePassword, pw, true, 30);
                now = AtaSecurity.Read(d);
            }
            string locked = now == null || now.Enabled ? " 디스크에 임시 암호가 남아 있을 수 있습니다. 암호: " + Ata.WindowsPassword : "";
            if (fail != null) throw new EraseException("Secure Erase 가 실패했습니다. " + fail + locked);
            if (locked.Length > 0) r.Notes.Add(locked.Trim());
            r.Status = EraseStatus.Complete;
            r.Notes.Add("디스크가 Secure Erase 를 오류 없이 마쳤습니다.");
            CompareAfter(d, before, r);
        }
    }
}
