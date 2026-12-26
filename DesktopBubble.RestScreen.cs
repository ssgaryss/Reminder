using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace RestReminder
{
    public partial class DesktopBubble
    {
        internal static (Rect area, Rect origin) RestScreen(DesktopBubble? pet, double dpi)
        {
            if (pet != null && pet.TryGetBounds(out var box, out var work))
                return (new Rect(work.Left, work.Top, work.Width, work.Height),
                    new Rect(box.Left, box.Top, box.Width, box.Height));

            // Previews launched from the settings window still use its monitor.
            var main = Application.Current?.MainWindow;
            var hwnd = main == null ? IntPtr.Zero : new WindowInteropHelper(main).Handle;
            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            Rect area;
            if (GetMonitorInfo(MonitorFromWindow(hwnd, 2), ref info))
                area = new Rect(info.Work.Left, info.Work.Top, info.Work.Width, info.Work.Height);
            else
            {
                area = SystemParameters.WorkArea;
                area.Scale(dpi, dpi);
            }
            if (main is MainWindow settings && settings.Pet.IsVisible && settings.Pet.ActualWidth > 0)
            {
                var petView = settings.Pet;
                var startPoint = petView.PointToScreen(new Point());
                var endPoint = petView.PointToScreen(new Point(petView.ActualWidth, petView.ActualHeight));
                return (area, new Rect(startPoint, endPoint));
            }
            double size = Math.Min(PetSize.Side(PetImage.Local.SizePercent) * dpi, Math.Min(area.Width, area.Height));
            var start = new Rect(area.Right - size - 10 * dpi, area.Top + (area.Height - size) * .76, size, size);
            return (area, start);
        }

        internal static void MoveRestWindow(IntPtr hwnd, int x, int y)
        {
            // Move without activation, resizing, or modifying the topmost state.
            SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x01 | 0x04 | 0x10);
        }
    }
}
