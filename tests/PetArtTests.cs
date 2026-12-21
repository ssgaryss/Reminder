using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestReminder.Tests
{
    internal static class PetArtTests
    {
        private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;

        private static RenderTargetBitmap Paint(int width, int height, Action<DrawingContext> paint)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) paint(dc);
            var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            return image;
        }

        internal static void Run(bool preview)
        {
            var samples = new[] {
                new[] { 0.0, .9, 1.68, 2.7 },
                new[] { .115, .215, .44, .765 },
                new[] { .32, .61, .75, 1.12 },
                new[] { 0, .85, 1.75, 2.46 }
            };
            var sheet = Paint(1024, 1024, c =>
            {
                c.DrawRectangle(new SolidColorBrush(Color.FromRgb(41, 47, 75)), null, new Rect(0, 0, 1024, 1024));
                for (int row = 0; row < 4; row++)
                    for (int col = 0; col < 4; col++)
                    {
                        c.PushTransform(new TranslateTransform(col * 256, row * 256));
                        CatArt.Draw(c, (PetAction)row, samples[row][col]);
                        c.Pop();
                    }
            });
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(sheet));
            using var file = File.Create(Path.Combine(Folder, "CatArt.png"));
            png.Save(file);
            for (int row = 0; row < 4; row++)
            {
                int[] Frame(int col)
                {
                    var pixels = new int[256 * 256];
                    sheet.CopyPixels(new Int32Rect(col * 256, row * 256, 256, 256), pixels, 1024, 0);
                    return pixels;
                }
                if (Frame(0).SequenceEqual(Frame(2))) throw new Exception($"Action {(PetAction)row} is static");
            }
            foreach (PetAction action in Enum.GetValues(typeof(PetAction)))
            {
                for (int i = 0; i < 120; ++i)
                {
                    var frame = new DrawingGroup();
                    using (var dc = frame.Open()) CatArt.Draw(dc, action, i / 20.0);
                    if (!new Rect(-.01, -.01, 256.02, 256.02).Contains(frame.Bounds))
                        throw new Exception($"Clipped {action} at {i/20.0}s: {frame.Bounds}");
                }
            }
            Console.WriteLine("PASS  All four original poses animate within the stage");
            if (preview) ExportPreview(sheet);
        }

        private static void ExportPreview(BitmapSource samples)
        {
            // Use the exact same vector artwork and motion curves as the desktop window.
            var labels = new[] { "待机", "单击跳跃", "提醒挥手", "空闲睡觉" };
            var encoder = new GifBitmapEncoder();
            var background = new SolidColorBrush(Color.FromRgb(29, 35, 62));
            // Use a shared palette without dithering, so stationary pixels don't shimmer.
            var colors = new BitmapPalette(samples, 220).Colors.ToList();
            colors.Add(background.Color);
            colors.Add(Colors.AliceBlue);
            var palette = new BitmapPalette(colors);
            var indices = new System.Collections.Generic.Dictionary<int, byte>();
            byte Nearest(int color)
            {
                if (indices.TryGetValue(color, out byte ix)) return ix;
                int best = int.MaxValue;
                for (int i = 0; i < colors.Count; ++i)
                {
                    int r = (color >> 16 & 255) - colors[i].R;
                    int g = (color >> 8 & 255) - colors[i].G;
                    int b = (color & 255) - colors[i].B;
                    int distance = r * r + g * g + b * b;
                    if (distance < best) { best = distance; ix = (byte)i; }
                }
                return indices[color] = ix;
            }
            var font = new Typeface("Microsoft YaHei UI");
            for (int step = 0; step < 100; ++step)
            {
                var frame = Paint(640, 186, c =>
                {
                    c.DrawRectangle(background, null, new Rect(0, 0, 640, 186));
                    for (int index = 0; index < 4; ++index)
                    {
                        double t = step * .06;
                        if (index == 1) t = t % 2.0;
                        if (index == 2) t %= 3;
                        var pose = index == 1 && t >= 1.15 ? PetAction.Idle : (PetAction)index;
                        c.PushTransform(new TranslateTransform(index * 160 + 8, 5));
                        c.PushTransform(new ScaleTransform(.5625, .5625));
                        CatArt.Draw(c, pose, t);
                        c.Pop(); c.Pop();
                        var label = new FormattedText(labels[index], CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                            font, 15, Brushes.AliceBlue, 1);
                        c.DrawText(label, new Point(80 + 160 * index - label.Width / 2, 152));
                    }
                });
                int[] pixels = new int[640 * 186];
                frame.CopyPixels(pixels, 640 * 4, 0);
                var indexed = BitmapSource.Create(640, 186, 96, 96, PixelFormats.Indexed8,
                    palette, Array.ConvertAll(pixels, Nearest), 640);
                encoder.Frames.Add(BitmapFrame.Create(indexed));
            }
            using var stream = new MemoryStream();
            encoder.Save(stream);
            byte[] bytes = stream.ToArray();
            int header = 13 + ((bytes[10] & 128) != 0 ? 3 * (2 << (bytes[10] & 7)) : 0);
            using var output = File.Create(Path.Combine(Folder, "PetActions.gif"));
            output.Write(bytes, 0, header);
            byte[] loop = { 33, 255, 11, 78, 69, 84, 83, 67, 65, 80, 69, 50, 46, 48, 3, 1, 0, 0, 0 };
            output.Write(loop, 0, loop.Length);
            // WIC omits playback timing. Add a 60 ms control block before each opaque frame.
            byte[] delay = { 33, 249, 4, 0, 6, 0, 0, 0 };
            for (int p = header; p < bytes.Length && bytes[p] != 0x3b;)
            {
                int start = p;
                if (bytes[p] == 0x21)
                {
                    p += 2;
                }
                else if (bytes[p] == 0x2c)
                {
                    int flags = bytes[p + 9];
                    p += 11 + ((flags & 128) != 0 ? 3 * (2 << (flags & 7)) : 0);
                }
                else throw new InvalidDataException("Unexpected GIF block");
                while (bytes[p] != 0) p += 1 + bytes[p];
                p++;
                if (bytes[start] == 0x2c)
                {
                    output.Write(delay, 0, delay.Length);
                    output.Write(bytes, start, p - start);
                }
            }
            output.WriteByte(0x3b);
            output.Close();
            var preview = File.ReadAllBytes(Path.Combine(Folder, "PetActions.gif"));
            var sample = new PngBitmapEncoder();
            sample.Frames.Add(BitmapFrame.Create(AnimatedPet.RenderFrame(preview, 7)));
            using var first = File.Create(Path.Combine(Folder, "PetActions.png"));
            sample.Save(first);
        }
    }
}
