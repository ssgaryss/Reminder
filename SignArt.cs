using System;
using System.Windows;
using System.Windows.Media;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    // Both drawing layers use the placard's 480 x 440 coordinates. Keeping the
    // toes in front of its top rail gives the grip depth without covering text.
    internal static class SignArt
    {
        internal static void Draw(DrawingContext c, PetKind kind, double seconds, bool foreground)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 480, 440));
            if (foreground)
            {
                Grip(c, kind, -1, seconds);
                Grip(c, kind, 1, seconds);
                return;
            }

            // Phase the first smile just after arrival. The existing expressions
            // supply the wink, blinks, ear twitches and breathing between smiles.
            double phase = (seconds + .39) % 6;
            var m = new Motion(PetAction.Wave, phase, false, seconds);
            Spark(c, 83, 103, 1, seconds);
            Spark(c, 115, 71, .5, seconds + .45);
            Spark(c, 109, 145, .57, seconds + 1.3);
            Spark(c, 392, 53, .83, seconds + .67);
            Spark(c, 422, 76, .45, seconds + .12);
            if (kind == PetKind.Custom) return;
            if (kind == PetKind.Pikachu) Tail(c, m);
            else Spark(c, 402, 138, .9, seconds + 1.5);

            var (y, size) = kind switch
            {
                PetKind.Pikachu => (142, 1.15),
                PetKind.Panda => (136, 1.27),
                _ => (135, 1.36)
            };
            double tilt = 2.5 * m.Sway + 2 * m.Look - 3 * m.Wave;
            Pose(c, 240 + 3 * m.Look, y - 2.2 * m.Breath, tilt, size, size);
            switch (kind)
            {
                case PetKind.Pikachu: PikachuArt.Head(c, m, phase, tilt); break;
                case PetKind.Panda: PandaArt.Head(c, m, phase); break;
                case PetKind.Cat: CatArt.Face(c, phase, m.Blink, 0, m.Wave, false); break;
            }
            c.Pop();
        }

        private static void Tail(DrawingContext c, Motion m)
        {
            // A bent tail reaches out from behind the sign, lagging the nod.
            Pose(c, 299, 203, 5 * Math.Sin(Tau * m.Time / 3 - .8));
            const string tail = "M-8 4L30 -21L10 -36L48 -57L30 -80Q53 -105 87 -123Q105 -104 114 -80L69 -58L81 -42L45 -24L62 -8L26 8Z";
            c.DrawGeometry(Paint("FFEE90/FFC332"), Line("40252A", 4.5), Shape(tail));
            c.DrawGeometry(Paint("E7A22A"), null,
                Shape("M32 -80L56 -62L103 -84L104 -95L111 -81L66 -59L78 -43L54 -33L68 -46Z"));
            c.DrawGeometry(Paint("9B512E"), null, Shape("M1 1L34 -21L24 -29L38 -28L36 -21L56 -9L31 5Z"));
            Stroke(c, "FFF9C7", 4.5, "M43 -81Q63 -100 82 -111");
            c.Pop();
        }

        private static void Grip(DrawingContext c, PetKind kind, int side, double seconds)
        {
            var (fur, ink, toes, light) = kind switch
            {
                PetKind.Pikachu => ("FFEB82/FFC133", "40252A", "B56727", "FFF4B5"),
                PetKind.Panda => ("895450/4B2A35", "432431", "CB836B", "B9775D"),
                _ => ("FFFCED/FFDB9A", "693722", "D68E51", "FFFFFF")
            };
            double flex = Pulse(seconds % 6, side < 0 ? 1.05 : 3.95, .36);
            double x = 240 + side * 75;
            c.DrawEllipse(Paint("45371D27"), null, new Point(x, 204), 25, 12);
            Pose(c, x + side * flex, 194 - 3 * flex, side * (6 + 5 * flex), side);
            const string paw = "M-23 -2Q-22 -19 0 -19Q22 -19 23 -2C24 9 18 17 9 14Q0 21 -9 14C-18 17 -24 9 -23 -2Z";
            c.DrawGeometry(Paint(fur), Line(ink, 4.2), Shape(paw));
            Stroke(c, toes, 2.6, "M-9 13Q-11 8 -9 4M9 13Q11 8 9 4");
            Stroke(c, light, 3.6, "M-13 -8Q-8 -13 -1 -13");
            c.Pop();
        }

        private static void Spark(DrawingContext c, double x, double y, double size, double seconds)
        {
            double pulse = Math.Sin(Tau * seconds / 2);
            double scale = size * (1 + .22 * pulse);
            Pose(c, x, y - 3 * pulse, 7 * pulse, scale, scale);
            const string star = "M0 -17Q3 -3 13 0Q3 3 0 17Q-3 3 -13 0Q-3 -3 0 -17Z";
            c.DrawGeometry(Paint("FFFCD8/FFC441"), Line("74431F", 2.4), Shape(star));
            c.Pop();
        }
    }
}
