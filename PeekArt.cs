using System.Windows;
using System.Windows.Media;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    internal static class PeekArt
    {
        // Draw against the bottom of the same 256-unit stage as a full pet,
        // then turn the whole ledge towards the selected side of the monitor.
        internal static void Draw(DrawingContext c, PetKind kind, PetEdge edge, PetAction action, double seconds)
        {
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 256, 256));
            if (edge == PetEdge.None || kind == PetKind.Custom) return;
            var (angle, lean) = edge switch
            {
                PetEdge.Left => (90, -10),
                PetEdge.Right => (-90, 10),
                PetEdge.Top => (180, 4),
                _ => (0, -3)
            };
            c.PushClip(Shape("M0 0H256V256H0Z"));
            c.PushTransform(new RotateTransform(angle, 128, 128));
            var rest = action == PetAction.Sleep ? PetAction.Sleep : PetAction.Idle;
            var m = new Motion(rest, seconds, false, seconds);

            // A paw stays planted when the head turns and the opposite paw
            // lifts slightly. Only the face moves down as the pet nods off.
            double tilt = lean + 2 * m.Sway + 3 * m.Look;
            double y = kind == PetKind.Pikachu ? 228 : 220;
            Pose(c, 128 + 5 * m.Look, y - 2.8 * m.Breath + 8 * m.Curl, tilt);
            switch (kind)
            {
                case PetKind.Pikachu: PikachuArt.Head(c, m, seconds, tilt); break;
                case PetKind.Panda: PandaArt.Head(c, m, seconds); break;
                case PetKind.Cat: CatArt.Face(c, seconds, m.Blink, 0, 0, m.Curl > .8); break;
            }
            c.Pop();

            var (spacing, fur, ink, toes) = kind switch
            {
                PetKind.Pikachu => (72, "FFEA80/FFC534", "40252A", "B06A31"),
                PetKind.Panda => (84, "794A46/492936", "432431", "C8836D"),
                _ => (81, "FFFAE1/FFE2A6", "693722", "CF873D")
            };
            for (int side = -1; side <= 1; side += 2)
            {
                double lift = Pulse(seconds % 6, side < 0 ? 2.16 : 4.25, .5) * (1 - m.Curl);
                Pose(c, 128 + spacing * side, 252 - 3 * lift, side * (5 + 6 * lift), side);
                c.DrawGeometry(Paint(fur), Line(ink, 4),
                    Shape("M-20 6C-22 -8 -13 -17 0 -17C13 -17 22 -8 20 6L19 12H-19Z"));
                Stroke(c, toes, 2.6, "M-7 6Q-8 1 -6 -4M6 6Q7 1 5 -4");
                c.Pop();
            }
            c.Pop();
            c.Pop();
        }
    }
}
