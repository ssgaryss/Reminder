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
        private static readonly ImageSource BuiltIn = BitmapFrame.Create(
            new Uri("pack://application:,,,/RestReminder;component/Pet.png"),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);

        public static ImageSource Current { get; private set; } = LoadInitial();

        private static ImageSource LoadInitial()
        {
            try
            {
                if (File.Exists(SavedImage)) return ReadPng(SavedImage);
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                // An unreadable local copy must not prevent scheduled reminders.
            }
            return BuiltIn;
        }

        private static ImageSource ReadPng(string path)
        {
            // Load just the static frame and release the file before replacing it.
            using var stream = File.OpenRead(path);
            var png = new PngBitmapDecoder(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
            var frame = png.Frames[0];
            frame.Freeze();
            return frame;
        }

        private static bool IsImageError(Exception ex) =>
            ex is IOException || ex is UnauthorizedAccessException || ex is FormatException ||
            ex is ArgumentException || ex is NotSupportedException || ex is InvalidOperationException ||
            ex is COMException || ex is System.Security.SecurityException;

        internal static void Choose(Window owner)
        {
            var picker = new OpenFileDialog
            {
                Title = "选择桌面宠物图片",
                Filter = "PNG 图片 (*.png)|*.png",
                CheckFileExists = true
            };
            if (picker.ShowDialog(owner) != true) return;

            try
            {
                Directory.CreateDirectory(Folder);
                string pending = Path.Combine(Folder, Path.GetRandomFileName());
                try
                {
                    using (var source = File.OpenRead(picker.FileName))
                    using (var copy = new FileStream(pending, FileMode.CreateNew, FileAccess.Write))
                        source.CopyTo(copy);

                    var image = ReadPng(pending);
                    if (File.Exists(SavedImage)) File.Replace(pending, SavedImage, null);
                    else File.Move(pending, SavedImage);
                    Current = image;
                }
                finally
                {
                    File.Delete(pending);
                }
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException("无法保存宠物图片，请选择有效的 PNG 图片并检查文件夹权限。", ex);
            }
        }

        internal static void Reset()
        {
            try
            {
                if (File.Exists(SavedImage)) File.Delete(SavedImage);
                Current = BuiltIn;
            }
            catch (Exception ex) when (IsImageError(ex))
            {
                throw new InvalidOperationException("无法恢复默认图片，请检查宠物图片是否被其他程序占用。", ex);
            }
        }
    }
}
