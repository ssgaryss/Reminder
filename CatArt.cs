using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace RestReminder
{
    // A 256-unit stage. The feet stay on the same ground line in every pose.
    internal static class CatArt
    {
        private const double Tau = Math.PI * 2;
        private static readonly Dictionary<string, Geometry> Paths = new Dictionary<string, Geometry>();
        private static readonly Dictionary<string, Brush> Paints = new Dictionary<string, Brush>();
        private static readonly Dictionary<(string, double), Pen> Lines = new Dictionary<(string, double), Pen>();
        private const string Ink = "693722", Cream = "FFF3D9", Stripe = "CD581E";

        private static Brush Paint(string swatch)
        {
            if (Paints.TryGetValue(swatch, out var value)) return value;
            Color ColorOf(string code) => (Color)ColorConverter.ConvertFromString("#" + code);
            string[] colors = swatch.Split('/');
            value = colors.Length == 1 ? new SolidColorBrush(ColorOf(colors[0])) :
                new LinearGradientBrush(ColorOf(colors[0]), ColorOf(colors[1]), 90);
            value.Freeze();
            Paints.Add(swatch, value);
            return value;
        }

        private static Pen Line(string color, double thickness)
        {
            if (Lines.TryGetValue((color, thickness), out var pen)) return pen;
            pen = new Pen(Paint(color), thickness)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            Lines.Add((color, thickness), pen);
            return pen;
        }

        private static Geometry Shape(string path)
        {
            if (Paths.TryGetValue(path, out var cached)) return cached;
            var result = Geometry.Parse(path);
            result.Freeze();
            Paths.Add(path, result);
            return result;
        }

        private static void Fill(DrawingContext c, string fill, string path, double outline = 0) =>
            c.DrawGeometry(Paint(fill), outline > 0 ? Line(Ink, outline) : null, Shape(path));

        private static void Stroke(DrawingContext c, string color, double thickness, string path) =>
            c.DrawGeometry(null, Line(color, thickness), Shape(path));

        private static void Dot(DrawingContext c, string color, double x, double y, double w, double h, double rim = 0) =>
            c.DrawEllipse(Paint(color), rim > 0 ? Line(Ink, rim) : null, new Point(x, y), w, h);

        private static double Clamp(double x) => Math.Min(1, Math.Max(0, x));
        private static double Ease(double x) => Clamp(x) * Clamp(x) * (3 - 2 * Clamp(x));
        private static double Pulse(double x, double center, double radius) => Ease(1 - Math.Abs(x - center) / radius);
        private static double Arc(double phase) => 4 * Clamp(phase) * (1 - Clamp(phase));

        internal static void Draw(DrawingContext c, PetAction action, double seconds)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 256, 256));
            if (action == PetAction.Sleep)
            {
                Sleeping(c, seconds);
                return;
            }
            bool jumping = action == PetAction.Jump;
            double t = jumping ? seconds % 1.15 : seconds;
            double lift = jumping ? Arc((t - .145) / .58) + .22 * Arc((t - .82) / .235) : 0;
            double crouch = jumping ? Pulse(t, .117, .105) + .85 * Pulse(t, .765, .086) +
                .22 * Pulse(t, 1.06, .075) : 0;
            double wave = action == PetAction.Wave ? Ease(t / .26) * Ease((3 - t) / .33) : 0;
            double breath = Math.Sin(seconds * Tau / 3.4);
            double swish = Math.Sin(seconds * Tau / 2.75);
            double wag = wave * Math.Sin(t * Tau * 2.25);
            double blink = Math.Max(Pulse(seconds % 5.65, 1.68, .135), Pulse(seconds % 5.65, 4.91, .13));

            Dot(c, "31522220", 127, 234, 88 - 27 * lift, 11 - 3 * lift);
            c.PushTransform(new TranslateTransform(-1.5 * wave, -45 * lift));
            c.PushTransform(new ScaleTransform(1 - .045 * lift, 1 - .073 * lift, 130, 230));
            Tail(c, swish, lift, crouch);
            // The haunches tuck in during flight, while the front paws reach up independently.
            c.PushTransform(new ScaleTransform(1 + crouch * .08, 1 + breath * .025 - crouch * .19, 130, 232));
            Fill(c, "FFAF48/F47A2B", "M77 197C74 167 89 126 129 125C176 123 186 171 187 195C204 201 203 225 187 230Q130 244 72 229C54 221 58 199 77 197Z", 5);
            Fill(c, "FFE6B1/FFF7DF", "M91 219Q89 166 131 155Q176 172 167 223Q135 241 91 219Z");
            for (int i = -1; i <= 1; i += 2)
            {
                c.PushTransform(new TranslateTransform(130 + i * (49 - lift * 11), 224 + lift * 7));
                c.PushTransform(new RotateTransform(i * (12 + lift * 23)));
                Dot(c, Cream, 0, 0, 21, 14, 4);
                Stroke(c, "DD9758", 2.3, "M-6 10Q-7 5 -5 4 M4 11L5 5");
                c.Pop(); c.Pop();
            }
            c.Pop();

            c.PushTransform(new TranslateTransform(130 + swish * 1.5 - wave * 7, 107 - breath * 2.6 + crouch * 17 + lift * 13));
            c.PushTransform(new RotateTransform(1.8 * swish - 8 * wave + 3 * wag + lift * 3));
            Face(c, seconds, blink, lift, wave, false);
            c.Pop(); c.Pop();
            Forepaw(c, -1, Ease(lift * 1.8), -lift * 16, crouch);
            Forepaw(c, 1, Math.Max(wave, Ease(lift * 1.8)), wag * 18 - lift * 16, crouch);
            c.Pop(); c.Pop();

            if (lift > .1)
            {
                Sparkle(c, 32, 109 - lift * 35, 12 * lift);
                Sparkle(c, 209, 71 - lift * 33, 14 * lift);
                Sparkle(c, 231, 91 - lift * 34, 7 * lift);
            }
            if (wave > 0)
            {
                Sparkle(c, 222, 76 + wag * 3, wave * (11 + 3 * wag));
                Sparkle(c, 238, 98, wave * (6 - 2 * wag));
            }
        }

        private static void Tail(DrawingContext c, double sway, double lift, double crouch)
        {
            // A curved, striped tail with a moving tip and a fixed attachment at the hip.
            var root = new Point(96, 210);
            var p1 = new Point(16, 234);
            var p2 = new Point(22 + sway * 7, 186 + lift * 28);
            var end = new Point(37 + sway * 9, 160 + 11 * sway + 31 * lift + 7 * crouch);
            var path = new StreamGeometry();
            using (var context = path.Open())
            {
                context.BeginFigure(root, false, false);
                context.BezierTo(p1, p2, end, true, true);
            }
            c.DrawGeometry(null, Line(Ink, 39), path);
            c.DrawGeometry(null, Line("FF9C35", 30), path);
            for (int i = 0; i < 3; i++)
            {
                double u = .33 + i * .225, v = 1 - u;
                Point q = new Point(
                    v * v * v * root.X + 3 * v * v * u * p1.X + 3 * v * u * u * p2.X + u * u * u * end.X,
                    v * v * v * root.Y + 3 * v * v * u * p1.Y + 3 * v * u * u * p2.Y + u * u * u * end.Y);
                Vector d = (p1 - root) * (v * v) + (p2 - p1) * (2 * u * v) + (end - p2) * (u * u);
                c.PushTransform(new TranslateTransform(q.X, q.Y));
                c.PushTransform(new RotateTransform(Math.Atan2(d.Y, d.X) * 360 / Tau));
                Fill(c, Stripe, "M-7 -15Q1 -3 -7 15L5 15Q12 0 5 -15Z");
                c.Pop(); c.Pop();
            }
            Dot(c, "FFEDC3", end.X, end.Y, 14.5, 14.5);
        }

        private static void Face(DrawingContext c, double time, double blink, double lift, double wave, bool sleep)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                c.PushTransform(new ScaleTransform(i, 1));
                double twitch = Pulse(time % 5, i == 1 ? 2.9 : .9, .2);
                c.PushTransform(new RotateTransform(twitch * 11 + lift * 17 + (sleep ? 13 : 0), 52, -33));
                Fill(c, "FFB454/FF8E2E", "M22 -49Q47 -75 63 -77Q77 -82 75 -19L59 -3Z", 5);
                Fill(c, "ED8065/FFAF93", "M38 -44Q49 -62 63 -65Q69 -57 66 -30Z");
                Stroke(c, "FFE7B4", 3.5, "M45 -62Q56 -71 62 -71");
                c.Pop(); c.Pop();
            }
            const string outline = "M-77 -7C-73 -44 -42 -60 0 -59C46 -60 72 -39 77 -7Q86 0 81 7L77 13Q88 14 75 25C53 59 -51 59 -75 25Q-88 14 -77 13L-81 7Q-86 0 -77 -7Z";
            Fill(c, "FFBE55/FF8B2C", outline, 5);
            c.PushClip(Shape(outline));
            Fill(c, "D96325", "M-8 -61 Q-8 -38 0 -33 Q8 -38 8 -61Z M-32 -57Q-25 -36 -17 -35Q-14 -47 -18 -61Z M32 -57Q25 -36 17 -35 Q14 -47 18 -61Z");
            for (int i = -1; i <= 1; i += 2)
            {
                c.PushTransform(new ScaleTransform(i, 1));
                Fill(c, "DF6522", "M82 -19Q67 -19 58 -9Q67 -5 82 -8Z M84 -1Q69 -1 61 6Q73 10 84 9Z");
                c.Pop();
            }
            Fill(c, "FFF6DC/FFE7B5", "M-81 29Q-72 12 -44 17Q-29 22 -17 12C-7 4 7 4 17 12Q29 22 44 17Q72 12 81 29L60 60H-60Z");
            c.Pop();
            c.DrawGeometry(null, Line(Ink, 4.5), Shape(outline));
            bool happy = lift > .23;
            for (int i = -1; i <= 1; i += 2)
            {
                c.PushTransform(new ScaleTransform(i, 1));
                Dot(c, "F78A72", 49, 17, 11, 5.8);
                Stroke(c, "FFC4A3", 2.1, "M44 18L46 15 M50 18L52 15");
                Stroke(c, Ink, 2.6, "M65 15L88 12 M63 23L84 28");
                if (!sleep) Stroke(c, "A84E20", 3.5, "M27 -24Q33 -28 39 -25");
                c.Pop();
                c.PushTransform(new TranslateTransform(i * 34, -2));
                if (sleep || blink > .88) Stroke(c, "512C25", 5, "M-12 0Q0 10 12 0");
                else if (happy || (i > 0 && wave > .7 && time > .5 && time < .95))
                    Stroke(c, "512C25", 5, "M-12 2Q0 -14 12 2");
                else
                {
                    c.PushTransform(new ScaleTransform(1, 1 - blink));
                    Dot(c, "38242B/85452C", 0, 0, 13.1, 15.4);
                    Dot(c, "FFBC5C", 1, 9, 7.4, 3.9);
                    Dot(c, "37212A", .3, -2.4, 10.5, 11.5);
                    Dot(c, "FFFFFF", -4.4, -6.7, 4.6, 4.6);
                    Dot(c, "FFFFFF", 5, .5, 2.1, 2.1);
                    c.Pop();
                }
                c.Pop();
            }
            if (happy || wave > .35)
            {
                Fill(c, "992F38", "M-11 24L0 20L11 24Q10 39 0 39Q-9 39 -11 24Z", 3);
                Fill(c, "FF8C8B", "M-7 32Q1 28 7 32Q1 43 -7 32Z");
            }
            Stroke(c, "5D2E21", 3.6, "M-14 21Q-8 28 0 20Q8 28 14 21 M0 19V15");
            Fill(c, "77392B", "M-6 12C-8 8 8 8 6 12Q0 21 -6 12Z");
        }

        private static void Forepaw(DrawingContext c, int side, double raised, double wag, double crouch)
        {
            c.PushTransform(new TranslateTransform(130 + side * 37, 175 + 8 * crouch));
            c.PushTransform(new ScaleTransform(side, 1));
            c.PushTransform(new RotateTransform(10 - 141 * raised + wag));
            Fill(c, "FF932D/FFBB57", "M-16 2Q-15 34 -17 42Q1 62 17 42L16 2", 4);
            Dot(c, "FFFAE1/FFE2A6", 0, 44, 18.5, 16.5, 4);
            if (raised > .45)
            {
                Dot(c, "EF8873", 0, 40, 7, 5);
                for (int i = -1; i <= 1; i++) Dot(c, "F09A86", i * 8, 52 - Math.Abs(i) * 2, 3, 3.4);
            }
            else Stroke(c, "CF873D", 2, "M-6 58V53 M5 58V53");
            c.Pop(); c.Pop(); c.Pop();
        }

        private static void Sparkle(DrawingContext c, double x, double y, double radius)
        {
            c.PushTransform(new TranslateTransform(x, y));
            c.PushTransform(new ScaleTransform(radius / 10, radius / 10));
            Fill(c, "FFE475", "M0 -12Q2 -2 10 0Q2 2 0 12Q-2 2 -10 0Q-2 -2 0 -12Z", 1.7);
            c.Pop(); c.Pop();
        }

        private static void Sleeping(DrawingContext c, double t)
        {
            double breath = Math.Sin(t * Tau / 4.1);
            Dot(c, "31522220", 128, 233, 105, 10);
            c.PushTransform(new ScaleTransform(1, 1 + .047 * breath, 86, 231));
            Fill(c, "FFB947/EB792A", "M24 208C9 150 51 113 96 119C138 120 202 167 209 208Q213 242 80 233Q25 235 24 208Z", 5);
            Fill(c, Stripe, "M46 132Q57 137 55 160Q62 157 67 123Z M74 121Q86 140 80 152Q95 146 93 120Z");
            c.Pop();
            Dot(c, Cream, 135, 221, 26, 14, 4);
            Dot(c, Cream, 197, 222, 25, 13, 4);
            c.PushTransform(new TranslateTransform(159, 176 - breath * 1.6));
            c.PushTransform(new RotateTransform(7 + breath));
            c.PushTransform(new ScaleTransform(.95, .92));
            Face(c, t, 1, 0, 0, true);
            c.Pop(); c.Pop(); c.Pop();
            // The curled tail rests on the near side, tucked beneath the chin.
            Stroke(c, Ink, 40, "M34 192Q21 237 121 215");
            Stroke(c, "FF9B32", 31, "M34 192Q21 237 121 215");
            Stroke(c, Stripe, 9, "M42 219L57 202M71 229L75 205");
            Stroke(c, Cream, 30, "M102 219L121 215");
            for (int i = 0; i < 3; ++i)
            {
                double phase = (t / 3.75 + i / 3.0) % 1;
                double size = .67 + .55 * phase;
                c.PushOpacity(Math.Min(1, Math.Sin(Math.PI * phase) * 2));
                c.PushTransform(new TranslateTransform(94 - phase * 48 + 6 * Math.Sin(Tau * phase), 107 - phase * 81));
                c.PushTransform(new ScaleTransform(size, size));
                Stroke(c, "6D4936", 8.5, "M-7 -8H7L-7 8H7");
                Stroke(c, "FFF4CB", 4.8, "M-7 -8H7L-7 8H7");
                c.Pop(); c.Pop(); c.Pop();
            }
        }
    }
}
