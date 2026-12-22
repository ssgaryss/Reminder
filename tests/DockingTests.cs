using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RestReminder.Tests
{
    internal static partial class Tests
    {
        private static void DockGeometry()
        {
            Check(PetDock.Nearest(16, 200, 400, 80, 16) == PetEdge.Left &&
                  PetDock.Nearest(17, 200, 400, 80, 16) == PetEdge.None,
                "Only a drop within the edge threshold attaches the pet");
            Check(PetDock.Nearest(400, 40, -15, 80, 16) == PetEdge.Right &&
                  PetDock.Nearest(3, -5, 800, 700, 16) == PetEdge.Top &&
                  PetDock.Nearest(900, 500, 5, 1, 16) == PetEdge.Bottom,
                "Drops beyond an edge and near corners choose the nearest edge");
            Check(new PetDock(PetEdge.Left, -1900, -500).Position(174, 174, -1920, -360, 0, 680) == (-1920, -360) &&
                  new PetDock(PetEdge.Right, -80, 200).Position(174, 174, -1920, -360, 0, 680) == (-174, 113),
                "Docking on a scaled secondary display stays in its negative-coordinate work area");
            Check(new PetDock(PetEdge.Top, 600, 450).Position(116, 116, 0, 48, 1920, 1040) == (542, 48) &&
                  new PetDock(PetEdge.Bottom, 600, 1200).Position(116, 116, 0, 48, 1920, 1040) == (542, 924) &&
                  new PetDock(PetEdge.None, -1200, 1100).Position(116, 116, 0, 48, 1920, 1040) == (0, 924),
                "Taskbar and removed displays leave the whole window reachable");
            var saved = PetDock.Parse(new PetDock(PetEdge.Right, -58, 230).ToString());
            Check(saved.HasValue && saved.Value.X == -58 && saved.Value.Y == 230 &&
                  saved.Value.Edge == PetEdge.Right && PetDock.Parse("Left,?,0") == null &&
                  PetDock.Parse("Invalid,0,0") == null && PetDock.Parse("2,2147483647,0") == null,
                "Pet placement round-trips and invalid settings fall back safely");
        }

        // Let the real WPF timers advance. The synthetic routed events below
        // never move the user's mouse or send input to another window.
        private static void Pump(int milliseconds)
        {
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
        }

        private static void DockWindow(DesktopBubble bubble)
        {
            void Hover(bool enter) => bubble.Orb.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount)
            {
                RoutedEvent = enter ? Mouse.MouseEnterEvent : Mouse.MouseLeaveEvent
            });
            void Toggle() => bubble.DockItem.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            var area = SystemParameters.WorkArea;
            bubble.Left = area.Left + 4;
            bubble.Top = area.Top + (area.Height - bubble.Height) / 2;
            bubble.DockAfterDrop();
            Hover(false);
            Pump(900);
            Check(bubble.DockedEdge == PetEdge.Left && bubble.Pet.PeekEdge == PetEdge.Left &&
                bubble.Orb.Clip != null && bubble.Orb.Clip.Bounds.Width < bubble.Width * .7 &&
                PetImage.Local.LoadDock()?.Edge == PetEdge.Left,
                "A drop near the left edge shows a clipped head and saves the dock");
            var image = new RenderTargetBitmap(116, 116, 96, 96, PixelFormats.Pbgra32);
            image.Render(bubble.Orb);
            var pixels = new byte[116 * 116 * 4];
            image.CopyPixels(pixels, 116 * 4, 0);
            int painted = 0, outside = 0;
            for (int i = 0; i < 116 * 116; ++i)
            {
                byte alpha = pixels[4 * i + 3];
                if (alpha >= 128) ++painted;
                if (i % 116 > 71 && alpha != 0) ++outside;
            }
            Check(painted > 500 && outside == 0, "The actual desktop control paints only the peeking strip");
            Hover(true);
            Check(bubble.Pet.PeekEdge == PetEdge.None && bubble.Orb.Clip == null,
                "Hover immediately restores the full body and drag target");
            Hover(false);
            Pump(110);
            Check(bubble.Pet.PeekEdge == PetEdge.None, "Crossing the edge does not immediately hide the pet");
            Pump(700);
            Check(bubble.Pet.PeekEdge == PetEdge.Left, "Leaving the pet restores its peek after a short delay");
            RestWindow(bubble);

            var card = new ActivityToast("喝水", "", false, bubble) { Opacity = 0 };
            try
            {
                card.Show();
                Check(bubble.Pet.PeekEdge == PetEdge.None && bubble.Pet.Action == PetAction.Wave,
                    "An attached reminder reveals the full waving pet");
                Pump(3780);
                Check(bubble.Pet.PeekEdge == PetEdge.None && bubble.Pet.Action != PetAction.Wave,
                    "The pet remains out while a reminder is still visible");
            }
            finally { card.Close(); }
            Pump(750);
            Check(bubble.Pet.PeekEdge == PetEdge.Left, "Closing the reminder allows the pet to tuck back in");
            bubble.Hide();
            Check(bubble.Pet.PeekEdge == PetEdge.None, "Hiding removes the peek clip and animation");
            bubble.Show();
            Check(bubble.Pet.PeekEdge == PetEdge.Left, "Showing the pet restores its edge");

            var copy = new DesktopBubble(() => { }, () => { }, () => "") { Opacity = 0 };
            try
            {
                copy.Show();
                Check(copy.DockedEdge == PetEdge.Left && copy.Pet.PeekEdge == PetEdge.Left &&
                    Math.Abs(copy.Left - bubble.Left) < 2 && Math.Abs(copy.Top - bubble.Top) < 2,
                    "A new window restores the saved side and screen position");
            }
            finally { copy.Close(); }

            // A wide user picture must rotate about its own center rather than
            // the corner of the square desktop window.
            var original = PetImage.Local;
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "PetDock-" + Guid.NewGuid().ToString("N"));
            var picture = new DrawingImage(new GeometryDrawing(Brushes.Gold, null,
                new RectangleGeometry(new Rect(0, 0, 120, 60))));
            var custom = new PetImage.Library(folder, picture);
            try
            {
                custom.SelectKind(PetKind.Custom);
                custom.SaveDock(original.LoadDock()!.Value);
                PetImage.Local = custom;
                var userPet = new DesktopBubble(() => { }, () => { }, () => "") { Opacity = 0 };
                try
                {
                    userPet.Show();
                    Pump(300);
                    image = new RenderTargetBitmap(116, 116, 96, 96, PixelFormats.Pbgra32);
                    image.Render(userPet.Orb);
                    image.CopyPixels(pixels, 116 * 4, 0);
                    bool Visible(int x, int y) => pixels[(y * 116 + x) * 4 + 3] > 128;
                    Check(userPet.Pet.Source == picture && Visible(5, 15) && Visible(5, 100) && !Visible(60, 60),
                        "A wide custom image stays centered and partly visible after docking");
                }
                finally { userPet.Close(); }
            }
            finally
            {
                PetImage.Local = original;
                System.IO.File.Delete(System.IO.Path.Combine(folder, "PetPosition.txt"));
                System.IO.File.Delete(System.IO.Path.Combine(folder, "PetMode.txt"));
                System.IO.Directory.Delete(folder);
            }
            Toggle();
            Check(bubble.DockedEdge == PetEdge.None && bubble.Pet.PeekEdge == PetEdge.None &&
                PetImage.Local.LoadDock()?.Edge == PetEdge.None, "Menu command undocks the pet");
            Toggle();
            Check(bubble.DockedEdge == PetEdge.Left, "Menu command selects the closest edge");
            bubble.Left = area.Left + (area.Width - bubble.Width) / 2;
            bubble.DockAfterDrop();
            Check(bubble.DockedEdge == PetEdge.None && bubble.Orb.Clip == null,
                "Dragging away from the side clears the dock");
        }
    }
}
