using System;
using System.Diagnostics;
using System.Media;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace RestReminder
{
    public partial class MainWindow : Window
    {
        // Only the scheduled entry point can supply a real power action.
        private readonly Action? hibernate;
        private readonly Stopwatch clock = new Stopwatch();
        private readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        private ReminderSession? session;

        internal MainWindow(Action? hibernate = null)
        {
            this.hibernate = hibernate;
            InitializeComponent();
            timer.Tick += OnTick;
            if (hibernate == null)
                ShowSettings();
            else
            {
                ShowReminder();
                Topmost = true;
                SystemEvents.PowerModeChanged += PowerChanged;
            }
        }

        private void ShowSettings()
        {
            Bedtime.Visibility = Settings.Visibility = Visibility.Visible;
            Greeting.Visibility = Reminder.Visibility = PreviewBadge.Visibility = Visibility.Collapsed;
            DismissButton.ToolTip = "关闭";
            bool enabled = Schedule.IsEnabled();
            EnabledSwitch.IsChecked = enabled;
            ScheduleStatus.Text = enabled ? "已开启" : "已关闭";
            ScheduleStatus.Foreground = (Brush)new BrushConverter().ConvertFromString(enabled ? "#BDCEFF" : "#ADB4CF");
            StatusNote.Text = enabled ? "关闭窗口后仍会按时提醒" : "已关闭提醒和自动休眠";
        }

        private void ChangeSchedule(object sender, RoutedEventArgs e)
        {
            try
            {
                if (EnabledSwitch.IsChecked == true) Schedule.Enable();
                else Schedule.Disable();
                ShowSettings();
            }
            catch (Exception ex)
            {
                EnabledSwitch.IsChecked = !EnabledSwitch.IsChecked;
                Warn(ex);
            }
        }

        private void ShowReminder()
        {
            Bedtime.Visibility = Settings.Visibility = Visibility.Collapsed;
            Greeting.Visibility = Reminder.Visibility = Visibility.Visible;
            if (hibernate == null) PreviewBadge.Visibility = Visibility.Visible;
            DismissButton.ToolTip = hibernate == null ? "结束预览" : "今晚跳过";
            Remaining.Text = "01:00";
            Progress.ScaleX = 1;
        }

        private void OnRendered(object sender, EventArgs e)
        {
            if (hibernate != null && session == null)
            {
                StartCountdown();
                SystemSounds.Asterisk.Play();
            }
        }

        private void Preview(object sender, RoutedEventArgs e)
        {
            ShowReminder();
            StartCountdown();
        }

        internal void StartCountdown()
        {
            session = new ReminderSession();
            clock.Restart();
            timer.Start();
        }

        private void OnTick(object? sender, EventArgs e) => Advance(clock.Elapsed);

        internal void Advance(TimeSpan elapsed)
        {
            if (session == null) return;
            switch (session.Tick(elapsed))
            {
                case ReminderSession.Result.Skip:
                    Finish();
                    return;
                case ReminderSession.Result.Show:
                    if (!Schedule.IsEnabled())
                    {
                        Finish();
                        return;
                    }
                    Show();
                    Activate();
                    SystemSounds.Asterisk.Play();
                    break;
                case ReminderSession.Result.Hibernate:
                    Finish(requestSleep: true);
                    return;
            }
            if (session.IsSnoozed) return;
            double seconds = session.SecondsLeft;
            Remaining.Text = TimeSpan.FromSeconds(Math.Ceiling(seconds)).ToString(@"mm\:ss");
            Progress.ScaleX = seconds / ReminderSession.CountdownSeconds;
        }

        private void Snooze(object sender, RoutedEventArgs e)
        {
            if (session == null) return;
            if (hibernate == null)
            {
                Finish();
                StatusNote.Text = "预览结束。正式提醒会在 10 分钟后再次出现。";
                return;
            }
            session.Snooze(clock.Elapsed);
            Hide();
        }

        private void Dismiss(object sender, RoutedEventArgs e) => Finish();
        private void HibernateNow(object sender, RoutedEventArgs e) => Finish(requestSleep: true);

        private void Finish(bool requestSleep = false)
        {
            if (session == null)
            {
                Close();
                return;
            }
            StopCountdown();
            if (hibernate == null)
            {
                ShowSettings();
                StatusNote.Text = "预览已结束，电脑不会休眠。";
                return;
            }
            if (requestSleep)
            {
                try
                {
                    hibernate();
                }
                catch (Exception ex)
                {
                    Warn(ex);
                }
            }
            Close();
        }

        private void StopCountdown()
        {
            timer.Stop();
            clock.Stop();
            session = null;
        }

        private void PowerChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Suspend || e.Mode == PowerModes.Resume)
                Dispatcher.BeginInvoke(DispatcherPriority.Send, new Action(() =>
                {
                    if (session != null) Finish();
                }));
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            StopCountdown();
            if (hibernate != null) SystemEvents.PowerModeChanged -= PowerChanged;
        }

        private void DragHeader(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) Finish();
        }

        private void Warn(Exception ex) =>
            MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
