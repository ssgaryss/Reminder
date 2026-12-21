using System;
using System.Windows;
using System.Windows.Media;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    // A jointed redraw of the supplied Pet.png. All offsets use the same
    // transparent 256-unit stage as the other built-in pets.
    internal static class PikachuArt
    {
        private const string Ink = "40252A", Black = "2C1F25", Light = "FFF1A1";
        private const string Gold = "FFE980/FFC933", Paw = "FFE36A/FFD246";

        private static void Fill(DrawingContext c, string color, string path, double rim = 0) =>
            c.DrawGeometry(Paint(color), rim > 0 ? Line(Ink, rim) : null, Shape(path));

        private static void Dot(DrawingContext c, string color, double x, double y, double rx, double ry, double rim = 0) =>
            c.DrawEllipse(Paint(color), rim > 0 ? Line(Ink, rim) : null, new Point(x, y), rx, ry);

        internal static void Draw(DrawingContext c, PetAction action, double seconds, bool waking = false,
            double? ambient = null)
        {
            var m = new Motion(action, seconds, waking, ambient ?? seconds);
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 256, 256));
            Dot(c, "421C1425", 120, 234, 77 - 27 * m.Lift + 22 * m.Curl, 9 - 3 * m.Lift);
            Pose(c, 0, -43 * m.Lift);

            Tail(c, m);
            Body(c, m);
            // The front paws tuck beneath the chin when lying down.
            bool stretch = m.Stretch > .24;
            bool lifted = stretch || m.Wave > .27 || m.Lift > .24;
            if (!stretch) Arm(c, -1, m);
            if (!lifted) Arm(c, 1, m);

            double headX = 110 + 4 * m.Look - 7 * m.Wave - 4 * m.Lift - 9 * m.Curl;
            double headY = 120 - 2.6 * m.Breath - 2 * m.Wag + 16 * m.Squat +
                17 * m.Lift + 54 * m.Curl - 7 * m.Stretch;
            double tilt = (2.3 * m.Sway + 3.7 * m.Look) * (1 - m.Lift) -
                9 * m.Wave + 3 * m.Wag - 11 * m.Lift - 8 * m.Curl;
            Pose(c, headX, headY, tilt, 1 + .04 * m.Squat, 1 - .045 * m.Squat - .08 * m.Curl);
            Head(c, m, seconds, tilt);
            c.Pop();
            if (stretch) Arm(c, -1, m);
            if (lifted) Arm(c, 1, m);
            c.Pop();

            Effects(c, m);
        }

        private static void Tail(DrawingContext c, Motion m)
        {
            // The lower joint trails a hop, the broad lightning tip follows the
            // smaller movements of the ears with its own slower rhythm.
            double lag = Math.Sin(Tau * m.Time / 3 - .6);
            double angle = -6 + 5.5 * lag + 3 * m.Wag + 8 * m.Lift - 7 * m.Squat;
            Pose(c, 150 - 5 * m.Curl, 196 + 4 * m.Squat + 10 * m.Curl,
                angle * (1 - m.Curl) + (20 + 2 * lag) * m.Curl, 1 - .22 * m.Curl, 1 - .24 * m.Curl);
            const string tail = "M-5 0L19 -12L6 -26L33 -42L19 -69Q41 -99 70 -125Q83 -111 91 -82L51 -55L60 -34L29 -21L41 -6L1 17Z";
            Fill(c, "FFEE90/FFCB30", tail, 4);
            Fill(c, "AD642F/773A28", "M-3 1L22 -11L10 -25L26 -34L24 -26L34 -28L27 -20L38 -7L0 14Z");
            Fill(c, "ECAA26", "M21 -68L37 -54L81 -83L84 -99L89 -83L49 -56L58 -35L34 -26L49 -39Z");
            Stroke(c, "FFF6BC", 4, "M31 -76Q50 -99 67 -114");
            c.Pop();
        }

        private static void Body(DrawingContext c, Motion m)
        {
            double height = 1 + .023 * m.Breath - .22 * m.Squat - .1 * m.Lift - .42 * m.Curl + .08 * m.Stretch;
            Pose(c, 118 + 15 * m.Curl + 7 * m.Lift, 228, -8 * m.Lift,
                1 + .1 * m.Squat + .36 * m.Curl - .06 * m.Lift, height);
            const string body = "M-41 -87C-43 -62 -62 -46 -56 -22Q-53 0 -32 1Q-10 -5 21 0C48 5 62 -3 58 -30Q55 -58 37 -93Q3 -112 -41 -87Z";
            Fill(c, "FFD847/F5AC2A", body, 4);
            Fill(c, "FFDD50/FFE475", "M-42 -73Q-2 -45 39 -68C45 -46 54 -27 39 -15Q18 -3 -5 -10Q-53 1 -54 -30Q-55 -43 -42 -73Z");
            c.PushClip(Shape(body));
            Fill(c, "915028", "M38 -76Q50 -83 58 -82L64 -66Q50 -67 38 -76Z M42 -55Q56 -63 67 -59L69 -43Q55 -46 42 -55Z");
            c.Pop();
            Stroke(c, "FFEFA0", 3.6, "M-30 -21Q-19 -15 -9 -16");
            c.Pop();

            for (int side = -1; side <= 1; side += 2)
            {
                double tuck = m.Lift * (side == 1 ? .67 : 1);
                Pose(c, 116 + side * (35 - 4 * m.Curl) + 15 * m.Lift + 14 * m.Curl,
                    227 - 3 * m.Curl - 2 * tuck, side * (5 + 48 * tuck), side, 1 - .16 * m.Curl);
                Fill(c, "FFE372/F9B831", "M-13 0C-11 -14 7 -12 21 -1Q27 3 22 6Q23 10 17 10Q16 14 8 12Q-12 10 -13 0Z", 3.8);
                Stroke(c, "9E562C", 1.9, "M11 1L17 9M17 0L22 5");
                c.Pop();
            }
        }

        private static void Arm(DrawingContext c, int side, Motion m)
        {
            double greeting = side == 1 ? m.Wave : 0;
            double reach = Ease(m.Lift * 1.45);
            double angle = 22 + 4 * m.Breath - (side == 1 ? 159 : 115) * reach -
                159 * greeting + 21 * greeting * m.Wag - 147 * m.Stretch - 84 * m.Curl;
            double x = 114 + side * (35 + 4 * reach + 6 * greeting - 17 * m.Curl) -
                11 * m.Curl - 4 * m.Lift;
            double y = 159 + 11 * m.Squat + 28 * m.Lift + 49 * m.Curl - 5 * m.Stretch;
            Pose(c, x, y, angle * side, side, 1 - .17 * m.Squat + .16 * greeting - .21 * m.Curl);
            // Rounded forearm with four tiny points at the fingertips.
            Fill(c, Paw, "M-12 0Q-20 22 -10 39L-11 44L-6 42L-3 47L1 43L6 46L8 41L13 42L12 35Q22 13 12 -2", 3.6);
            Fill(c, "EDAC34", "M10 4Q16 20 9 34L11 39L7 38L5 42L1 40L-3 43L-5 39L-8 40L-9 34Q6 32 10 4Z");
            Stroke(c, "FFF29C", 3.2, "M-9 11Q-11 19 -8 24");
            c.Pop();
        }

        private static void Ear(DrawingContext c, int side, Motion m, double tilt)
        {
            double t = m.Time % 6;
            bool left = side < 0;
            double twitch = Pulse(t, left ? .66 : 3.73, .21) + .5 * Pulse(t, left ? 1 : 4.02, .14);
            double outwards = (left ? 26 : 43) + 4 * m.Sway * side + 12 * twitch * (1 - m.Lift) +
                (left ? 14 : 21) * m.Lift + 10 * m.Squat + 8 * m.Stretch +
                m.Wave * (left ? 2 : 13) + 4 * m.Wag;
            double pitch = outwards * (1 - m.Curl) + (left ? 88 : 105) * m.Curl;
            // As the head rolls, the ear bases follow it but the tips lag behind.
            double length = 1 - (left ? .38 : .12) * m.Curl - .06 * m.Stretch - .13 * m.Lift;
            Pose(c, 37 * side, -34, pitch * side - tilt, side, length);
            const string outline = "M-10 3C-17 -19 -12 -52 1 -76Q4 -80 6 -74C17 -42 16 -20 10 4Z";
            Fill(c, Gold, outline, 3.8);
            Fill(c, "EDAC33", "M8 2Q14 -21 9 -48Q11 -21 -4 1Z");
            Stroke(c, "FFF3AE", 3, "M-8 -20Q-9 -35 -5 -46");
            Fill(c, "241922/3A2931", "M-10 -49Q-5 -68 1 -76Q4 -80 6 -74L13 -44Q1 -52 -10 -49Z");
            Stroke(c, "594046", 2.6, "M-4 -56L1 -67");
            c.Pop();
        }

        internal static void Head(DrawingContext c, Motion m, double seconds, double tilt)
        {
            Ear(c, -1, m, tilt);
            Ear(c, 1, m, tilt);
            const string outline = "M-65 -2C-62 -35 -35 -55 0 -54C40 -54 57 -33 64 -6C68 6 77 19 65 31C43 54 -36 55 -61 34Q-74 23 -65 -2Z";
            Fill(c, "FFE97B/FFCD35", outline, 4);
            Fill(c, "F8B530", "M-64 19Q-46 42 4 39Q58 36 63 5Q74 24 57 34C30 50 -29 51 -58 34Q-66 27 -64 19Z");
            Fill(c, "FFF19E", "M-50 -29C-36 -47 -6 -53 10 -48Q-11 -47 -28 -32Q-45 -23 -50 -29Z");
            Stroke(c, "FFF7BE", 3, "M-43 -31L-36 -36");
            // Move the muzzle further than the cheeks for a slight three-quarter turn.
            double turn = -3 + 6 * m.Look - 9 * m.Lift - 3 * m.Wave;
            for (int side = -1; side <= 1; side += 2)
            {
                double r = 12 + side * -turn * .17;
                Pose(c, side * 51 + turn * .47, 16, side * 12);
                Dot(c, "FF5A38/DA3227", 0, 0, r, 13.4, 2.2);
                Dot(c, "FF9572", -3, -6, r * .42, 2.4);
                c.Pop();

                double wink = side == 1 ? m.Wave * Math.Max(Pulse(seconds, .8, .28), Pulse(seconds, 2.1, .24)) : 0;
                double happy = Math.Max(wink, m.Stretch);
                double close = Math.Max(happy, m.Blink * (1 - m.Lift));
                Pose(c, 30 * side + turn, -5 - 2 * m.Lift, 0, 1 - side * turn * .009);
                Eye(c, close, happy, m.Look);
                c.Pop();
            }

            Pose(c, turn * 1.19, 0);
            Fill(c, Black, "M-3.4 3Q0 1 3.4 3Q0 7 -3.4 3Z");
            double grin = Math.Max(Ease(m.Lift * 1.8), .85 * m.Wave);
            double smile = .42 * Pulse(m.Time % 6, 2.27, .85) * (1 - m.Curl);
            double open = Math.Max(Math.Max(grin, smile), m.Yawn);
            if (open > .025)
            {
                Pose(c, 0, 13, 0, 1 - .44 * m.Yawn, open);
                Fill(c, "742F40/9F4050", "M-12 0L0 -3L12 0C10 29 -9 30 -12 0Z", 2.8);
                Fill(c, "FF8991/FFB4AC", "M-8 13Q-1 7 8 10C6 22 -4 25 -8 13Z");
                c.Pop();
            }
            Stroke(c, Ink, 3, "M-16 10Q-10 17 0 10Q10 17 16 10");
            c.Pop();
        }

        private static void Eye(DrawingContext c, double close, double smile, double look)
        {
            if (close > .61)
            {
                Stroke(c, Black, 4.7, smile > .61 ? "M-10 1Q0 -12 10 1" : "M-10 0Q0 9 10 0");
                return;
            }
            if (close > 0) c.PushClip(new EllipseGeometry(new Point(0, close), 14, 14 - 16 * close));
            Dot(c, "251824/773B20", 0, 0, 10.7, 12, 2.1);
            Dot(c, "B76630", .6, 6, 6.3, 4);
            Dot(c, "231921", look, -1.6, 8.9, 9.2);
            Dot(c, "FFFFFF", -3 + look, -5, 4.5, 4.5);
            Dot(c, "FFF1C4", 4 + look, 2, 1.9, 1.9);
            if (close > 0) c.Pop();
        }

        private static void Effects(DrawingContext c, Motion m)
        {
            double flash = Ease(m.Lift * 1.4);
            // Skip subpixel particles at takeoff and landing. An almost zero
            // scale can be treated as a singular transform by the WPF renderer.
            if (flash > .05)
            {
                Pose(c, 25, 123 - 40 * flash, -13, flash, flash);
                Fill(c, "FFFCD6/FFCF2A", "M0 -16Q3 -3 12 0Q3 3 0 16Q-3 3 -12 0Q-3 -3 0 -16Z", 2);
                c.Pop();
                Pose(c, 222, 87 - 56 * flash, 10, flash, flash);
                Fill(c, "FFF99A/FFB72B", "M-3 -17L-13 3L-3 2L-7 17L12 -5L3 -4L10 -17Z", 2.7);
                c.Pop();
                Pose(c, 240, 98 - 53 * flash, 17, .53 * flash, .53 * flash);
                Fill(c, "FFFAAA", "M0 -15Q2 -3 12 0Q2 3 0 15Q-2 3 -12 0Q-2 -3 0 -15Z", 2.7);
                c.Pop();
            }
            if (m.Wave > .05)
            {
                Pose(c, 222 + 4 * m.Wag, 40 - 6 * m.Wag, 11 + 6 * m.Wag, m.Wave, m.Wave);
                Fill(c, "FF9C89/F94757", "M0 -7C-10 -22 -31 -5 0 16C31 -5 10 -22 0 -7Z", 3);
                Dot(c, "FFF5DE", -8, -5, 3, 2.3);
                c.Pop();
            }
            if (m.Curl < .6) return;
            for (int i = 0; i < 3; i++)
            {
                double phase = (m.Time / 3.6 + i / 3.0) % 1;
                double size = .64 + phase * .61;
                c.PushOpacity(Ease((m.Curl - .6) / .4) * Math.Min(1, 2 * Math.Sin(Math.PI * phase)));
                Pose(c, 122 + 46 * phase + 6 * Math.Sin(Tau * phase), 111 - phase * 84,
                    13 * Math.Sin(Tau * phase), size, size);
                Stroke(c, Ink, 8.8, "M-7 -7H7L-7 7H7");
                Stroke(c, "FFF8C5", 5, "M-7 -7H7L-7 7H7");
                c.Pop();
                c.Pop();
            }
        }
    }
}
