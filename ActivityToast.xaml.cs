using System;
using System.Windows;
using System.Windows.Threading;

namespace RestReminder
{
    public partial class ActivityToast : Window
    {
        private readonly DispatcherTimer timeout = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        internal bool IsPreview { get; }
        internal bool Snoozed { get; private set; }

        internal ActivityToast(string title, string hint, bool preview, DesktopBubble? bubble = null)
        {
            InitializeComponent();
            IsPreview = preview;
            PreviewBadge.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
            Heading.Text = title;
            Hint.Text = hint;
            if (bubble?.IsVisible == true) Avatar.Visibility = Visibility.Collapsed;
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
            timeout.Tick += (_, _) => Close();
            ContentRendered += (_, _) => timeout.Start();
            Closed += (_, _) => timeout.Stop();
        }

        private void Snooze(object sender, RoutedEventArgs e)
        {
            Snoozed = !IsPreview;
            Close();
        }

        private void Dismiss(object sender, RoutedEventArgs e) => Close();
    }
}
