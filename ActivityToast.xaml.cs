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
        internal RestPresentation Presentation { get; }

        internal ActivityToast(string title, string hint, bool preview, DesktopBubble? bubble = null)
        {
            InitializeComponent();
            IsPreview = preview;
            Presentation = new RestPresentation(this, title, hint, bubble);
            var sign = Presentation.Sign;
            sign.Done.Click += Dismiss;
            sign.CloseSign.Click += Dismiss;
            sign.Later.Click += (_, _) =>
            {
                Snoozed = !IsPreview;
                Close();
            };
            timeout.Tick += (_, _) => Close();
            ContentRendered += (_, _) => timeout.Start();
            Closed += (_, _) => timeout.Stop();
        }

        private void Dismiss(object sender, RoutedEventArgs e) => Close();
    }
}
