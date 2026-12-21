using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;

namespace RestReminder
{
    public partial class DesktopBubble : Window
    {
        private readonly Action restore;
        private readonly Action exit;
        private readonly Func<string> tooltip;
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
            IsVisibleChanged += (_, _) =>
            {
                if (!IsVisible) return;
                Pet.Source = PetImage.Current;
                KeepOnScreen();
            };
        }

        private void ShowStatus(object sender, ToolTipEventArgs e) => Status.Text = tooltip();
        private void RestoreWindow(object sender, RoutedEventArgs e) => restore();
        private void ExitReminder(object sender, RoutedEventArgs e) => exit();

        private void StartDrag(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount == 2)
            {
                restore();
                return;
            }
            dragStart = e.GetPosition(this);
            CaptureMouse();
        }

        private void MoveBubble(object sender, MouseEventArgs e)
        {
            if (!IsMouseCaptured || e.LeftButton != MouseButtonState.Pressed) return;
            var delta = e.GetPosition(this) - dragStart;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            ReleaseMouseCapture();
            if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove();
            KeepOnScreen();
        }

        private void EndDrag(object sender, MouseButtonEventArgs e) => ReleaseMouseCapture();

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(WindowMessage);
        }

        private IntPtr WindowMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int MouseActivate = 0x21, DisplayChange = 0x7E, SettingChange = 0x1A;
            if (message == MouseActivate)
            {
                handled = true;
                return new IntPtr(3); // MA_NOACTIVATE: dragging must not steal keyboard focus.
            }
            if (message == DisplayChange || message == SettingChange)
                Dispatcher.BeginInvoke(new Action(KeepOnScreen));
            return IntPtr.Zero;
        }

        // Compare native screen pixels on the nearest display, including monitors
        // with a different scale or a negative origin. Exclude the taskbar.
        private void KeepOnScreen()
        {
            if (TryGetBounds(out var rect, out var area))
                MoveWithin(handle, rect, area, rect.Left, rect.Top);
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

        private bool TryGetBounds(out NativeRect rect, out NativeRect area)
        {
            rect = area = default;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!IsVisible || handle == IntPtr.Zero || !GetWindowRect(handle, out rect) ||
                !GetMonitorInfo(MonitorFromWindow(handle, 2), ref info)) return false;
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
        private struct NativeRect
        {
            public int Left, Top, Right, Bottom;
            public int Width => Right - Left;
            public int Height => Bottom - Top;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public NativeRect Bounds, Work; public int Flags; }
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
