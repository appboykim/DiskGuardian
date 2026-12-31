using System;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DiskGuardian
{
    static class Env
    {
        public static bool IsPe = HasKey(@"SYSTEM\CurrentControlSet\Control\MiniNT");

#if PE
        public const bool PeBuild = true;
        public const string AppName = "DiskGuardian PE";
#else
        public const bool PeBuild = false;
        public const string AppName = "DiskGuardian";
#endif

        private static bool HasKey(string path)
        {
            try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path)) return k != null; } catch { return false; }
        }

        // PE 가 부팅한 드라이브. 기록이 없는 PE 도 있어 null 일 수 있다.
        public static string PeBootDrive()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control"))
                {
                    string v = k == null ? null : k.GetValue("PEBootRamdiskSourceDrive") as string;
                    return v != null && v.Length >= 2 && v[1] == ':' ? v.Substring(0, 2) : null;
                }
            }
            catch { return null; }
        }

        public static string ExeDrive()
        {
            string p = Application.ExecutablePath;
            return p.Length >= 2 && p[1] == ':' ? p.Substring(0, 2) : null;
        }

        // PE 의 내 문서는 메모리에 있어 재부팅하면 사라지므로 프로그램 옆에 저장한다.
        public static string DefaultDataDir()
        {
            return IsPe ? Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "DiskGuardian-보고서")
                        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "DiskGuardian");
        }

        public static bool DataDirIsVolatile(string dir)
        {
            return IsPe && dir.Length >= 2 && string.Equals(dir.Substring(0, 2), Environment.SystemDirectory.Substring(0, 2), StringComparison.OrdinalIgnoreCase);
        }
    }
}
