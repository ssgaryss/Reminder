using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace RestReminder
{
    // Only the small transparent popup travels. The docked window keeps its
    // native position and the saved desktop coordinates are never rewritten.
    internal sealed class RestPresentation
    {
        internal RestSign Sign { get; }
        private readonly ActivityToast window;
        private readonly Grid stage = new Grid { Width = 480, Height = 440 };
        private readonly AnimatedPet traveler = new AnimatedPet
        {
            Width = 256, Height = 256, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false, Visibility = Visibility.Collapsed
        };
        private readonly DispatcherTimer animation = new DispatcherTimer(DispatcherPriority.Render);
        private readonly Stopwatch elapsed = new Stopwatch();
        private DesktopBubble? bubble;
        private AnimatedPet? settingsPet;
        private Rect area, origin;
        private double scale;
        private IntPtr handle;
        private bool stopped;

        internal RestPresentation(ActivityToast window, string title, string hint, DesktopBubble? pet)
        {
            this.window = window;
            bubble = pet;
            Sign = new RestSign(title, hint, window.IsPreview);
            stage.Children.Add(traveler);
            stage.Children.Add(Sign);
            window.Content = new Viewbox { Child = stage, Stretch = Stretch.Uniform };
            window.Background = null;
            window.SizeToContent = SizeToContent.Manual;
            window.Width = 480;
            window.Height = 440;
            window.Left = SystemParameters.WorkArea.Left + (SystemParameters.WorkArea.Width - 480) / 2;
            window.Top = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height - 440) / 2;
            animation.Tick += (_, _) => DrawFrame();
            window.SourceInitialized += (_, _) => stage.Opacity = 0;
            window.Loaded += (_, _) => Start();
            window.Closed += (_, _) => Stop();
            window.DpiChanged += (_, _) => window.Dispatcher.BeginInvoke(new Action(Place));
        }

        internal void Attach(DesktopBubble pet)
        {
            if (stopped || !pet.IsVisible) return;
            bubble = pet;
            pet.Orb.Visibility = Visibility.Hidden;
        }

        private void Start()
        {
            if (stopped || !window.IsVisible) return;
            handle = new WindowInteropHelper(window).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(HandleDisplayChange);
            if (bubble?.IsVisible == true) Attach(bubble);
            if (Application.Current?.MainWindow is MainWindow main && main.Pet.IsVisible)
            {
                settingsPet = main.Pet;
                settingsPet.Opacity = 0;
            }
            traveler.Visibility = Visibility.Visible;
            traveler.Play(PetAction.Jump, restart: true);
            animation.Interval = TimeSpan.FromMilliseconds(16);
            elapsed.Restart();
            Place();
            stage.Opacity = 1;
            animation.Start();
        }

        private IntPtr HandleDisplayChange(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int displayChange = 0x7e, settingChange = 0x1a;
            if (message == displayChange || message == settingChange)
                window.Dispatcher.BeginInvoke(new Action(Place));
            return IntPtr.Zero;
        }

        private void Place()
        {
            if (stopped || handle == IntPtr.Zero) return;
            var dpi = VisualTreeHelper.GetDpi(window);
            (area, origin) = DesktopBubble.RestScreen(bubble, dpi.DpiScaleX);
            scale = Math.Min(dpi.DpiScaleX, Math.Min(area.Width / 480, area.Height / 440));
            window.Width = 480 * scale / dpi.DpiScaleX;
            window.Height = 440 * scale / dpi.DpiScaleY;
            DrawFrame(reposition: true);
        }

        private void DrawFrame(bool reposition = false)
        {
            double t = elapsed.Elapsed.TotalSeconds;
            Sign.DrawAt(t);
            if (traveler.Visibility == Visibility.Collapsed && !reposition) return;
            var (actor, opacity) = RestFlight.At(t, area, origin, scale);
            var pos = RestFlight.WindowPosition(area, actor, scale, t);
            double x = Math.Round(pos.X), y = Math.Round(pos.Y);
            DesktopBubble.MoveRestWindow(handle, (int)x, (int)y);
            if (opacity == 0)
            {
                traveler.Visibility = Visibility.Collapsed;
                animation.Interval = TimeSpan.FromMilliseconds(50);
            }
            else
            {
                double size = actor.Width / (256 * scale);
                traveler.RenderTransform = new MatrixTransform(size, 0, 0, size, (actor.X - x) / scale, (actor.Y - y) / scale);
                traveler.Opacity = opacity;
            }
        }

        private void Stop()
        {
            stopped = true;
            animation.Stop();
            elapsed.Stop();
            if (bubble != null) bubble.Orb.Visibility = Visibility.Visible;
            if (settingsPet != null) settingsPet.Opacity = 1;
        }
    }
}
