using System;
using System.Windows;
using System.Windows.Media;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    // Local coordinates are in a 256 x 256 stage. Head, wrists, ears, scarf and
    // tail have separate pivots so the same cub can settle into every pose.
    internal static class PandaArt
    {
        private const string Ink = "432431", Cream = "FFF6DF", Fur = "FF9041/DF4726";
        private const string Cocoa = "70403D/412532";

        private static void Fill(DrawingContext c, string color, string path, double rim = 0) =>
            c.DrawGeometry(Paint(color), rim > 0 ? Line(Ink, rim) : null, Shape(path));

        private static void Dot(DrawingContext c, string color, double x, double y, double rx, double ry, double rim = 0) =>
            c.DrawEllipse(Paint(color), rim > 0 ? Line(Ink, rim) : null, new Point(x, y), rx, ry);

        internal static void Draw(DrawingContext c, PetAction action, double seconds, bool waking = false,
            double? ambient = null)
        {
            var m = new Motion(action, seconds, waking, ambient ?? seconds);
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 256, 256));
            Dot(c, "401E1428", 128, 234, 89 + 17 * m.Curl - 30 * m.Lift, 10 - 4 * m.Lift);
            Pose(c, -4 * m.Wave, -42 * m.Lift);

            Tail(c, m);
            Body(c, m);
            bool reaching = m.Lift > .01 || m.Stretch > .06;
            if (!reaching) Arm(c, -1, m);
            if (!reaching && m.Wave == 0) Arm(c, 1, m);

            // The chin comes to rest just above the front paws.
            double x = 134 + 3 * m.Look - 7 * m.Wave + 17 * m.Curl;
            double y = 106 + 23 * m.Lift + 18 * m.Squat - 7 * m.Stretch +
                56 * m.Curl - 2.3 * m.Breath - 2 * m.Wag;
            double tilt = 2 * m.Sway + 4 * m.Look - 9 * m.Wave + 2.7 * m.Wag + 6 * m.Curl;
            Pose(c, x, y, tilt, 1 + .035 * m.Squat, 1 - .05 * m.Squat - .07 * m.Curl);
            Head(c, m, seconds);
            c.Pop();
            if (reaching) Arm(c, -1, m);
            if (reaching || m.Wave > 0) Arm(c, 1, m);
            c.Pop();
            Effects(c, m);
        }

        private static void Body(DrawingContext c, Motion m)
        {
            double h = 1 - .53 * m.Curl - .2 * m.Squat + .1 * m.Stretch + .025 * m.Breath;
            Pose(c, 132, 232, 0, 1 + .24 * m.Curl + .08 * m.Squat, h);
            Fill(c, Fur, "M-58 -45C-53 -96 -28 -111 2 -110C45 -107 54 -77 59 -41Q71 -32 63 -12Q51 9 -15 3C-59 2 -73 -13 -58 -45Z", 5);
            Fill(c, Cocoa, "M-47 -18Q-39 -81 1 -79Q38 -78 47 -17Q39 2 3 1Q-33 2 -47 -18Z");
            // Broad neckerchief, knot and loose ends.
            Pose(c, -41, -63, 12 * m.Sway - 28 * m.Lift + 15 * m.Wag);
            Fill(c, "13B7AA/087781", "M0 -6Q-24 -21 -45 -5Q-37 12 -4 6Q-26 10 -28 34Q0 29 5 7Z", 4);
            Stroke(c, "66E2C5", 3, "M-34 -5L-25 -6 M-21 25L-14 16");
            c.Pop();
            Fill(c, "50EBC8/099698", "M-47 -84Q-3 -70 46 -83L43 -63Q24 -47 6 -38Q-11 -41 -46 -63Z", 4);
            Stroke(c, "8CF7D9", 3.5, "M-31 -61Q-14 -51 2 -47");
            Pose(c, 6, -49, 14 * m.Sway + 22 * m.Wag);
            Dot(c, "FFF494/FF9C2B", 0, 4, 10.5, 10.5, 3);
            Dot(c, "FFFBDD", -3, 0, 3.6, 2.4);
            Stroke(c, "A04D27", 3, "M0 8V13");
            c.Pop();
            c.Pop();

            for (int i = -1; i <= 1; i += 2)
            {
                Pose(c, 132 + i * (47 - 10 * m.Lift + 9 * m.Curl),
                    222 - 9 * m.Lift, i * (11 + 29 * m.Lift), i);
                Dot(c, Cocoa, 0, 0, 23, 15, 4.5);
                Stroke(c, "AF6D53", 2.7, "M6 8L6 4M13 6L12 3");
                c.Pop();
            }
        }

        private static void Tail(DrawingContext c, Motion m)
        {
            // Paint bands perpendicular to the tangent of the moving tail.
            var root = new Point(104 - 8 * m.Curl, 194);
            var a = new Point(35, 240 - 11 * m.Lift);
            var b = new Point(25 - 4 * m.Sway, 181 + 28 * m.Lift - 43 * m.Curl);
            var tip = new Point(50 + 11 * m.Sway + 22 * m.Curl,
                133 + 13 * m.Sway + 14 * m.Squat + 41 * m.Lift - 4 * m.Curl + 3 * m.Breath);
            var curve = new StreamGeometry();
            using (var g = curve.Open())
            {
                g.BeginFigure(root, false, false);
                g.BezierTo(a, b, tip, true, true);
            }
            c.DrawGeometry(null, Line(Ink, 56), curve);
            c.DrawGeometry(null, Line("FF8838/DC4825", 47), curve);
            for (int i = 0; i < 3; ++i)
            {
                double u = .2 + .29 * i, v = 1 - u;
                double X(double p, double q, double r, double s) =>
                    v * v * v * p + 3 * v * v * u * q + 3 * v * u * u * r + u * u * u * s;
                Vector d = (a - root) * (v * v) + (b - a) * (2 * u * v) + (tip - b) * (u * u);
                Pose(c, X(root.X, a.X, b.X, tip.X), X(root.Y, a.Y, b.Y, tip.Y),
                    Math.Atan2(d.Y, d.X) * 360 / Tau);
                Fill(c, "FFCD77/FF983A", "M-9 -23Q-1 0 -9 23L9 23Q18 0 9 -23Z");
                c.Pop();
            }
            Pose(c, tip.X, tip.Y, 90 + Math.Atan2(tip.Y - b.Y, tip.X - b.X) * 360 / Tau);
            Fill(c, "FFF4CB/FFDB8A", "M-23 0C-23 -30 23 -30 23 0Q18 6 11 4L8 9L2 5Q-3 10 -14 5Z");
            c.Pop();
        }

        private static void Arm(DrawingContext c, int side, Motion m)
        {
            double hello = side == 1 ? m.Wave : 0;
            double airborne = Ease(m.Lift * 1.7);
            double raise = airborne + hello + .74 * m.Stretch;
            double shoulder = 164 + 17 * m.Squat + 9 * m.Lift - 6 * m.Stretch + 47 * m.Curl;
            double angle = 13 - 144 * hello + 15 * m.Wag * hello - 139 * airborne -
                110 * m.Stretch - 86 * m.Curl;
            Pose(c, 133 + side * (35 - 20 * m.Curl + 7 * raise) + 14 * m.Curl, shoulder,
                angle * side, side, 1 - .26 * m.Squat - .23 * m.Curl);
            Fill(c, Cocoa, "M-15 0Q-21 18 -14 46Q-1 61 15 47Q21 16 14 0Q1 -10 -15 0Z", 4);
            Pose(c, 0, 44 + 6 * raise, 19 * m.Wag * hello, 1 + .17 * raise, 1 + .28 * raise);
            Fill(c, "633739/492936", "M-14 -10C-23 1 -16 17 0 17C16 17 23 1 14 -10", 4);
            if (raise > .35)
            {
                c.PushOpacity(Ease((raise - .35) / .34));
                Fill(c, "FFAD99/F47B78", "M-8 -4C-8 -11 8 -11 8 -4C9 1 4 0 0 3Q-10 1 -8 -4Z");
                for (int k = -1; k <= 1; k++)
                    Dot(c, "FFB098", k * 8, 9 - Math.Abs(k) * 2, 3, 3);
                c.Pop();
            }
            else Stroke(c, "B9715B", 2.3, "M-5 12L-4 8M4 12L5 8");
            c.Pop();
            c.Pop();
        }

        internal static void Head(DrawingContext c, Motion m, double seconds)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                double flick = Pulse(m.Time % 6, side == 1 ? 2.74 : .68, .18);
                Pose(c, side * 51, -36, (10 * flick + 16 * m.Curl + 20 * m.Lift + 13 * m.Squat) * side, side);
                Fill(c, "FFFCED/FFD19D", "M-26 -9C-24 -28 0 -50 20 -47C37 -43 43 -7 26 16Q-8 22 -26 -9Z", 5);
                Fill(c, "4B2832/A84732", "M-14 -7Q-2 -33 16 -34Q29 -31 23 2Z");
                Fill(c, "FFAE8C", "M-1 -8Q8 -23 16 -22Q21 -17 19 -5Z");
                Fill(c, Cream, "M23 -10L30 -19L29 -7L36 -13L29 5L16 2Z");
                c.Pop();
            }
            const string skull = "M-79 -9C-71 -46 -41 -61 -10 -60Q-7 -62 -13 -68Q2 -67 7 -61Q16 -64 19 -60C51 -55 73 -40 79 -9L88 -1L84 5L92 15L82 17L85 25C56 69 -57 69 -85 25L-82 17L-92 15L-84 5L-88 -1Z";
            Fill(c, "FFA04B/E74723", skull);
            c.PushClip(Shape(skull));
            Fill(c, "CA4024", "M-87 -12C-62 -17 -63 -31 -29 -38Q0 -43 29 -38C59 -34 68 -18 87 -12L90 44H-90Z");
            Fill(c, "F87430/DB4322", "M-31 -45Q0 -52 31 -45Q9 -25 16 25L-16 25Q-10 -25 -31 -45Z");
            for (int side = -1; side <= 1; side += 2)
            {
                Pose(c, 0, 0, 0, side);
                Fill(c, "FFFBE6/FFDBAA", "M100 -16Q66 -21 53 2Q49 18 21 24L2 58H95Z");
                Fill(c, "AB3825", "M20 11Q30 24 29 40Q45 31 46 10Z");
                Fill(c, "FFF6DD", "M62 -34Q82 -28 81 -7Q70 -21 56 -23Z");
                c.Pop();
            }
            Fill(c, "FFFBEB/FFE9BF", "M-49 51C-21 43 -29 9 0 8C27 9 23 43 49 51Q12 66 -49 51Z");
            c.Pop();
            c.DrawGeometry(null, Line(Ink, 5), Shape(skull));
            Stroke(c, "FFBF71", 3.6, "M-46 -42Q-31 -52 -17 -52M-6 -52L-3 -52");
            Pose(c, 4.6 * m.Look, 2 * m.Curl - 1.7 * m.Lift);
            Eyes(c, m, seconds);
            Muzzle(c, m);
            c.Pop();
        }

        private static void Eyes(DrawingContext c, Motion m, double seconds)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                double wink = side == 1 ? m.Wave * Math.Max(Pulse(seconds, .8, .28), Pulse(seconds, 2.1, .23)) : 0;
                double smile = Math.Max(wink, Ease(m.Lift * 3.3));
                double close = Math.Max(m.Blink, smile);
                Pose(c, side * 36, -1);
                Pose(c, 0, 4 * close - 2 * m.Wave, 0, side);
                Fill(c, "FFFDED/FFE1AD", "M-16 -24C-17 -36 10 -39 18 -24Q22 -16 12 -17C2 -16 -15 -12 -16 -24Z");
                c.Pop();
                Pose(c, 0, 0, 0, side);
                Dot(c, "FF9980", 19, 19, 12, 6);
                Stroke(c, "FFD9AC", 2.3, "M14 20L16 17M21 20L23 17");
                c.Pop();
                if (close > .58)
                    Stroke(c, Ink, 5.6, smile > .58 || m.Stretch > .58 ?
                        "M-12 4Q0 -11 12 4" : "M-12 1Q0 11 12 1");
                else
                {
                    Pose(c, 0, 2);
                    // The lids meet in front of the iris, preserving round highlights.
                    if (close > 0)
                        c.PushClip(new EllipseGeometry(new Point(0, 2 * close), 18, 19 - close * 21));
                    Dot(c, "401F27/833921", 0, 0, 14.8, 16.4);
                    Dot(c, "FFBC54", 0, 8, 9.3, 6.3);
                    Dot(c, "2F1929", 2 * m.Look, -1.6, 12, 13.1);
                    Dot(c, "FFFFFF", -4.4 + m.Look, -7, 5.3, 5.3);
                    Dot(c, "FFF6DF", 5 + m.Look, 2, 2.5, 2.5);
                    if (close > 0) c.Pop();
                    c.Pop();
                }
                c.Pop();
            }
        }

        private static void Muzzle(DrawingContext c, Motion m)
        {
            double open = Math.Max(Math.Max(Ease(m.Lift * 1.7), m.Wave), m.Yawn);
            if (open > .01)
            {
                Pose(c, 0, 26, 0, 1 - .35 * m.Yawn, open);
                Fill(c, "782433", "M-10 0L0 -3L10 0C10 21 -10 21 -10 0Z", 3.5);
                Fill(c, "FF9288", "M-7 9Q0 4 7 9Q1 19 -7 9Z");
                c.Pop();
            }
            Stroke(c, Ink, 3.5, "M-14 24Q-9 31 0 23Q9 31 14 24M0 23V16");
            Fill(c, "502736/2C1C2B", "M-9 14C-10 7 10 7 9 14Q7 20 0 20Q-7 20 -9 14Z");
            Dot(c, "BD7964", -2.6, 12, 3.5, 1.6);
        }

        private static void Effects(DrawingContext c, Motion m)
        {
            if (m.Lift > .01)
            {
                for (int i = -1; i <= 1; i++)
                {
                    double size = m.Lift * (i == 0 ? .63 : 1);
                    Pose(c, i == -1 ? 26 : 227 + 13 * i, (i == 0 ? 75 : 103) - 29 * m.Lift,
                        -13 * i, size, size);
                    Fill(c, "FFFAC2/FFBD35", "M0 -15Q3 -3 12 0Q3 2 0 15Q-3 2 -12 0Q-3 -3 0 -15Z", 2.5);
                    c.Pop();
                }
            }
            if (m.Wave > 0)
            {
                Pose(c, 222 + 4 * m.Wag, 72 - 12 * m.Wag, 14, m.Wave, m.Wave);
                Fill(c, "FF9FA2/FF5078", "M0 -7C-10 -21 -27 -4 0 15C27 -4 10 -21 0 -7Z", 3);
                Dot(c, "FFF6DF", -7, -5, 2.7, 2.2);
                c.Pop();
            }
            if (m.Curl < .6) return;
            for (int i = 0; i < 3; i++)
            {
                double phase = (m.Time / 3.6 + i / 3.0) % 1;
                double size = .65 + phase * .62;
                c.PushOpacity(Ease((m.Curl - .6) / .4) * Math.Min(1, 2.2 * Math.Sin(Math.PI * phase)));
                Pose(c, 91 - 52 * phase + 8 * Math.Sin(Tau * phase), 85 - phase * 67,
                    -13 + 14 * Math.Sin(Tau * phase), size, size);
                Stroke(c, Ink, 8.5, "M-7 -7H7L-7 7H7");
                Stroke(c, "BFFBE8", 4.7, "M-7 -7H7L-7 7H7");
                c.Pop();
                c.Pop();
            }
        }
    }
}
