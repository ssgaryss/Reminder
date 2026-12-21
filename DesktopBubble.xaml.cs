using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace RestReminder
{
    public partial class DesktopBubble : Window
    {
        private readonly Action restore;
        private readonly Action exit;
        private readonly Func<string> tooltip;
        private readonly PetBehavior behavior = new PetBehavior();
        private readonly Stopwatch clock = new Stopwatch();
        private readonly DispatcherTimer stateTimer = new DispatcherTimer(DispatcherPriority.Background);
        private readonly DispatcherTimer pendingClick = new DispatcherTimer(DispatcherPriority.Background);
        private Point dragStart;
        private IntPtr handle;

        internal DesktopBubble(Action restore, Action exit, Func<string> tooltip)
        {
            this.restore = restore;
            this.exit = exit;
            this.tooltip = tooltip;
            InitializeComponent();
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Right - Width - 10;
            Top = workArea.Top + (workArea.Height - Height) * .76;
            stateTimer.Tick += (_, _) => UpdateAction();
            pendingClick.Tick += (_, _) => Trigger(PetAction.Jump);
            InitializeDocking();
            PreviewMouseRightButtonDown += (_, _) => pendingClick.Stop();
            Closed += (_, _) => StopBehavior();
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible)
                {
                    StopBehavior();
                    return;
                }
                KeepOnScreen();
                clock.Restart();
                UpdateAction(restart: true);
                UpdatePeek(immediate: true);
            };
        }

        private void StopBehavior()
        {
            peekDelay.Stop();
            hovering = false;
            SetPeek(PetEdge.None, animate: false);
            pendingClick.Stop();
            stateTimer.Stop();
            clock.Reset();
            behavior.Reset();
            if (IsMouseCaptured) ReleaseMouseCapture();
        }

        internal void Wave() => Trigger(PetAction.Wave);

        private void PreviewAction(object sender, RoutedEventArgs e) =>
            Trigger((PetAction)((MenuItem)sender).Tag, preview: true);

        private void Trigger(PetAction action, bool preview = false)
        {
            pendingClick.Stop();
            if (!IsVisible) return;
            behavior.Trigger(action, clock.Elapsed, preview);
            UpdateAction(restart: true);
        }

        private void UpdateAction(bool restart = false)
        {
            stateTimer.Stop();
            if (!IsVisible) return;
            TimeSpan idle = GetIdleTime();
            TimeSpan now = clock.Elapsed;
            PetAction action = behavior.Resolve(now, idle);
            if (restart || action != Pet.Action) Pet.Play(action, restart);
            UpdatePeek();
            stateTimer.Interval = behavior.NextCheck(now, idle);
            stateTimer.Start();
        }

        private static TimeSpan GetIdleTime()
        {
            var info = new LastInputInfo { Size = (uint)Marshal.SizeOf<LastInputInfo>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.Zero;
            // Both counters use the same unsigned 32-bit millisecond time base.
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
        }

        private void ShowStatus(object sender, ToolTipEventArgs e) => Status.Text = tooltip();
        private void RestoreWindow(object sender, RoutedEventArgs e) => restore();
        private void ExitReminder(object sender, RoutedEventArgs e) => exit();

        private void StartDrag(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            pendingClick.Stop();
            if (e.ClickCount == 2)
            {
                restore();
                return;
            }
            dragStart = e.GetPosition(this);
            CaptureMouse();
            UpdatePeek();
        }

        private void MoveBubble(object sender, MouseEventArgs e)
        {
            if (!IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(this) - dragStart;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            dragging = true;
            try
            {
                ReleaseMouseCapture();
                if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove();
            }
            finally
            {
                dragging = false;
                DockAfterDrop();
            }
        }

        private void EndDrag(object sender, MouseButtonEventArgs e)
        {
            // DragMove releases capture before moving. Only a click keeps it.
            if (!IsMouseCaptured) return;
            ReleaseMouseCapture();
            UpdatePeek();
            var delta = e.GetPosition(this) - dragStart;
            if (!IsVisible || Math.Abs(delta.X) >= SystemParameters.MinimumHorizontalDragDistance ||
                Math.Abs(delta.Y) >= SystemParameters.MinimumVerticalDragDistance) return;
            pendingClick.Interval = TimeSpan.FromMilliseconds(GetDoubleClickTime());
            pendingClick.Start();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(WindowMessage);
        }

        private IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int MouseActivate = 0x21, DisplayChange = 0x7E, SettingChange = 0x1A, DpiChange = 0x2E0;
            if (message == MouseActivate)
            {
                handled = true;
                return new IntPtr(3); // MA_NOACTIVATE: dragging must not steal keyboard focus.
            }
            if (message == DisplayChange || message == SettingChange || message == DpiChange)
                Dispatcher.BeginInvoke(new Action(KeepOnScreen));
            return IntPtr.Zero;
        }

        internal void PlaceToast(Window toast)
        {
            var target = new WindowInteropHelper(toast).Handle;
            if (!TryGetBounds(out var pet, out var area) || !GetWindowRect(target, out var card)) return;
            int x = pet.Left + (pet.Width - card.Width) / 2;
            int above = pet.Top - area.Top;
            int below = area.Bottom - pet.Bottom;
            int y = above >= card.Height || above >= below ? pet.Top - card.Height : pet.Bottom;
            MoveWithin(target, card, area, x, y);
        }

        private bool TryGetBounds(out NativeRect rect, out NativeRect area, PetDock? saved = null)
        {
            rect = area = default;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!IsVisible || handle == IntPtr.Zero || !GetWindowRect(handle, out rect)) return false;
            var monitor = saved is PetDock dock
                ? MonitorFromPoint(new NativePoint { X = dock.X, Y = dock.Y }, 2)
                : MonitorFromWindow(handle, 2);
            if (!GetMonitorInfo(monitor, ref info)) return false;
            area = info.Work;
            return true;
        }

        private static void MoveWithin(IntPtr target, NativeRect rect, NativeRect area, int x, int y)
        {
            x = Math.Max(area.Left, Math.Min(x, area.Right - rect.Width));
            y = Math.Max(area.Top, Math.Min(y, area.Bottom - rect.Height));
            if (x != rect.Left || y != rect.Top)
                SetWindowPos(target, IntPtr.Zero, x, y, 0, 0, 0x01 | 0x04 | 0x10); // Move only, no activation.
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public NativeRect Bounds, Work; public int Flags; }
        [StructLayout(LayoutKind.Sequential)]
        private struct LastInputInfo { public uint Size, Time; }
        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LastInputInfo info);
        [DllImport("user32.dll")]
        private static extern uint GetDoubleClickTime();
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(NativePoint point, uint flags);
        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);
    }
}
