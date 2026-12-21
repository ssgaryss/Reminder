using System;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;

[assembly: InternalsVisibleTo("RestReminder.Tests")]

namespace RestReminder
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            try
            {
                if (args.Length == 0) return RunDesktop(false);
                if (args.Length != 1) return 2;
                switch (args[0])
                {
                    case "--background":
                        return RunDesktop(true);
                    case "--enable":
                        Schedule.Enable();
                        return Schedule.IsEnabled() ? 0 : 1;
                    case "--disable":
                        Schedule.Disable();
                        return Schedule.IsEnabled() ? 1 : 0;
                    default:
                        return 2;
                }
            }
            catch (Exception ex)
            {
                if (args.Length == 1 && (args[0] == "--enable" || args[0] == "--disable"))
                    Console.Error.WriteLine(ex.Message);
                else
                    MessageBox.Show(ex.Message, "桌面提醒", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }

        private static int RunDesktop(bool minimized)
        {
            // Opening the shortcut twice restores the same window and the same timers.
            using var restore = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\RestReminder.Restore");
            using var guard = new Mutex(true, @"Local\RestReminder.Desktop", out bool first);
            if (!first)
            {
                if (!minimized) restore.Set();
                return 0;
            }
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            var window = new MainWindow();
            app.MainWindow = window;
            var listener = ThreadPool.RegisterWaitForSingleObject(restore, (_, __) =>
                window.Dispatcher.BeginInvoke(new Action(window.RestoreSettings)), null, Timeout.Infinite, false);
            try
            {
                if (minimized) window.MinimizeToBubble();
                else window.Show();
                return app.Run();
            }
            finally
            {
                listener.Unregister(null);
            }
        }
    }
}
