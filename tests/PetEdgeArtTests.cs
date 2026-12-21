using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestReminder.Tests
{
    internal static partial class PetArtTests
    {
        private static void CheckEdges()
        {
            var kinds = new[] { PetKind.Pikachu, PetKind.Panda, PetKind.Cat };
            var edges = new[] { PetEdge.Left, PetEdge.Right, PetEdge.Top, PetEdge.Bottom };
            var actions = new[] { PetAction.Idle, PetAction.Sleep };
            const int pitch = 264;
            int width = pitch * edges.Length, height = pitch * actions.Length * kinds.Length;
            var sheet = Paint(width, height, c =>
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(15, 23, 42)), null, new Rect(0, 0, width, height));
                for (int k = 0; k < kinds.Length; ++k)
                for (int a = 0; a < actions.Length; ++a)
                for (int e = 0; e < edges.Length; ++e)
                {
                    c.PushTransform(new TranslateTransform(4 + e * pitch, 4 + (k * actions.Length + a) * pitch));
                    c.DrawRectangle(PanelFill, null, new Rect(0, 0, 256, 256));
                    PeekArt.Draw(c, kinds[k], edges[e], actions[a], 2.1);
                    c.Pop();
                }
            });
            SavePng("PetEdges", sheet);

            foreach (var kind in kinds)
            foreach (var edge in edges)
            {
                byte[] Sample(PetAction action, double seconds)
                {
                    var image = Paint(256, 256, c => PeekArt.Draw(c, kind, edge, action, seconds));
                    var pixels = new byte[256 * 256 * 4];
                    image.CopyPixels(pixels, 1024, 0);
                    CheckEdgePixels(pixels, edge, $"{kind} {edge} {action} at {seconds}s");
                    return pixels;
                }

                var idle = Sample(PetAction.Idle, 2.1);
                var sleep = Sample(PetAction.Sleep, 2.1);
                if (!Changed(idle, sleep))
                    throw new Exception($"{kind} {edge} never closes its eyes");
                if (!Changed(idle, Sample(PetAction.Idle, 1.32)) ||
                    !Changed(sleep, Sample(PetAction.Sleep, 3.75)))
                    throw new Exception($"{kind} {edge} stops moving while peeking");
            }
            Console.WriteLine("PASS  All three pets peek, blink and breathe at each screen edge");
        }

        private static void CheckEdgePixels(byte[] pixels, PetEdge edge, string label)
        {
            // Measure alpha from the work-area edge, including the paws. Measuring the
            // drawing bounds alone would count the transparent 256 x 256 background.
            int rim = 0, depth = 0, solid = 0;
            for (int y = 0; y < 256; ++y)
            for (int x = 0; x < 256; ++x)
            {
                if (pixels[(y * 256 + x) * 4 + 3] < 128) continue;
                int distance = edge switch
                {
                    PetEdge.Left => x,
                    PetEdge.Right => 255 - x,
                    PetEdge.Top => y,
                    _ => 255 - y
                };
                int along = edge == PetEdge.Left || edge == PetEdge.Right ? y : x;
                if (along == 0 || along == 255)
                    throw new Exception($"{label} is clipped along the wrong axis");
                if (distance < 5) ++rim;
                depth = Math.Max(depth, distance + 1);
                ++solid;
            }
            if (solid < 3000 || solid > 28000 || depth < 40 || depth > 164 || rim < 60)
                throw new Exception($"{label} invalid peek: depth {depth}, solid {solid}, edge coverage {rim}");
        }

        private static void ExportEdgePreview()
        {
            const int width = 720, height = 344, inset = 12, size = 208;
            var canvas = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            var border = new SolidColorBrush(Color.FromRgb(83, 98, 142));
            var title = new SolidColorBrush(Color.FromRgb(255, 244, 219));
            var subtitle = new SolidColorBrush(Color.FromRgb(203, 215, 252));
            var wallpaper = new LinearGradientBrush(Color.FromRgb(27, 41, 71), Color.FromRgb(60, 60, 108), 39);
            var star = Geometry.Parse("M0 -1Q.08 -.11 .86 0Q.08 .11 0 1Q-.08 .11 -.86 0Q-.08 -.11 0 -1Z");
            var desktop = Paint(width, height, c =>
            {
                c.DrawRectangle(canvas, null, new Rect(0, 0, width, height));
                c.DrawRoundedRectangle(wallpaper, new Pen(border, 1),
                    new Rect(inset - .5, inset - .5, width - 2 * inset + 1, height - 2 * inset + 1), 18, 18);

                void Shine(int x, int y, int r, Brush fill)
                {
                    c.PushTransform(new MatrixTransform(r, 0, 0, r, x, y));
                    c.DrawGeometry(fill, null, star);
                    c.Pop();
                }
                Shine(105, 61, 8, title);
                Shine(226, 101, 4, subtitle);
                Shine(510, 82, 6, subtitle);
                Shine(598, 48, 4, title);
                Shine(134, 284, 5, subtitle);
                Shine(216, 249, 7, title);
                Shine(480, 259, 4, subtitle);
                Shine(621, 278, 9, title);

                void Caption(string text, int y, int fontSize, FontWeight weight, Brush brush)
                {
                    var face = new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal, weight, FontStretches.Normal);
                    var label = new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"),
                        FlowDirection.LeftToRight, face, fontSize, brush, 1);
                    c.DrawText(label, new Point(Math.Round((width - label.Width) / 2), Math.Round(y - label.Height / 2)));
                }
                Caption("贴边探头", 156, 25, FontWeights.Bold, title);
                Caption("拖到屏幕边缘，鼠标移入时露出全身", 191, 15, FontWeights.Normal, subtitle);
            });
            BitmapSource Render(double elapsed) => Paint(width, height, c =>
            {
                c.DrawImage(desktop, new Rect(0, 0, width, height));
                void Peek(PetEdge edge, int x, int y, double phase)
                {
                    c.PushTransform(new MatrixTransform(size / 256.0, 0, 0, size / 256.0, x, y));
                    PeekArt.Draw(c, PetKind.Pikachu, edge, PetAction.Idle, (elapsed + phase) % 6);
                    c.Pop();
                }
                Peek(PetEdge.Left, inset, (height - size) / 2, 0);
                Peek(PetEdge.Top, (width - size) / 2, inset, 2.1);
                Peek(PetEdge.Right, width - inset - size, (height - size) / 2, 3.5);
                Peek(PetEdge.Bottom, (width - size) / 2, height - inset - size, 5.6);
            });
            ExportPreview("EdgePeek", Render(0), Render, 0, 248,
                canvas.Color, border.Color, title.Color, subtitle.Color);
        }
    }
}
