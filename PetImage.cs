using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace RestReminder
{
    public static class PetImage
    {
        private static readonly string Folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RestReminder");
        private static readonly string SavedImage = Path.Combine(Folder, "Pet.png");
        private static readonly string SavedGif = Path.Combine(Folder, "Pet.gif");
        private const int MaxBytes = 16 * 1024 * 1024;
        private static readonly ImageSource BuiltIn = BitmapFrame.Create(
            new Uri("pack://application:,,,/RestReminder;component/Pet.png"),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        public static ImageSource Current { get; private set; } = BuiltIn;
        internal static byte[]? GifData { get; private set; }

        static PetImage()
        {
            foreach (string path in new[] { SavedGif, SavedImage })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    (Current, GifData) = Decode(ReadFile(path));
                    break;
                }
                catch (Exception ex) when (IsImageError(ex))
                {
                    // A corrupt local image must not prevent reminders from running.
                }
            }
        }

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

        internal static void Choose(Window owner)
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
                byte[] bytes = ReadFile(picker.FileName);
                var image = Decode(bytes);
                string target = bytes[0] == 'G' ? SavedGif : SavedImage;
                string old = target == SavedGif ? SavedImage : SavedGif;
                Directory.CreateDirectory(Folder);
                string pending = Path.Combine(Folder, Path.GetRandomFileName());
                try
                {
                    File.WriteAllBytes(pending, bytes);
                    if (File.Exists(target)) File.Replace(pending, target, null);
                    else File.Move(pending, target);
                    if (File.Exists(old)) File.Delete(old);
                    (Current, GifData) = image;
                }
                finally
                {
                    File.Delete(pending);
                }
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException(ex is InvalidDataException ? ex.Message :
                    "无法保存宠物图片，请选择有效的 PNG 或 GIF，并检查文件夹权限。", ex);
            }
        }

        internal static void Reset()
        {
            try
            {
                if (File.Exists(SavedImage)) File.Delete(SavedImage);
                if (File.Exists(SavedGif)) File.Delete(SavedGif);
                GifData = null;
                Current = BuiltIn;
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException("无法恢复默认图片，请检查宠物图片是否被其他程序占用。", ex);
            }
        }
    }
}
