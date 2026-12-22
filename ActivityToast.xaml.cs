using System;
using System.Windows;
using System.Windows.Threading;

namespace RestReminder
{
    public partial class ActivityToast : Window
    {
        private readonly DispatcherTimer timeout = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        private readonly DispatcherTimer wave = new DispatcherTimer { Interval = PetBehavior.WaveDuration };
        internal bool IsPreview { get; }
        internal bool Snoozed { get; private set; }
        internal RestPresentation? Presentation { get; }

        internal ActivityToast(string title, string hint, bool preview, DesktopBubble? bubble = null, bool bedtime = false)
        {
            InitializeComponent();
            IsPreview = preview;
            PreviewBadge.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
            Heading.Text = title;
            Hint.Text = hint;
            timeout.Tick += (_, _) => Close();
            ContentRendered += (_, _) => timeout.Start();
            Closed += (_, _) => { wave.Stop(); timeout.Stop(); };
            if (bedtime || title.Trim() == "该休息了")
            {
                Presentation = new RestPresentation(this, title, hint, bubble);
                Presentation.Sign.Done.Click += Dismiss;
                Presentation.Sign.Later.Click += Snooze;
                Presentation.Sign.CloseSign.Click += Dismiss;
                return;
            }
            Avatar.Play(PetAction.Wave);
            if (bubble?.IsVisible == true)
            {
                Avatar.Visibility = Visibility.Collapsed;
                bubble.TrackReminder(this);
            }
            if (string.IsNullOrWhiteSpace(hint)) Hint.Visibility = Visibility.Collapsed;
            Card.Measure(new Size(Width, double.PositiveInfinity));
            Height = Math.Ceiling(Card.DesiredSize.Height);
            var area = SystemParameters.WorkArea;
            Left = Math.Max(area.Left, area.Right - Width - 4);
            Top = Math.Max(area.Top, area.Bottom - Height - 4);
            if (bubble != null)
            {
                // Moving to another monitor may change this window's DPI and final size.
                SourceInitialized += (_, _) => bubble.PlaceToast(this);
                Loaded += (_, _) => bubble.PlaceToast(this);
            }
            wave.Tick += (_, _) =>
            {
                wave.Stop();
                Avatar.Play(PetAction.Idle);
            };
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible)
                {
                    wave.Stop();
                    timeout.Stop();
                    return;
                }
                bubble?.Wave();
                Avatar.Play(PetAction.Wave, restart: true);
                wave.Start();
            };
        }

        private void Snooze(object sender, RoutedEventArgs e)
        {
            Snoozed = !IsPreview;
            Close();
        }

        private void Dismiss(object sender, RoutedEventArgs e) => Close();
    }
}
