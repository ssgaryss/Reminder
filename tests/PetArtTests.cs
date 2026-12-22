using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RestReminder.Tests
{
    internal static partial class PetArtTests
    {
        private static readonly string Folder = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly SolidColorBrush PanelFill = new SolidColorBrush(Color.FromRgb(31, 43, 71));
        private delegate void DrawPet(DrawingContext c, PetAction action, double seconds, bool waking = false,
            double? ambient = null);

        private static RenderTargetBitmap Paint(int width, int height, Action<DrawingContext> paint)
        {
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen()) paint(dc);
            var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            return image;
        }

        private static void SavePng(string name, BitmapSource image)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using var file = File.Create(Path.Combine(Folder, name + ".png"));
            png.Save(file);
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
            SavePng("CatArt", sheet);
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
            var pandaSheet = CheckArt("Panda", PandaArt.Draw);
            var pikachuSheet = CheckArt("Pikachu", PikachuArt.Draw);
            CheckEdges();
            if (preview)
            {
                ExportCatPreview(sheet);
                ExportActionPreview("PandaActions", pandaSheet, PandaArt.Draw);
                ExportActionPreview("PikachuActions", pikachuSheet, PikachuArt.Draw);
                ExportEdgePreview();
                ExportRestPreview();
            }
        }

        // Ignore sub-pixel noise and stop comparing as soon as there's a visible change.
        private static bool Changed(byte[] a, byte[] b)
        {
            int changes = 0;
            for (int i = 0; i < a.Length; ++i)
                if (Math.Abs(a[i] - b[i]) >= 16 && ++changes >= 400) return true;
            return false;
        }

        private static BitmapSource CheckArt(string pet, DrawPet draw)
        {
            var poses = new[] {
                (PetAction.Idle,  false, new[] { 0.0, .78, 1.32, 2.7 }),
                (PetAction.Jump,  false, new[] { .14, .47, .81, .96 }),
                (PetAction.Wave,  false, new[] { .45, .7, .8, 2.1 }),
                (PetAction.Sleep, false, new[] { .25, .55, 1.5, 3.5 }),
                (PetAction.Idle,  true,  new[] { 0.0, .4, .76, 1.2 })
            };
            var transparent = Paint(1024, poses.Length * 256, c =>
            {
                for (int row = 0; row < poses.Length; ++row)
                {
                    var (action, waking, times) = poses[row];
                    for (int col = 0; col < times.Length; ++col)
                    {
                        c.PushTransform(new TranslateTransform(col * 256, row * 256));
                        draw(c, action, times[col], waking);
                        c.Pop();
                    }
                }
            });
            var sheet = Paint(transparent.PixelWidth, transparent.PixelHeight, c =>
            {
                var area = new Rect(0, 0, transparent.Width, transparent.Height);
                c.DrawRectangle(PanelFill, null, area);
                c.DrawImage(transparent, area);
            });
            SavePng(pet + "Art", sheet);

            byte[] Frame(PetAction action, double seconds, bool waking = false, double? ambient = null)
            {
                var image = Paint(256, 256, c => draw(c, action, seconds, waking, ambient));
                var pixels = new byte[256 * 256 * 4];
                image.CopyPixels(pixels, 1024, 0);
                return pixels;
            }

            void CheckBounds(PetAction action, double seconds, bool waking, double? ambient = null)
            {
                var frame = new DrawingGroup();
                using (var dc = frame.Open()) draw(dc, action, seconds, waking, ambient);
                if (!new Rect(-.01, -.01, 256.02, 256.02).Contains(frame.Bounds))
                    throw new Exception($"Clipped {pet} {action} at {seconds}s, waking={waking}, " +
                        $"ambient={ambient ?? seconds}s: {frame.Bounds}");
            }

            for (int row = 0; row < poses.Length; ++row)
            {
                var (action, waking, times) = poses[row];
                string name = waking ? "Wake" : action.ToString();
                var frames = new byte[times.Length][];
                for (int col = 0; col < times.Length; ++col)
                {
                    var pixels = frames[col] = new byte[256 * 256 * 4];
                    transparent.CopyPixels(new Int32Rect(col * 256, row * 256, 256, 256), pixels, 1024, 0);
                    int solid = 0, clear = 0;
                    for (int i = 3; i < pixels.Length; i += 4)
                    {
                        if (pixels[i] >= 128) ++solid;
                        if (pixels[i] == 0) ++clear;
                    }
                    if (solid < 8192 || clear < 8192)
                        throw new Exception($"{pet} {name} at {times[col]}s needs visible art on a transparent stage");
                }
                // The first and third jump samples are both crouches. Compare against mid-air.
                if (!Changed(frames[0], frames[action == PetAction.Jump ? 1 : 2]))
                    throw new Exception($"{pet} {name} is static");
                if (action == PetAction.Sleep && !Changed(frames[2], frames[3]))
                    throw new Exception($"{pet} stops moving once asleep");
                if (action != PetAction.Idle || waking)
                {
                    // An accidental fallback to animated idle would also pass a motion-only test.
                    int sample = action == PetAction.Sleep ? 2 : 1;
                    if (!Changed(frames[sample], Frame(PetAction.Idle, times[sample])))
                        throw new Exception($"{pet} {name} looks identical to idle");
                }
                for (int i = 0; i < (waking ? 28 : 120); ++i)
                    CheckBounds(action, i / 20.0, waking);

                // The action clock restarts while breathing, blinking and swaying continue.
                // Cross the key poses with independent phases without rasterizing each combination.
                foreach (double seconds in times)
                    for (double phase = .5; phase < 6; phase += 1)
                        CheckBounds(action, seconds, waking, phase);
            }

            // A click or reminder can interrupt sleep. Hold the ambient clock fixed to
            // distinguish the actual wake transition from breathing or drifting sleep marks.
            const double clock = 2.4;
            var asleep = Frame(PetAction.Sleep, clock);
            foreach (var (action, middle, peak) in new[] { (PetAction.Jump, .08, .47), (PetAction.Wave, .18, .8) })
            {
                if (Changed(asleep, Frame(action, 0, true, clock)))
                    throw new Exception($"{pet} snaps out of sleep when starting {action}");
                var rising = Frame(action, middle, true, clock);
                if (!Changed(asleep, rising) || !Changed(rising, Frame(action, middle, false, clock)))
                    throw new Exception($"{pet} skips the transition from sleep to {action} at {middle}s");
                if (Changed(Frame(action, peak, true, clock), Frame(action, peak, false, clock)))
                    throw new Exception($"{pet} has not reached its usual {action} pose by {peak}s");
                for (int i = 0; i <= 24; ++i)
                    CheckBounds(action, peak * i / 24, true, (i % 6) + .5);
            }
            Console.WriteLine($"PASS  {pet} poses and wake transitions animate distinctly on a transparent stage");
            return sheet;
        }

        private static void ExportCatPreview(BitmapSource samples)
        {
            // Use the exact same vector artwork and motion curves as the desktop window.
            var labels = new[] { "待机", "单击跳跃", "挥手互动", "空闲睡觉" };
            var background = new SolidColorBrush(Color.FromRgb(29, 35, 62));
            var font = new Typeface("Microsoft YaHei UI");
            BitmapSource Render(double elapsed) => Paint(640, 186, c =>
            {
                c.DrawRectangle(background, null, new Rect(0, 0, 640, 186));
                for (int index = 0; index < 4; ++index)
                {
                    double t = elapsed;
                    if (index == 1) t %= 2;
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
            ExportPreview("PetActions", samples, Render, 7, 220, background.Color, Colors.AliceBlue);
        }

        private static void ExportActionPreview(string name, BitmapSource samples, DrawPet draw)
        {
            var background = new SolidColorBrush(Color.FromRgb(15, 23, 42));
            var edge = new SolidColorBrush(Color.FromRgb(54, 70, 104));
            var border = new Pen(edge, 1);
            var ink = new SolidColorBrush(Color.FromRgb(255, 244, 225));
            var font = new Typeface(new FontFamily("Microsoft YaHei UI"), FontStyles.Normal,
                FontWeights.Bold, FontStretches.Normal);
            var labels = new[] { "待机", "单击跳跃", "挥手互动", "入睡与醒来" }
                .Select(text => new FormattedText(text, CultureInfo.GetCultureInfo("zh-CN"),
                    FlowDirection.LeftToRight, font, 17, ink, 1)).ToArray();
            BitmapSource Render(double elapsed) => Paint(832, 256, c =>
            {
                // Start the loop on the apex, wink and settled sleep for static GIF thumbnails.
                double t = (elapsed + 2.1) % 6;
                c.DrawRectangle(background, null, new Rect(0, 0, 832, 256));
                void Panel(int index, PetAction action, double seconds, bool waking = false)
                {
                    double center = 110 + 204 * index;
                    c.DrawRoundedRectangle(PanelFill, border, new Rect(center - 97.5, 12.5, 195, 231), 16, 16);
                    c.PushTransform(new TranslateTransform(center - 96, 16));
                    c.PushTransform(new ScaleTransform(.75, .75));
                    draw(c, action, seconds, waking, t);
                    c.Pop(); c.Pop();
                    var label = labels[index];
                    c.DrawText(label, new Point(center - label.Width / 2, 220 - label.Height / 2));
                }

                Panel(0, PetAction.Idle, t);
                double jump = (t + .37) % 2;
                if (jump < 1.15) Panel(1, PetAction.Jump, jump);
                else Panel(1, PetAction.Idle, jump - 1.15);
                Panel(2, PetAction.Wave, t % 3);
                if (t < 4.4) Panel(3, PetAction.Sleep, t);
                else Panel(3, PetAction.Idle, t - 4.4, waking: t - 4.4 < 1.35);
            });
            ExportPreview(name, samples, Render, 0, 248, background.Color, PanelFill.Color,
                edge.Color, ink.Color, Color.FromRgb(87, 93, 110), Color.FromRgb(143, 144, 148),
                Color.FromRgb(199, 194, 187));
        }

        private static void ExportPreview(string name, BitmapSource samples, Func<double, BitmapSource> render,
            int stillStep, int artColors, params Color[] extraColors)
        {
            var encoder = new GifBitmapEncoder();
            // Use a shared palette without dithering, so stationary pixels don't shimmer.
            var colors = new BitmapPalette(samples, artColors).Colors.ToList();
            colors.AddRange(extraColors);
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
            for (int step = 0; step < 100; ++step)
            {
                var frame = render(step * .06);
                int width = frame.PixelWidth, height = frame.PixelHeight;
                int[] pixels = new int[width * height];
                frame.CopyPixels(pixels, width * 4, 0);
                var indexed = BitmapSource.Create(width, height, 96, 96, PixelFormats.Indexed8,
                    palette, Array.ConvertAll(pixels, Nearest), width);
                encoder.Frames.Add(BitmapFrame.Create(indexed));
            }
            using var stream = new MemoryStream();
            encoder.Save(stream);
            byte[] bytes = stream.ToArray();
            int header = 13 + ((bytes[10] & 128) != 0 ? 3 * (2 << (bytes[10] & 7)) : 0);
            string path = Path.Combine(Folder, name + ".gif");
            using var output = File.Create(path);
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
            SavePng(name, AnimatedPet.RenderFrame(File.ReadAllBytes(path), stillStep));
        }
    }
}
