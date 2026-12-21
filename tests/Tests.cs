using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Result = RestReminder.ReminderSession.Result;

namespace RestReminder.Tests
{
    internal static class Tests
    {
        private static void Check(bool condition, string label)
        {
            if (!condition) throw new Exception(label);
            Console.WriteLine("PASS  " + label);
        }

        private static TimeSpan At(int seconds) => TimeSpan.FromSeconds(seconds);

        private static void Timing()
        {
            var today = new DateTime(2026, 5, 8);
            Check(!ReminderSession.IsOnTime(today.AddHours(23).AddSeconds(-1)) &&
                ReminderSession.IsOnTime(today.AddHours(23)) &&
                ReminderSession.IsOnTime(today.AddHours(23).AddSeconds(299)) &&
                !ReminderSession.IsOnTime(today.AddHours(23).AddMinutes(5)) &&
                !ReminderSession.IsOnTime(today.AddDays(1).AddHours(8)), "Only launches in the 23:00 window");

            var run = new ReminderSession();
            for (int i = 0; i < 60; i++)
                if (run.Tick(At(i)) != Result.Waiting) throw new Exception("Early timeout");
            Check(run.Tick(At(60)) == Result.Hibernate && run.Tick(At(61)) == Result.Waiting,
                "Exactly one hibernate request after one minute");

            run = new ReminderSession();
            run.Tick(At(5));
            run.Snooze(At(5));
            for (int i = 6; i < 605; ++i)
                if (run.Tick(At(i)) != Result.Waiting) throw new Exception("Early snooze");
            Check(run.Tick(At(605)) == Result.Show && run.SecondsLeft == 60, "Snooze for 10 minutes, restart full countdown");
            for (int i = 606; i < 665; i++) run.Tick(At(i));
            Check(run.Tick(At(665)) == Result.Hibernate, "Timeout after snoozing");

            run = new ReminderSession();
            for (int i = 0; i <= 55; ++i) run.Tick(At(i));
            Check(run.Tick(At(6000)) == Result.Skip && run.Tick(At(6001)) == Result.Waiting, "Late resume cancels the session");
            run = new ReminderSession();
            run.Snooze(At(0));
            Check(run.Tick(At(3600)) == Result.Skip, "Late resume cancels snooze");
        }

        private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

        private static void Render(MainWindow window, string name)
        {
            var root = (FrameworkElement)window.Content;
            var size = new Size(window.Width, window.Height);
            root.Measure(size);
            root.Arrange(new Rect(size));
            root.UpdateLayout();
            var image = new RenderTargetBitmap((int)size.Width, (int)size.Height, 96, 96, PixelFormats.Pbgra32);
            image.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using var stream = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png"));
            png.Save(stream);
        }

        // Exercise the real XAML buttons off screen. Never enable a task or invoke a power action.
        private static void Preview()
        {
            var window = new MainWindow();
            bool? initial = window.EnabledSwitch.IsChecked;
            Render(window, "Settings");
            Click(window.PreviewButton);
            window.Advance(At(12));
            Check(window.PreviewBadge.Visibility == Visibility.Visible && window.Remaining.Text == "00:48", "Preview countdown");
            Render(window, "Preview");
            Click(window.SnoozeButton);
            Check(window.Settings.Visibility == Visibility.Visible, "Preview snooze returns safely");
            Click(window.PreviewButton);
            Click(window.NowButton);
            Check(window.Settings.Visibility == Visibility.Visible, "Preview immediate action returns safely");
            Click(window.PreviewButton);
            Click(window.SkipButton);
            Check(window.Settings.Visibility == Visibility.Visible, "Skip cancels preview");
            Click(window.PreviewButton);
            for (int i = 1; i <= 60; ++i) window.Advance(At(i));
            Check(window.Settings.Visibility == Visibility.Visible && initial == window.EnabledSwitch.IsChecked,
                "Preview timeout leaves the schedule unchanged");
            window.Close();
        }

        private static void ScheduledWindow()
        {
            int calls = 0;
            MainWindow Start()
            {
                var window = new MainWindow(() => ++calls);
                window.StartCountdown();
                return window;
            }

            var timed = Start();
            Render(timed, "Reminder");
            for (int i = 0; i < 60; ++i) timed.Advance(At(i));
            Check(calls == 0 && timed.Remaining.Text == "00:01", "No power action before timeout");
            timed.Advance(At(60));
            timed.Advance(At(61));
            Check(calls == 1, "Scheduled window invokes fake power action once on timeout");

            var immediate = Start();
            Click(immediate.NowButton);
            immediate.Advance(At(1));
            Check(calls == 2, "Immediate action invokes fake power action once");

            var skipped = Start();
            Click(skipped.SkipButton);
            var closed = Start();
            Click(closed.DismissButton);
            var resumed = Start();
            resumed.Advance(At(120));
            for (int i = 1; i <= 61; ++i)
            {
                skipped.Advance(At(i));
                closed.Advance(At(i));
                resumed.Advance(At(120 + i));
            }
            Check(calls == 2, "Skip, close and resume cancel automatic hibernation");
        }

        [STAThread]
        private static int Main()
        {
            try
            {
                Timing();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                Preview();
                ScheduledWindow();
                app.Shutdown();
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
