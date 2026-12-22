using System;
using System.Windows;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    // All coordinates are physical pixels of the work area containing the pet.
    internal static class RestFlight
    {
        internal static (Rect Actor, double Opacity) At(double seconds, Rect area, Rect origin, double scale)
        {
            // Match the crouch, takeoff and landing of the existing jump pose.
            double u = Clamp((seconds - .13) / .52);
            double progress = Ease(u);
            double size = origin.Width + (286 * scale - origin.Width) * progress;
            size = Math.Min(size, Math.Min(area.Width, area.Height));
            double x = origin.X + origin.Width / 2;
            double y = origin.Y + origin.Height / 2;
            x += (area.X + area.Width / 2 - x) * progress;
            y += (area.Y + area.Height / 2 - 64 * scale - y) * progress;
            y -= Arc(u) * Math.Min(128 * scale, area.Height * .16);
            double left = Math.Max(area.Left, Math.Min(area.Right - size, x - size / 2));
            double top = Math.Max(area.Top, Math.Min(area.Bottom - size, y - size / 2));
            return (new Rect(left, top, size, size), 1 - Ease((seconds - .65) / .17));
        }

        internal static Point WindowPosition(Rect area, Rect actor, double scale, double seconds)
        {
            // Keep the sprite entirely inside its small host even across an
            // ultrawide display. By the first sign frame, center the window.
            double w = 480 * scale, h = 440 * scale;
            if (seconds >= .65)
                return new Point(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2);
            double x = Math.Max(actor.Right - w, Math.Min(actor.Left, area.X + (area.Width - w) / 2));
            double y = Math.Max(actor.Bottom - h, Math.Min(actor.Top, area.Y + (area.Height - h) / 2));
            return new Point(Math.Max(area.Left, Math.Min(area.Right - w, x)),
                Math.Max(area.Top, Math.Min(area.Bottom - h, y)));
        }
    }
}
