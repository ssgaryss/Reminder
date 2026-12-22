using System;
using System.Windows;
using System.Windows.Media;

namespace RestReminder.Tests
{
    internal static partial class Tests
    {
        private static void RestTrajectory()
        {
            foreach (var (area, dpi) in new[]
            {
                (new Rect(0, 0, 1920, 1040), 1.0), (new Rect(-3840, -360, 3840, 2100), 1.5),
                (new Rect(0, 40, 5120, 1400), 1.0), (new Rect(0, 0, 390, 330), 1.0)
            })
            {
                double scale = Math.Min(dpi, Math.Min(area.Width / 480, area.Height / 440));
                double w = 480 * scale, h = 440 * scale;
                Rect origin = new Rect(area.Right - 116 * dpi, area.Bottom - 116 * dpi, 116 * dpi, 116 * dpi);
                for (int i = 0; i <= 100; i++)
                {
                    double t = i / 100.0;
                    var frame = RestFlight.At(t, area, origin, scale);
                    var pos = RestFlight.WindowPosition(area, frame.Actor, scale, t);
                    var host = new Rect(pos.X, pos.Y, w, h);
                    var limit = area;
                    limit.Inflate(.01, .01);
                    if (!limit.Contains(host)) throw new Exception("Sign crosses the work area");
                    host.Inflate(.01, .01);
                    if (!host.Contains(frame.Actor)) throw new Exception($"Jump clipped at {t} in {area}");
                    if (i == 0 && frame.Actor != origin) throw new Exception("Jump starts away from the pet");
                    if (t >= .65 && (Math.Abs(host.X + host.Width / 2 - area.X - area.Width / 2) > .01 ||
                        Math.Abs(host.Y + host.Height / 2 - area.Y - area.Height / 2) > .01))
                        throw new Exception("The sign needs to land in the center");
                }
            }
            Check(true, "Rest flight reaches the center on small, ultrawide, scaled and negative-origin displays");
        }

        private static void RestControls()
        {
            var regular = new ActivityToast("喝水", "每 45 分钟", false);
            var water = regular.Presentation.Sign;
            Render(regular, "Water");
            Check(water.Message.Text == "喝水" && water.TimeLabel.Text == "每 45 分钟",
                "A custom interval reminder uses the sign with its own message and schedule");
            Click(water.Later);
            Check(regular.Snoozed, "A real water reminder can be snoozed from its sign");

            const string longTitle = "记得整理明天出门要带的文件和雨伞，顺便给手机和耳机充上电哦！";
            var renamed = new ActivityToast(longTitle, "每天 22:30", true);
            var sign = renamed.Presentation.Sign;
            Render(renamed, "RestRenamed");
            Check(longTitle.Length == 30 && sign.Message.Text == longTitle &&
                sign.Message.TextWrapping == TextWrapping.Wrap && sign.Message.ActualHeight > sign.Message.FontSize &&
                sign.TimeLabel.Text.Contains("每天 22:30"),
                "The sign wraps a full 30-character custom daily reminder and preserves the schedule");
            Click(sign.Later);
            Check(!renamed.Snoozed, "Daily preview cannot change the actual reminder");

            foreach (var kind in new[] { PetKind.Panda, PetKind.Cat, PetKind.Pikachu })
            {
                PetImage.SelectKind(kind);
                var alert = new ActivityToast("该休息了", "每天 23:00", false);
                var board = alert.Presentation.Sign;
                board.DrawAt(.2);
                Check(!board.IsHitTestVisible && board.Opacity == 0, $"The {kind} sign cannot be clicked while jumping");
                board.DrawAt(1.6);
                Render(alert, "Rest" + kind);
                Check(board.IsHitTestVisible && board.Opacity == 1 && board.Message.ActualHeight > 40,
                    $"The landed {kind} sign displays a large readable message");
                Click(board.Done);
                Check(!alert.Snoozed, "Acknowledging the sign dismisses without snoozing");
            }
        }

        private static void RestWindow(DesktopBubble bubble)
        {
            var saved = PetImage.Local.LoadDock();
            var original = DesktopBubble.RestScreen(bubble, 1);
            var alert = new ActivityToast("起来站一站", "每 60 分钟", false, bubble) { Opacity = 0 };
            try
            {
                alert.Show();
                Pump(110);
                Check(!bubble.Orb.IsVisible && alert.IsVisible && !alert.ShowActivated,
                    "Jump replaces the peeking pet without opening a second visible mascot");
                Pump(1110);
                var root = (FrameworkElement)alert.Content;
                var center = root.PointToScreen(new Point(root.ActualWidth / 2, root.ActualHeight / 2));
                Check(Math.Abs(center.X - original.area.Left - original.area.Width / 2) < 3 &&
                    Math.Abs(center.Y - original.area.Top - original.area.Height / 2) < 3 &&
                    alert.Presentation.Sign.IsHitTestVisible && alert.Presentation.Sign.Message.Text == "起来站一站",
                    "The activity sign is centered on the peeking pet's own display");
                var art = (DrawingImage)alert.Presentation.Sign.Mascot.Source;
                Check(CountUpdates(art) > 0, "Pet remains animated while gripping the sign");
                Click(alert.Presentation.Sign.Later);
                Check(alert.Snoozed && !alert.IsVisible && bubble.Orb.IsVisible && bubble.Pet.PeekEdge == PetEdge.Left &&
                    DesktopBubble.RestScreen(bubble, 1) == original && PetImage.Local.LoadDock().Equals(saved),
                    "Snooze restores the original pet and dock without rewriting placement");
                Check(CountUpdates(art) == 0, "No drawing timer continues after dismissal");
            }
            finally { if (alert.IsVisible) alert.Close(); }

            var cancelled = new ActivityToast("该休息了", "", true, bubble) { Opacity = 0 };
            cancelled.Show();
            Pump(80);
            cancelled.Close();
            Check(bubble.Orb.IsVisible && bubble.Pet.PeekEdge == PetEdge.Left,
                "Interrupting a preview mid-jump also returns the peeking pet");
        }
    }
}
