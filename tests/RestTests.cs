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
            Check(regular.Presentation == null && regular.Avatar.Action == PetAction.Wave,
                "Other reminders still use the compact waving card");
            regular.Close();

            var renamed = new ActivityToast("放下手机，给眼睛和肩膀休息一下，准备睡觉啦", "每天 22:30", true, bedtime: true);
            var sign = renamed.Presentation!.Sign;
            Render(renamed, "RestRenamed");
            Check(sign.Message.Text.StartsWith("放下手机") && sign.TimeLabel.Text.Contains("22:30"),
                "The edited bedtime keeps its custom message and schedule on the sign");
            Click(sign.Later);
            Check(!renamed.Snoozed, "Rest preview cannot change the actual reminder");

            foreach (var kind in new[] { PetKind.Panda, PetKind.Cat, PetKind.Pikachu })
            {
                PetImage.SelectKind(kind);
                var alert = new ActivityToast("该休息了", "每天 23:00", false);
                var board = alert.Presentation!.Sign;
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
            var alert = new ActivityToast("该休息了", "每天 23:00", false, bubble) { Opacity = 0 };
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
                    alert.Presentation!.Sign.IsHitTestVisible, "Live sign is centered on the pet's own display");
                var art = (DrawingImage)alert.Presentation!.Sign.Mascot.Source;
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
