using System;
using System.Diagnostics;
using System.IO;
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
                if (args.Length == 0)
                    return new Application().Run(new MainWindow());

                if (args.Length != 1) return 2;
                switch (args[0])
                {
                    case "--enable":
                        Schedule.Enable();
                        return Schedule.IsEnabled() ? 0 : 1;
                    case "--disable":
                        Schedule.Disable();
                        return Schedule.IsEnabled() ? 1 : 0;
                    case "--scheduled":
                        if (!ReminderSession.IsOnTime(DateTime.Now)) return 0;
                        using (var guard = new Mutex(true, @"Local\RestReminder.2300", out bool first))
                        {
                            if (!first || !Schedule.IsEnabled()) return 0;
                            return new Application().Run(new MainWindow(Hibernate));
                        }
                    default:
                        return 2;
                }
            }
            catch (Exception ex)
            {
                if (args.Length == 1 && (args[0] == "--enable" || args[0] == "--disable"))
                    Console.Error.WriteLine(ex.Message);
                else
                    MessageBox.Show(ex.Message, "晚安提醒", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }

        private static void Hibernate()
        {
            // The task may have been turned off in a separate settings window.
            if (!Schedule.IsEnabled()) return;
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), "/h")
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };
            using var process = Process.Start(start);
            process.WaitForExit();
            if (process.ExitCode != 0)
                throw new InvalidOperationException($"Windows 休眠失败（错误码 {process.ExitCode}）。请检查系统电源设置。");
        }
    }
}
