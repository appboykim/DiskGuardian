using System;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace DiskGuardian
{
    static class Program
    {
        public static bool IsAdmin;
        // 시험용 인자: --data-dir=<폴더>
        public static string DataDir;

        [STAThread]
        static void Main(string[] args)
        {
            try { IsAdmin = new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator); } catch { }
            foreach (string a in args) if (a.StartsWith("--data-dir=")) DataDir = a.Substring(11);
            if (DataDir == null) DataDir = Env.DefaultDataDir();
            if (Env.PeBuild != Env.IsPe)
            {
                MessageBox.Show(Env.IsPe ? "PE 에서는 DiskGuardian-PE.exe 를 실행하세요." : "이 파일은 PE 전용입니다. Windows 에서는 DiskGuardian.exe 를 실행하세요.", Env.AppName);
                return;
            }

            // SMART 와 소거에 관리자 권한이 필요하다. 거부하면 읽을 수 있는 것만 보여준다.
            if (!IsAdmin && Array.IndexOf(args, "--no-elevate") < 0)
            {
                try
                {
                    string pass = "--no-elevate";
                    foreach (string a in args) pass += " \"" + a + "\"";
                    Process.Start(new ProcessStartInfo(Application.ExecutablePath, pass) { UseShellExecute = true, Verb = "runas" });
                    return;
                }
                catch { }
            }

            bool created;
            using (var mutex = new Mutex(true, "Local\\DiskGuardian.SingleInstance", out created))
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                if (!created) { MessageBox.Show("이미 실행 중입니다.", "DiskGuardian"); return; }
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    LogException(e.Exception);
                    MessageBox.Show("오류가 발생했습니다.\n" + e.Exception.Message, "DiskGuardian", MessageBoxButtons.OK, MessageBoxIcon.Error);
                };
                AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { LogException(e.ExceptionObject as Exception); };
                try
                {
                    Directory.CreateDirectory(DataDir);
                    Application.Run(new MainForm());
                }
                catch (Exception ex)
                {
                    LogException(ex);
                    MessageBox.Show("프로그램을 실행하지 못했습니다.\n" + ex.Message, "DiskGuardian", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                GC.KeepAlive(mutex);
            }
        }

        public static void LogException(Exception ex)
        {
            if (ex == null) return;
            try { File.AppendAllText(Path.Combine(DataDir, "ErrorLog.txt"), "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] " + ex + "\r\n\r\n"); } catch { }
        }
    }
}
