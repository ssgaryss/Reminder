using System;
using System.Globalization;

namespace RestReminder
{
    internal enum PetEdge { None, Left, Top, Right, Bottom }

    // Coordinates are native screen pixels. A center point also tells Windows
    // which work area to use when restoring a pet on a secondary monitor.
    internal readonly struct PetDock
    {
        internal PetEdge Edge { get; }
        internal int X { get; }
        internal int Y { get; }

        internal PetDock(PetEdge edge, int x, int y) => (Edge, X, Y) = (edge, x, y);

        internal static PetEdge Nearest(int left, int top, int right, int bottom, int threshold)
        {
            // Signed gaps let a partially off-screen drop snap to that edge.
            int gap = Math.Min(Math.Min(left, right), Math.Min(top, bottom));
            if (gap > threshold) return PetEdge.None;
            if (gap == left) return PetEdge.Left;
            if (gap == right) return PetEdge.Right;
            return gap == top ? PetEdge.Top : PetEdge.Bottom;
        }

        internal (int x, int y) Position(int width, int height, int left, int top, int right, int bottom)
        {
            int x = Edge == PetEdge.Left ? left : Edge == PetEdge.Right ? right - width : X - width / 2;
            int y = Edge == PetEdge.Top ? top : Edge == PetEdge.Bottom ? bottom - height : Y - height / 2;
            return (Math.Max(left, Math.Min(x, right - width)), Math.Max(top, Math.Min(y, bottom - height)));
        }

        public override string ToString() => FormattableString.Invariant($"{Edge},{X},{Y}");

        internal static PetDock? Parse(string value)
        {
            var parts = value.Split(',');
            if (parts.Length != 3 || !Enum.TryParse(parts[0], out PetEdge edge) ||
                !Enum.IsDefined(typeof(PetEdge), edge) ||
                !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int x) ||
                !int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int y) ||
                Math.Abs((long)x) > 1000000 || Math.Abs((long)y) > 1000000) return null;
            return new PetDock(edge, x, y);
        }
    }
}
