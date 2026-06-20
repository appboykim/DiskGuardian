using System;
using System.Windows;
using DiskGuardian.Core.Services;

namespace DiskGuardian.Partition
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, ev) =>
                LogUnhandledException(ev.ExceptionObject as Exception, "AppDomain");
            DispatcherUnhandledException += (s, ev) =>
            {
                LogUnhandledException(ev.Exception, "Dispatcher");
                ev.Handled = true;
            };
            try
            {
                LocalizationService.Instance.Initialize(new SettingsService().Load());
                DiskCache.Instance.BeginWarmup();
                base.OnStartup(e);
                new MainWindow().Show();
            }
            catch (Exception ex) { LogUnhandledException(ex, "Startup"); Shutdown(-1); }
        }

        private void LogUnhandledException(Exception? ex, string source)
        {
            string msg = $"[{source}] {ex?.GetType().Name}: {ex?.Message}\n{ex?.StackTrace}";
            try { System.IO.File.WriteAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "error.log"), msg); } catch { }
            try { MessageBox.Show(msg, "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error); } catch { }
            Shutdown(-1);
        }
    }
}
