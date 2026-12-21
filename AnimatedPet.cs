using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RestReminder
{
    public sealed class AnimatedPet : Image
    {
        private readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Background);
        private Playback? playback;
        private readonly Stopwatch elapsed = new Stopwatch();
        private readonly Stopwatch ambient = Stopwatch.StartNew();
        private readonly DrawingGroup drawing = new DrawingGroup();
        private readonly DrawingImage mascot;
        private bool waking;
        private ImageSource? still;
        internal PetAction Action { get; private set; }
        internal PetEdge PeekEdge { get; private set; }

        internal void SetPeek(PetEdge edge)
        {
            if (PeekEdge == edge) return;
            PeekEdge = edge;
            if (Source == mascot) PaintMascot();
        }

        public AnimatedPet()
        {
            mascot = new DrawingImage(drawing);
            timer.Tick += (_, _) =>
            {
                if (playback != null) NextFrame();
                else if (Source == mascot) PaintMascot();
            };
            Loaded += (_, _) => Refresh();
            IsVisibleChanged += (_, _) => Refresh();
            Unloaded += (_, _) => Stop();
            Refresh();
        }

        internal void Play(PetAction action, bool restart = false)
        {
            if (Action == action && !restart) return;
            bool wake = IsVisible && HasWakeAnimation &&
                        Action == PetAction.Sleep && action != PetAction.Sleep;
            Action = action;
            Refresh(wake);
        }

        private static bool HasWakeAnimation =>
            PetImage.Kind == PetKind.Pikachu || PetImage.Kind == PetKind.Panda;

        private void PaintMascot()
        {
            double seconds = elapsed.Elapsed.TotalSeconds;
            using var dc = drawing.Open();
            if (PeekEdge != PetEdge.None)
                PeekArt.Draw(dc, PetImage.Kind, PeekEdge, Action, seconds);
            else if (PetImage.Kind == PetKind.Pikachu)
                PikachuArt.Draw(dc, Action, seconds, waking, ambient.Elapsed.TotalSeconds);
            else if (PetImage.Kind == PetKind.Panda)
                PandaArt.Draw(dc, Action, seconds, waking, ambient.Elapsed.TotalSeconds);
            else
                CatArt.Draw(dc, Action, seconds);

            // Use a higher frame rate while settling to sleep and stretching awake.
            bool transition = HasWakeAnimation &&
                ((waking && seconds < 1.4) || (Action == PetAction.Sleep && seconds < 1));
            var interval = TimeSpan.FromMilliseconds(transition ? 32 : Action switch
            {
                PetAction.Sleep => 80, PetAction.Idle => 52, _ => 32
            });
            if (timer.Interval != interval) timer.Interval = interval;
        }

        internal void Refresh() => Refresh(false);

        private void Refresh(bool wake)
        {
            Stop();
            if (PetImage.Kind != PetKind.Custom)
            {
                waking = wake;
                still = null;
                Source = mascot;
                elapsed.Restart();
                PaintMascot();
                if (IsLoaded && IsVisible) timer.Start();
                return;
            }
            (still, byte[]? data) = PetImage.For(Action);
            Source = still;
            if (!IsLoaded || !IsVisible || data == null) return;
            try
            {
                playback = new Playback(data);
                NextFrame();
            }
            catch (Exception)
            {
                Stop(); // A broken animation must not interrupt a reminder.
            }
        }

        private void NextFrame()
        {
            if (playback == null) return;
            try
            {
                timer.Interval = playback.Draw();
                if (Source != playback.Bitmap) Source = playback.Bitmap;
                if (playback.Count > 1) timer.Start();
            }
            catch (Exception)
            {
                // Later frames may be malformed even if the first frame decoded.
                Stop();
            }
        }

        private void Stop()
        {
            timer.Stop();
            elapsed.Reset();
            playback?.Dispose();
            playback = null;
            if (still != null) Source = still;
        }

        // Off-screen tests use the same composition path as the running control.
        internal static BitmapSource RenderFrame(byte[] gifData, int index)
        {
            using var player = new Playback(gifData);
            if (index < 0 || index >= player.Count) throw new ArgumentOutOfRangeException(nameof(index));
            for (int i = 0; i <= index; i++) player.Draw();
            player.Bitmap.Freeze();
            return player.Bitmap;
        }

        private sealed class Playback : IDisposable
        {
            internal readonly byte[] Data;
            internal readonly WriteableBitmap Bitmap;
            internal int Count => decoder.Frames.Count;

            private readonly MemoryStream stream;
            private readonly GifBitmapDecoder decoder;
            private readonly int width, height, background;
            private readonly int[] canvas;
            private int[] pixels = Array.Empty<int>();
            private int[] saved = Array.Empty<int>();
            private int next, disposal;
            private Int32Rect previous;

            internal Playback(byte[] data)
            {
                Data = data;
                stream = new MemoryStream(data, false);
                decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
                var first = decoder.Frames[0];
                var metadata = decoder.Metadata as BitmapMetadata;
                width = Read(metadata, "/logscrdesc/Width", first.PixelWidth);
                height = Read(metadata, "/logscrdesc/Height", first.PixelHeight);
                // Bound allocations even if a corrupt file declares a huge logical screen.
                if (width <= 0 || height <= 0 || (long)width * height > 16_777_216)
                    throw new InvalidDataException("GIF 画布尺寸无效。");
                canvas = new int[width * height];
                Bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
                int index = Read(metadata, "/logscrdesc/BackgroundColorIndex", -1);
                IList<Color>? palette = decoder.Palette?.Colors;
                if (palette != null && index >= 0 && index < palette.Count &&
                    Read(first.Metadata as BitmapMetadata, "/grctlext/TransparencyFlag") == 0)
                {
                    Color color = palette[index];
                    background = unchecked((int)0xff000000) | color.R << 16 | color.G << 8 | color.B;
                }
            }

            private static int Read(BitmapMetadata? metadata, string query, int fallback = 0)
            {
                object? value = metadata?.GetQuery(query);
                return value == null ? fallback : Convert.ToInt32(value);
            }

            internal TimeSpan Draw()
            {
                var frame = decoder.Frames[next];
                var meta = frame.Metadata as BitmapMetadata;
                var region = new Int32Rect(Read(meta, "/imgdesc/Left"), Read(meta, "/imgdesc/Top"),
                    frame.PixelWidth, frame.PixelHeight);
                if (region.X < 0 || region.Y < 0 || region.Width > width - region.X ||
                    region.Height > height - region.Y) throw new InvalidDataException("GIF 帧超出画布。");

                if (next == 0) Clear(new Int32Rect(0, 0, width, height));
                else if (disposal == 2) Clear(previous);
                else if (disposal == 3) CopyRegion(previous, restore: true);

                // Disposal 3 restores the canvas from immediately before this frame.
                // Only save the affected rectangle; do not cache every decoded frame.
                int count = region.Width * region.Height;
                disposal = Read(meta, "/grctlext/Disposal");
                if (disposal == 3)
                {
                    if (saved.Length < count) saved = new int[count];
                    CopyRegion(region, restore: false);
                }

                if (pixels.Length < count) pixels = new int[count];
                var source = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                source.CopyPixels(pixels, region.Width * 4, 0);
                for (int y = 0, i = 0; y < region.Height; y++)
                {
                    int dest = (region.Y + y) * width + region.X;
                    for (int x = 0; x < region.Width; x++, i++)
                    {
                        // GIF transparency is binary. Transparent pixels leave the old frame visible.
                        if ((pixels[i] & 0xff000000) != 0) canvas[dest + x] = pixels[i];
                    }
                }
                Bitmap.WritePixels(new Int32Rect(0, 0, width, height), canvas, width * 4, 0);
                previous = region;
                next = (next + 1) % Count;
                int delay = Read(meta, "/grctlext/Delay");
                return TimeSpan.FromMilliseconds(delay == 0 ? 100 : delay * 10);
            }

            private void Clear(Int32Rect region)
            {
                for (int y = 0; y < region.Height; y++)
                {
                    int start = (region.Y + y) * width + region.X;
                    if (background == 0) Array.Clear(canvas, start, region.Width);
                    else for (int x = 0; x < region.Width; x++) canvas[start + x] = background;
                }
            }

            private void CopyRegion(Int32Rect region, bool restore)
            {
                for (int y = 0; y < region.Height; y++)
                {
                    int start = (region.Y + y) * width + region.X;
                    int offset = y * region.Width;
                    if (restore) Array.Copy(saved, offset, canvas, start, region.Width);
                    else Array.Copy(canvas, start, saved, offset, region.Width);
                }
            }

            public void Dispose() => stream.Dispose();
        }
    }
}
