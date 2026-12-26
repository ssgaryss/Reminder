using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace RestReminder
{
    internal enum PetKind { Pikachu, Panda, Cat, Custom }

    internal static class PetSize
    {
        public const int Minimum = 50;
        public const int Maximum = 200;
        public const int Default = 100;

        // The desktop window uses device-independent units. WPF applies the
        // monitor's DPI once, independently of the user's size preference.
        internal static double Side(int percent) => Math.Round(116.0 * percent / Default);
    }

    public static class PetImage
    {
        private const int MaxBytes = 16 * 1024 * 1024;

        // Decoding a candidate image or testing a separate library never reads the user's files.
        private static Library? active;
        internal static Library Local
        {
            get => active ??= new Library(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RestReminder"),
                BitmapFrame.Create(new Uri("pack://application:,,,/RestReminder;component/Pet.png"),
                    BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
            set => active = value;
        }

        internal static PetKind Kind => Local.Kind;
        internal static bool Has(PetAction action) => Local.Has(action);
        internal static (ImageSource Frame, byte[]? Animation) For(PetAction action) => Local.For(action);

        private static byte[] ReadFile(string path)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > MaxBytes) throw new InvalidDataException("图片不能超过 16 MB。");
            using var reader = new BinaryReader(stream);
            return reader.ReadBytes((int)stream.Length);
        }

        internal static (ImageSource Frame, byte[]? Animation) Decode(byte[] data)
        {
            if (data.Length < 13 || data.Length > MaxBytes)
                throw new InvalidDataException("请选择不超过 16 MB 的完整 PNG 或 GIF 图片。");
            using var stream = new MemoryStream(data, false);
            bool gif = data[0] == 'G' && data[1] == 'I' && data[2] == 'F';
            BitmapDecoder decoder;
            if (gif)
            {
                int width = data[6] | data[7] << 8;
                int height = data[8] | data[9] << 8;
                if (width < 1 || height < 1 || width > 1024 || height > 1024)
                    throw new InvalidDataException("请选择宽高不超过 1024 像素的 GIF。");
                decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnDemand);
            }
            else
            {
                if (data[0] != 0x89 || data[1] != 'P' || data[2] != 'N' || data[3] != 'G')
                    throw new InvalidDataException("仅支持 PNG 和 GIF 图片。");
                decoder = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnDemand);
            }
            if (decoder.Frames.Count == 0) throw new InvalidDataException("无法读取图片帧。");
            var first = decoder.Frames[0];
            if ((long)first.PixelWidth * first.PixelHeight > 16_777_216)
                throw new InvalidDataException("图片分辨率过高，请先缩小图片。");
            // Detach the preview from the stream so the source file can be moved or deleted.
            var frame = new WriteableBitmap(first);
            frame.Freeze();
            return (frame, gif && decoder.Frames.Count > 1 ? data : null);
        }

        private static bool IsImageError(Exception ex) =>
            ex is IOException || ex is InvalidDataException || ex is UnauthorizedAccessException || ex is FormatException ||
            ex is ArgumentException || ex is NotSupportedException || ex is InvalidOperationException ||
            ex is COMException || ex is System.Security.SecurityException;

        internal static void Choose(Window owner, PetAction action)
        {
            var picker = new OpenFileDialog
            {
                Title = "选择桌面宠物图片",
                Filter = "宠物图片 (*.gif;*.png)|*.gif;*.png|GIF 动图 (*.gif)|*.gif|PNG 图片 (*.png)|*.png",
                CheckFileExists = true
            };
            if (picker.ShowDialog(owner) != true) return;
            try
            {
                Local.Import(action, ReadFile(picker.FileName));
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException(ex is InvalidDataException ? ex.Message :
                    "无法保存宠物图片，请选择有效的 PNG 或 GIF，并检查文件夹权限。", ex);
            }
        }

        internal static void SelectKind(PetKind kind)
        {
            try { Local.SelectKind(kind); }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException("无法保存宠物选择，请检查文件夹权限。", ex);
            }
        }

        internal static void Clear(PetAction action)
        {
            try { Local.Clear(action); }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException("无法清除此动作的图片，请检查文件夹权限。", ex);
            }
        }

        internal sealed class Library
        {
            private readonly string folder;
            private readonly string modePath;
            private readonly string sizePath;
            private readonly ImageSource fallback;
            private readonly Dictionary<PetAction, (ImageSource Frame, byte[]? Animation)?> cache = new();
            internal PetKind Kind { get; private set; }
            internal int SizePercent { get; private set; }

            private int ReadSize()
            {
                try
                {
                    if (File.Exists(sizePath) && new FileInfo(sizePath).Length <= 16 &&
                        int.TryParse(File.ReadAllText(sizePath), NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) &&
                        value >= PetSize.Minimum && value <= PetSize.Maximum)
                        return value;
                }
                catch (Exception ex) when (IsImageError(ex)) { }
                return PetSize.Default;
            }

            internal void SaveSize(int percent)
            {
                if (percent < PetSize.Minimum || percent > PetSize.Maximum)
                    throw new ArgumentOutOfRangeException(nameof(percent));
                if (percent == SizePercent) return;
                try
                {
                    Write(sizePath, Encoding.ASCII.GetBytes(percent.ToString(CultureInfo.InvariantCulture)));
                    SizePercent = percent;
                }
                catch (Exception ex) when (IsImageError(ex))
                {
                    throw new InvalidOperationException("无法保存宠物大小，请检查文件夹权限。", ex);
                }
            }

            internal PetDock? LoadDock()
            {
                try
                {
                    string path = Path.Combine(folder, "PetPosition.txt");
                    return File.Exists(path) && new FileInfo(path).Length <= 64
                        ? PetDock.Parse(File.ReadAllText(path)) : null;
                }
                catch (Exception ex) when (IsImageError(ex)) { return null; }
            }

            internal void SaveDock(PetDock dock)
            {
                try { Write(Path.Combine(folder, "PetPosition.txt"), Encoding.ASCII.GetBytes(dock.ToString())); }
                catch (Exception ex) when (IsImageError(ex))
                {
                    // A read-only profile must not prevent dragging or reminders.
                }
            }

            internal Library(string folder, ImageSource fallback)
            {
                this.folder = folder;
                this.fallback = fallback;
                modePath = Path.Combine(folder, "PetMode.txt");
                sizePath = Path.Combine(folder, "PetSize.txt");
                SizePercent = ReadSize();
                // Older installations have no mode setting. Preserve their selected idle image.
                Kind = ReadMode() ?? (Has(PetAction.Idle) ? PetKind.Custom : PetKind.Pikachu);
            }

            private PetKind? ReadMode()
            {
                try
                {
                    if (!File.Exists(modePath) || new FileInfo(modePath).Length > 16) return null;
                    return File.ReadAllText(modePath).Trim() switch
                    {
                        "pikachu" => PetKind.Pikachu,
                        "panda" => PetKind.Panda,
                        "cat" => PetKind.Cat,
                        "custom" => PetKind.Custom,
                        _ => null
                    };
                }
                catch (Exception ex) when (IsImageError(ex)) { return null; }
            }

            internal void SelectKind(PetKind kind)
            {
                string mode = kind switch
                {
                    PetKind.Pikachu => "pikachu",
                    PetKind.Panda => "panda",
                    PetKind.Cat => "cat",
                    PetKind.Custom => "custom",
                    _ => throw new ArgumentOutOfRangeException(nameof(kind))
                };
                Write(modePath, Encoding.ASCII.GetBytes(mode));
                Kind = kind;
            }

            // Keep the original filenames for Idle. Only app-owned, fixed filenames are writable.
            private string FileFor(PetAction action, bool gif)
            {
                string name = action switch
                {
                    PetAction.Idle => "Pet",
                    PetAction.Jump => "Pet.Jump",
                    PetAction.Wave => "Pet.Wave",
                    PetAction.Sleep => "Pet.Sleep",
                    _ => throw new ArgumentOutOfRangeException(nameof(action))
                };
                return Path.Combine(folder, name + (gif ? ".gif" : ".png"));
            }

            private (ImageSource Frame, byte[]? Animation)? Read(PetAction action)
            {
                if (cache.TryGetValue(action, out var image)) return image;
                foreach (string path in new[] { FileFor(action, true), FileFor(action, false) })
                {
                    if (!File.Exists(path)) continue;
                    try
                    {
                        image = Decode(ReadFile(path));
                        break;
                    }
                    catch (Exception ex) when (IsImageError(ex))
                    {
                        // A broken image must not prevent other slots or reminders from loading.
                    }
                }
                cache[action] = image;
                return image;
            }

            internal bool Has(PetAction action) => Read(action).HasValue;

            internal (ImageSource Frame, byte[]? Animation) For(PetAction action) =>
                Read(action) ?? Read(PetAction.Idle) ?? (fallback, (byte[]?)null);

            internal void Import(PetAction action, byte[] data)
            {
                var image = Decode(data);
                bool gif = data[0] == 'G';
                Write(FileFor(action, gif), data);
                cache.Remove(action);
                File.Delete(FileFor(action, !gif));
                cache[action] = image;
                SelectKind(PetKind.Custom);
            }

            internal void Clear(PetAction action)
            {
                cache.Remove(action);
                if (!Directory.Exists(folder)) return;
                // Preserve the mode when removing the only evidence of a legacy custom selection.
                if (action == PetAction.Idle && Kind == PetKind.Custom && !File.Exists(modePath))
                    SelectKind(PetKind.Custom);
                File.Delete(FileFor(action, true));
                File.Delete(FileFor(action, false));
            }

            private void Write(string path, byte[] data)
            {
                Directory.CreateDirectory(folder);
                string pending = Path.Combine(folder, Path.GetRandomFileName());
                var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                try
                {
                    using (stream)
                    {
                        stream.Write(data, 0, data.Length);
                        stream.Flush(true);
                    }
                    AtomicFile.Commit(pending, path);
                }
                finally
                {
                    File.Delete(pending);
                }
            }

        }
    }
}
