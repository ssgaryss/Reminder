using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace RestReminder
{
    // Used on the UI thread. Cache only constant paths, swatches and pen widths.
    internal static class PetDrawing
    {
        internal const double Tau = Math.PI * 2;
        private static readonly Dictionary<string, Geometry> Paths = new Dictionary<string, Geometry>();
        private static readonly Dictionary<string, Brush> Paints = new Dictionary<string, Brush>();
        private static readonly Dictionary<(string, double), Pen> Lines = new Dictionary<(string, double), Pen>();

        internal static Brush Paint(string swatch)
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

        internal static Pen Line(string color, double thickness)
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

        internal static Geometry Shape(string path)
        {
            if (Paths.TryGetValue(path, out var cached)) return cached;
            var result = Geometry.Parse(path);
            result.Freeze();
            Paths.Add(path, result);
            return result;
        }

        internal static void Stroke(DrawingContext c, string color, double thickness, string path) =>
            c.DrawGeometry(null, Line(color, thickness), Shape(path));

        internal static void Pose(DrawingContext c, double x, double y, double angle = 0, double sx = 1, double sy = 1)
        {
            var m = Matrix.Identity;
            m.Scale(sx, sy);
            m.Rotate(angle);
            m.Translate(x, y);
            c.PushTransform(new MatrixTransform(m));
        }

        internal readonly struct Motion
        {
            internal readonly double Time, Breath, Look, Sway, Blink, Lift, Squat, Wave, Wag, Curl, Stretch, Yawn;

            internal Motion(PetAction action, double seconds, bool waking, double ambient)
            {
                Time = ambient;
                bool stretch = waking && action == PetAction.Idle;
                double rise = stretch ? .58 : action == PetAction.Wave ? .36 : .16;
                Curl = action == PetAction.Sleep ? Ease(seconds / .85) :
                    waking ? 1 - Ease((seconds - (stretch ? .08 : 0)) / rise) : 0;
                Stretch = stretch ? Pulse(seconds, .76, .56) : 0;
                Yawn = stretch ? Pulse(seconds, .59, .43) :
                    action == PetAction.Sleep ? Pulse(seconds, .33, .33) : 0;
                Wave = action == PetAction.Wave ? Ease((seconds - (waking ? .18 : 0)) / .32) *
                    Ease((3 - seconds) / .38) : 0;
                Wag = Wave * Math.Sin((seconds - .325) * Tau * 2);
                // Keep the breathing cycle and tail moving across action changes.
                double t = ambient % 6;
                double quiet = (1 - Curl) * (1 - Stretch);
                Look = quiet * (1 - Wave) * (Pulse(t, 2.16, .92) - Pulse(t, 4.25, .87));
                Breath = Math.Sin(t * Tau / 3);
                Sway = Math.Sin(t * Tau / 2) * quiet;
                Blink = Math.Max(Math.Max(Curl, Stretch), (1 - Wave) * Math.Max(Pulse(t, 1.32, .135),
                    Math.Max(Pulse(t, 4.94, .12), Pulse(t, 5.21, .11))));

                // Two complete hops fit the three-second menu preview. A normal
                // click returns to idle after the first landing (1.15 seconds).
                double j = action == PetAction.Jump ? seconds % 1.5 : 0;
                Lift = Arc((j - .18) / .58) + .22 * Arc((j - .85) / .21);
                Squat = Pulse(j, .14, .118) + .86 * Pulse(j, .805, .089) + .19 * Pulse(j, 1.08, .07);
            }
        }

        internal static double Clamp(double x) => Math.Min(1, Math.Max(0, x));
        internal static double Ease(double x) => Clamp(x) * Clamp(x) * (3 - 2 * Clamp(x));
        internal static double Pulse(double x, double center, double radius) => Ease(1 - Math.Abs(x - center) / radius);
        internal static double Arc(double phase) => 4 * Clamp(phase) * (1 - Clamp(phase));
    }
}
