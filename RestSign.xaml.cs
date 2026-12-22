using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using static RestReminder.PetDrawing;

namespace RestReminder
{
    public partial class RestSign : UserControl
    {
        private readonly PetKind kind = PetImage.Kind;
        private readonly DrawingGroup back = new DrawingGroup();
        private readonly DrawingGroup grip = new DrawingGroup();
        private readonly TranslateTransform lift = new TranslateTransform();
        private readonly TranslateTransform bounce = new TranslateTransform();

        internal RestSign(string title, string hint, bool preview)
        {
            InitializeComponent();
            Message.Text = title;
            // Let the Viewbox fit short messages on one line. Wrap longer ones
            // before scaling would reduce the single line below 32 DIPs.
            Message.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            const double lineWidth = 367;
            double textWidth = Message.DesiredSize.Width / Message.FontSize;
            if (textWidth * 32 > lineWidth)
            {
                Message.TextWrapping = TextWrapping.Wrap;
                Message.MaxWidth = lineWidth;
                Message.FontSize = Math.Max(20, Math.Min(32, Math.Floor(lineWidth / Math.Ceiling(textWidth / 2))));
            }
            TimeLabel.Text = (preview ? "预览  ·  " : "") + (string.IsNullOrWhiteSpace(hint) ? "桌面提醒" : hint);
            Mascot.Source = new DrawingImage(back);
            Paws.Source = new DrawingImage(grip);
            if (kind == PetKind.Custom)
            {
                CustomPet.Visibility = Visibility.Visible;
                CustomPet.Play(PetAction.Wave);
            }
            Placard.RenderTransform = lift;
            Scene.RenderTransform = bounce;
            DrawAt(1.8);
        }

        internal void DrawAt(double seconds)
        {
            Opacity = Ease((seconds - .65) / .17);
            IsHitTestVisible = seconds >= .9;
            if (Opacity == 0) return;
            double t = Math.Max(0, seconds - .65);
            bounce.Y = 16 * (1 - Ease(t / .23)) - 6 * Pulse(t, .27, .14);
            lift.Y = 39 * (1 - Ease(t / .3)) - 6 * Pulse(t, .34, .13);
            using (var c = back.Open()) SignArt.Draw(c, kind, t, false);
            using (var c = grip.Open()) SignArt.Draw(c, kind, t, true);
        }
    }
}
