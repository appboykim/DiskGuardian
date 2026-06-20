using System;
using System.Windows;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Pro
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // Register Global AppDomain Exception Handler
            AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
            {
                LogUnhandledException(ev.ExceptionObject as Exception, "AppDomain Unhandled");
            };

            // Register WPF Dispatcher Exception Handler
            DispatcherUnhandledException += (s, ev) =>
            {
                LogUnhandledException(ev.Exception, "Dispatcher Unhandled");
                ev.Handled = true;
            };

            try
            {
                LocalizationService.Instance.Initialize(new SettingsService().Load());
                // Kick off WMI disk scan on a background thread immediately so data
                // is ready (or nearly ready) by the time the user navigates to any view.
                DiskCache.Instance.BeginWarmup();
                base.OnStartup(e);
                var mainWindow = new MainWindow();
                mainWindow.Show();
            }
            catch (Exception ex)
            {
                LogUnhandledException(ex, "Startup Try-Catch");
                Shutdown(-1);
            }
        }

        private void LogUnhandledException(Exception? ex, string source)
        {
            string message = $"An unhandled exception occurred in {source}:\n\n";
            if (ex != null)
            {
                message += $"{ex.GetType().Name}: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
                if (ex.InnerException != null)
                {
                    message += $"\n\nInner Exception:\n{ex.InnerException.GetType().Name}: {ex.InnerException.Message}";
                }
            }
            else
            {
                message += "Unknown Exception";
            }

            Console.Error.WriteLine(message);
            
            try
            {
                // 실행 디렉토리에 로그 파일 안전하게 쓰기
                string logPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "startup_error.txt");
                System.IO.File.WriteAllText(logPath, message);
            }
            catch {}

            try
            {
                // 메시지 박스로 오류 표시 시도
                MessageBox.Show(message, "Fatal Startup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch
            {
                // 메시지 박스마저 실패하면 무한 StackOverflow 방지를 위해 FailFast 즉사
                Environment.FailFast("Fatal UI Error during exception handling: " + message);
            }

            Shutdown(-1);
        }
    }
}
