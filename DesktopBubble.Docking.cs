using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace RestReminder
{
    public partial class DesktopBubble
    {
        private readonly DispatcherTimer peekDelay = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(650)
        };
        private PetDock? savedPosition;
        private bool dragging, hovering;
        internal PetEdge DockedEdge { get; private set; }

        private void InitializeDocking()
        {
            savedPosition = PetImage.Local.LoadDock();
            SelectEdge(savedPosition?.Edge ?? PetEdge.None);
            peekDelay.Tick += (_, _) => UpdatePeek(immediate: true);
            Orb.MouseEnter += (_, _) => { hovering = true; UpdatePeek(); };
            Orb.MouseLeave += (_, _) => { hovering = false; UpdatePeek(); };
            Orb.ContextMenu.Opened += (_, _) => UpdatePeek();
            Orb.ContextMenu.Closed += (_, _) => UpdatePeek();
            Loaded += (_, _) => KeepOnScreen();
        }

        private void SelectEdge(PetEdge edge)
        {
            DockedEdge = edge;
            DockItem.Header = edge == PetEdge.None ? "贴边探头" : "取消贴边";
        }

        private void ToggleDock(object sender, RoutedEventArgs e) => DockAfterDrop(toggle: true);

        internal void DockAfterDrop(bool toggle = false)
        {
            if (!TryGetBounds(out var rect, out var area)) return;
            // The actual pixel width follows the monitor's DPI, even on a
            // negative-origin display. Snap when within 16 device-independent units.
            int threshold = (int)Math.Round(16 * rect.Width / Width);
            int cx = rect.Left + rect.Width / 2, cy = rect.Top + rect.Height / 2;
            if (toggle && DockedEdge != PetEdge.None)
            {
                int inset = threshold * 2;
                if (DockedEdge == PetEdge.Left) cx += inset;
                if (DockedEdge == PetEdge.Right) cx -= inset;
                if (DockedEdge == PetEdge.Top) cy += inset;
                if (DockedEdge == PetEdge.Bottom) cy -= inset;
                SelectEdge(PetEdge.None);
            }
            else
            {
                SelectEdge(PetDock.Nearest(rect.Left - area.Left, rect.Top - area.Top,
                    area.Right - rect.Right, area.Bottom - rect.Bottom, toggle ? int.MaxValue : threshold));
            }

            var position = PlacePet(new PetDock(DockedEdge, cx, cy), rect, area);
            PetImage.Local.SaveDock(position);
            UpdatePeek();
        }

        private void ApplyPetSize()
        {
            // The settings dialog hides this window. Capture its old center
            // before enlarging it so an adjacent monitor cannot take the pet.
            double side = PetSize.Side(PetImage.Local.SizePercent);
            if (Width == side && Height == side) return;
            if (savedPosition == null && TryGetBounds(out var rect, out _))
                savedPosition = new PetDock(DockedEdge, rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
            Width = Height = side;
        }

        private void KeepOnScreen()
        {
            if (dragging || !TryGetBounds(out var rect, out var area, savedPosition)) return;
            var position = savedPosition ?? new PetDock(DockedEdge,
                rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
            savedPosition = null;
            PlacePet(position, rect, area);
        }

        private PetDock PlacePet(PetDock position, NativeRect rect, NativeRect area)
        {
            var (x, y) = position.Position(rect.Width, rect.Height, area.Left, area.Top, area.Right, area.Bottom);
            MoveWithin(handle, rect, area, x, y);
            return new PetDock(position.Edge, x + rect.Width / 2, y + rect.Height / 2);
        }

        private void UpdatePeek(bool immediate = false)
        {
            bool tuck = DockedEdge != PetEdge.None && IsVisible && !dragging && !IsMouseCaptured &&
                !hovering && !Orb.ContextMenu.IsOpen &&
                !pendingClick.IsEnabled && !behavior.IsTemporary(clock.Elapsed);
            if (!tuck || immediate)
            {
                peekDelay.Stop();
                SetPeek(tuck ? DockedEdge : PetEdge.None, animate: IsVisible);
            }
            else if (Pet.PeekEdge != DockedEdge && !peekDelay.IsEnabled)
                peekDelay.Start();
        }

        private void SetPeek(PetEdge edge, bool animate)
        {
            var old = Pet.PeekEdge;
            if (edge == old) return;
            bool peek = edge != PetEdge.None;
            var side = peek ? edge : old;
            bool custom = PetImage.Kind == PetKind.Custom;
            Pet.SetPeek(edge);

            // Keep the HWND inside this monitor. Limit both painting and the
            // clickable area to the strip containing the head when tucked in.
            double depth = Math.Ceiling(Width * .60);
            Rect strip = side switch
            {
                PetEdge.Left => new Rect(0, 0, depth, Height),
                PetEdge.Right => new Rect(Width - depth, 0, depth, Height),
                PetEdge.Top => new Rect(0, 0, Width, depth),
                _ => new Rect(0, Height - depth, Width, depth)
            };
            Orb.Clip = peek ? new RectangleGeometry(strip) : null;
            var (dx, dy, angle) = side switch
            {
                PetEdge.Left => (-1, 0, 90),
                PetEdge.Right => (1, 0, -90),
                PetEdge.Top => (0, -1, 180),
                _ => (0, 1, 0)
            };
            // A custom picture has no separate head artwork. Keep its decoder
            // running and slide the top half of the original image into view.
            var transforms = new TransformGroup();
            if (custom && peek)
                transforms.Children.Add(new RotateTransform(angle));
            double end = custom && peek ? Width * .40 : 0;
            var slide = new TranslateTransform(dx * end, dy * end);
            transforms.Children.Add(slide);
            Pet.RenderTransform = transforms;
            if (!animate) return;

            double start = peek ? (custom ? 0 : Width * .2) : Width * .4;
            int direction = dx == 0 ? dy : dx;
            var motion = new DoubleAnimation(direction * start, direction * end, TimeSpan.FromMilliseconds(190))
            {
                FillBehavior = FillBehavior.Stop,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            };
            slide.BeginAnimation(dx == 0 ? TranslateTransform.YProperty : TranslateTransform.XProperty, motion);
        }
    }
}
