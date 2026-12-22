using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestReminder.Tests
{
    internal static partial class PetArtTests
    {
        private static void ExportRestPreview()
        {
            const int width = 700, height = 370;
            const double scale = .75;
            var area = new Rect(0, 0, width, height);
            var origin = new Rect(width - 96, height - 112, 86, 86);
            var signBounds = new Rect((width - 480 * scale) / 2, (height - 440 * scale) / 2,
                480 * scale, 440 * scale);

            // Reuse the application's night landscape as a sample wallpaper. Mirror
            // it so the moon and cabin sit on the opposite side from the launch.
            BitmapSource Snapshot(FrameworkElement visual, int w, int h)
            {
                visual.Measure(new Size(w, h));
                visual.Arrange(new Rect(0, 0, w, h));
                visual.UpdateLayout();
                var result = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                result.Render(visual);
                return result;
            }

            var landscape = Snapshot(new NightScene(), width, height);
            var desktop = Paint(width, height, c =>
            {
                c.DrawRectangle(PetDrawing.Paint("11172C"), null, area);
                c.PushTransform(new MatrixTransform(-1, 0, 0, 1, width, 0));
                c.DrawImage(landscape, area);
                c.Pop();
                c.DrawRectangle(PetDrawing.Paint("41121939"), null, area);
            });
            var walk = new RestSign("起来走一走", "每 60 分钟", false);
            var water = new RestSign("喝水", "每 45 分钟", false);
            RenderOptions.SetBitmapScalingMode(walk, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(water, BitmapScalingMode.HighQuality);
            BitmapSource Render(double elapsed) => Paint(width, height, c =>
            {
                c.DrawImage(desktop, area);
                // Open on the activity sign for static thumbnails. Each three-second
                // segment leaves the pet at its original spot before the next jump.
                double phase = (elapsed + 1.32) % 6;
                var sign = phase < 3 ? walk : water;
                double t = phase % 3;
                bool idle = t >= 2.55;
                var frame = RestFlight.At(idle ? 0 : t, area, origin, scale);
                if (idle || frame.Opacity > 0)
                {
                    Rect actor = idle ? origin : frame.Actor;
                    c.PushOpacity(idle ? 1 : frame.Opacity);
                    c.PushTransform(new MatrixTransform(actor.Width / 256, 0, 0, actor.Height / 256, actor.X, actor.Y));
                    PikachuArt.Draw(c, idle ? PetAction.Idle : PetAction.Jump, t);
                    c.Pop();
                    c.Pop();
                }
                if (!idle)
                {
                    sign.DrawAt(t);
                    c.DrawImage(Snapshot(sign, 480, 440), signBounds);
                }
            });

            ExportPreview("RestJump", Render(0), Render, 0, 249, Colors.White,
                Color.FromRgb(255, 222, 93), Color.FromRgb(255, 100, 58), Color.FromRgb(64, 37, 42));
        }
    }
}
