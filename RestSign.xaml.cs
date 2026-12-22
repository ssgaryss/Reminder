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
            // Keep a renamed reminder readable in the same two-line space.
            if (title.Length > 6) Message.FontSize = title.Length > 20 ? 23 : 32;
            TimeLabel.Text = (preview ? "预览  ·  " : "") + (string.IsNullOrWhiteSpace(hint) ? "休息提醒" : hint);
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
