using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace DiskGuardian
{
    class Volume
    {
        public string Name = "";      // \\?\Volume{...} (끝 역슬래시 없음)
        public string Letter = "";    // "C:" 또는 빈 문자열
        public string Label = "";
        public long Size, Free;
        public bool HasWindows, HasPeImage;
        public List<int> Disks = new List<int>();
    }

    class Disk
    {
        public int Number;
        public string Model = "", Serial = "", Firmware = "", Path = "";
        public int Bus;
        public long Size;
        public int Sector = 512;
        public bool? Rotates;
        public List<Volume> Volumes = new List<Volume>();
        // 비어 있지 않으면 소거를 막는 이유
        public string Protected = "";
        public bool HasWindows;
        public Health Health = new Health();
        public BenchResult Bench;

        public string Kind
        {
            get
            {
                if (Bus == 17) return "NVMe SSD";
                if (Bus == 7) return "USB";
                if (Bus == 12 || Bus == 13) return "메모리 카드";
                string bus = Bus == 11 || Bus == 3 ? "SATA " : "";
                if (Rotates == true) return bus + "HDD";
                if (Rotates == false) return bus + "SSD";
                return bus + "디스크";
            }
        }

        public string Letters
        {
            get
            {
                var l = new List<string>();
                foreach (Volume v in Volumes) if (v.Letter.Length > 0) l.Add(v.Letter);
                l.Sort();
                return string.Join(" ", l.ToArray());
            }
        }

        // 소거 직전에 같은 장치인지 대조하는 값. 디스크 번호는 다시 꽂으면 바뀌므로 넣지 않는다.
        public string Identity { get { return Model + "|" + Serial + "|" + Firmware + "|" + Size + "|" + Bus + "|" + Path.ToLowerInvariant(); } }

        public static string SizeText(long b)
        {
            if (b >= 1000000000000L) return (b / 1e12).ToString("0.##") + " TB";
            if (b >= 1000000000L) return (b / 1e9).ToString("0") + " GB";
            return (b / 1e6).ToString("0") + " MB";
        }
    }

    static class DiskScanner
    {
        public static List<Disk> Scan(bool withHealth)
        {
            var disks = new List<Disk>();
            for (int n = 0; n < 64; n++)
            {
                using (SafeFileHandle h = Native.Open(DevicePath(n), 0, 0))
                {
                    if (h.IsInvalid) continue;
                    Disk d = Describe(h, n);
                    if (d != null) disks.Add(d);
                }
            }
            List<Volume> volumes = Volumes();
            foreach (Volume v in volumes)
                foreach (Disk d in disks)
                    if (v.Disks.Contains(d.Number)) { d.Volumes.Add(v); d.HasWindows |= v.HasWindows; }
            if (Env.IsPe) ProtectPe(disks, volumes, Env.PeBootDrive(), Env.ExeDrive());
            else Protect(disks, volumes);
            if (withHealth) foreach (Disk d in disks) d.Health = HealthReader.Read(d);
            return disks;
        }

        public static string DevicePath(int n) { return @"\\.\PhysicalDrive" + n; }

        // 이미 연 핸들로 장치 정보를 읽는다. 소거 때는 실제로 쓸 핸들을 넘겨 대조한다.
        public static Disk Describe(SafeFileHandle h, int number)
        {
            var d = new Disk { Number = number };
            var o = new byte[2048];
            int n;
            if (Native.Control(h, Native.StorageQueryProperty, new byte[12], o, out n) != 0 || n < 36) return null;
            string vendor = Ascii(o, 12), product = Ascii(o, 16);
            d.Model = (vendor + " " + product).Trim();
            if (d.Model.Length == 0) d.Model = "이름 없는 디스크";
            d.Firmware = Ascii(o, 20);
            d.Serial = Ascii(o, 24).TrimEnd('.');
            d.Bus = BitConverter.ToInt32(o, 28);

            var g = new byte[256];
            if (Native.Control(h, Native.DiskGeometryEx, null, g, out n) == 0 && n >= 32)
            {
                d.Sector = BitConverter.ToInt32(g, 20);
                d.Size = BitConverter.ToInt64(g, 24);
            }
            var q = new byte[12];
            q[0] = 7; // StorageDeviceSeekPenaltyProperty
            var p = new byte[12];
            if (Native.Control(h, Native.StorageQueryProperty, q, p, out n) == 0 && n >= 9) d.Rotates = p[8] != 0;
            return d;
        }

        private static string Ascii(byte[] b, int field)
        {
            int at = BitConverter.ToInt32(b, field);
            if (at <= 0 || at >= b.Length) return "";
            int end = at;
            while (end < b.Length && b[end] != 0) end++;
            return Encoding.ASCII.GetString(b, at, end - at).Trim();
        }

        public static List<Volume> Volumes()
        {
            var list = new List<Volume>();
            var name = new StringBuilder(260);
            IntPtr f = Native.FindFirstVolume(name, name.Capacity);
            if (f == new IntPtr(-1)) return list;
            try
            {
                do { list.Add(ReadVolume(name.ToString())); }
                while (Native.FindNextVolume(f, name, name.Capacity));
            }
            finally { Native.FindVolumeClose(f); }
            return list;
        }

        private static Volume ReadVolume(string full)
        {
            var v = new Volume { Name = full.TrimEnd('\\') };
            using (SafeFileHandle h = Native.Open(v.Name, 0, 0))
            {
                var o = new byte[8 + 24 * 32];
                int n;
                if (!h.IsInvalid && Native.Control(h, Native.VolumeExtents, null, o, out n) == 0)
                    for (int i = 0; i < BitConverter.ToInt32(o, 0) && i < 32; i++)
                    {
                        int disk = BitConverter.ToInt32(o, 8 + i * 24);
                        if (!v.Disks.Contains(disk)) v.Disks.Add(disk);
                    }
            }
            var names = new char[1024];
            int len;
            if (Native.GetVolumePathNamesForVolumeName(full, names, names.Length, out len))
                foreach (string s in new string(names, 0, Math.Min(len, names.Length)).Split('\0'))
                    if (s.Length == 3 && s[1] == ':') v.Letter = s.Substring(0, 2);
            if (v.Letter.Length > 0)
                try
                {
                    var i = new DriveInfo(v.Letter);
                    if (i.IsReady) { v.Label = i.VolumeLabel; v.Size = i.TotalSize; v.Free = i.AvailableFreeSpace; }
                    v.HasWindows = File.Exists(v.Letter + @"\Windows\System32\ntoskrnl.exe");
                    v.HasPeImage = File.Exists(v.Letter + @"\sources\boot.wim");
                }
                catch { }
            return v;
        }

        // PE 에서는 Windows 가 깔린 디스크도 소거 대상이다. 대신 PE 부팅 매체와 이 프로그램이 있는 디스크를 지킨다.
        internal static void ProtectPe(List<Disk> disks, List<Volume> volumes, string bootDrive, string exeDrive)
        {
            foreach (Volume v in volumes)
            {
                string why = null;
                if (Same(v.Letter, bootDrive) || Same(v.Letter, Environment.SystemDirectory.Substring(0, 2))) why = "PE 부팅에 쓰는 디스크";
                else if (Same(v.Letter, exeDrive)) why = "이 프로그램이 있는 디스크";
                else if (v.HasPeImage) why = "PE 부팅 파일(sources\\boot.wim)이 있는 디스크";
                else if (v.Disks.Count > 1) why = "다른 디스크와 묶인 볼륨이 있음";
                foreach (Disk d in disks)
                    if (why != null && d.Protected.Length == 0 && v.Disks.Contains(d.Number)) d.Protected = why;
            }
            foreach (Disk d in disks)
            {
                if (d.Protected.Length > 0) continue;
                if (d.Bus == 16) d.Protected = "저장소 공간(가상) 디스크";
                else if (d.Size <= 0) d.Protected = "용량을 읽지 못했습니다";
            }
        }

        private static bool Same(string letter, string other) { return letter.Length > 0 && string.Equals(letter, other, StringComparison.OrdinalIgnoreCase); }

        // Windows 가 쓰는 디스크를 여러 방법으로 찾는다. 확인하지 못하면 막는 쪽으로 처리한다.
        private static void Protect(List<Disk> disks, List<Volume> volumes)
        {
            var seen = new Dictionary<int, bool>();
            try
            {
                using (var q = new ManagementObjectSearcher(@"root\Microsoft\Windows\Storage", "SELECT Number,IsBoot,IsSystem,Path FROM MSFT_Disk"))
                    foreach (ManagementObject m in q.Get())
                    {
                        int n = Convert.ToInt32(m["Number"]);
                        seen[n] = true;
                        Disk d = disks.Find(delegate(Disk x) { return x.Number == n; });
                        if (d == null) continue;
                        d.Path = Convert.ToString(m["Path"]);
                        if (!(m["IsBoot"] is bool) || !(m["IsSystem"] is bool)) d.Protected = "시스템 디스크인지 확인하지 못했습니다";
                        else if ((bool)m["IsBoot"] || (bool)m["IsSystem"]) d.Protected = "Windows 가 설치된 디스크";
                    }
            }
            catch (Exception ex) { Program.LogException(ex); }

            var letters = new Dictionary<string, string>();
            letters[Environment.SystemDirectory.Substring(0, 2).ToUpperInvariant()] = "Windows 가 설치된 디스크";
            string systemPartition = null;
            bool windowsFound = false;
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT Name FROM Win32_PageFileUsage"))
                    foreach (ManagementObject m in q.Get())
                    {
                        string k = Convert.ToString(m["Name"]).Substring(0, 2).ToUpperInvariant();
                        if (!letters.ContainsKey(k)) letters[k] = "Windows 페이지 파일이 있는 디스크";
                    }
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\Setup"))
                    if (k != null) systemPartition = k.GetValue("SystemPartition") as string;
            }
            catch (Exception ex) { Program.LogException(ex); }

            foreach (Volume v in volumes)
            {
                string why = null;
                if (v.Letter.Length > 0) letters.TryGetValue(v.Letter.ToUpperInvariant(), out why);
                if (why == null && systemPartition != null)
                {
                    var t = new StringBuilder(512);
                    if (Native.QueryDosDevice(v.Name.Substring(4), t, t.Capacity) > 0 && t.ToString() == systemPartition) why = "부팅 파티션이 있는 디스크";
                }
                if (why != null && v.Letter.ToUpperInvariant() == Environment.SystemDirectory.Substring(0, 2).ToUpperInvariant() && v.Disks.Count > 0) windowsFound = true;
                foreach (Disk d in disks)
                {
                    if (!v.Disks.Contains(d.Number) || d.Protected.Length > 0) continue;
                    if (why != null) d.Protected = why;
                    else if (v.Disks.Count > 1) d.Protected = "다른 디스크와 묶인 볼륨이 있음";
                }
            }
            foreach (Disk d in disks)
            {
                if (d.Protected.Length > 0) continue;
                if (!windowsFound) d.Protected = "Windows 디스크를 확인하지 못해 막았습니다";
                else if (!seen.ContainsKey(d.Number)) d.Protected = "Windows 디스크 목록에서 확인하지 못했습니다";
                else if (d.Bus == 16) d.Protected = "저장소 공간(가상) 디스크";
                else if (d.Size <= 0) d.Protected = "용량을 읽지 못했습니다";
            }
        }
    }
}
