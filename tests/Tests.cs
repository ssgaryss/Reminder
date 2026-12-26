using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace RestReminder.Tests
{
    internal static partial class Tests
    {
        private static int passed;

        private static void Check(bool condition, string label)
        {
            if (!condition) throw new Exception(label);
            ++passed;
            Console.WriteLine("PASS  " + label);
        }

        private static void Reject(Action action, string label)
        {
            try { action(); }
            catch (InvalidDataException) { Check(true, label); return; }
            throw new Exception(label);
        }

        private static void Storage(string path)
        {
            var items = ReminderStore.Load(path);
            Check(items.Count == 2 && items.All(x => x.Enabled) && items[0].Id != items[1].Id,
                "First run provides two independent enabled reminders");
            Check(items[0].Title == "该休息了" && items[0].IsDaily && items[0].Minutes == 1380 &&
                items[0].ScheduleText == "每天 23:00", "Default daily rest reminder");
            Check(items[1].Title == "起来活动" && !items[1].IsDaily && items[1].RotateActivity &&
                items[1].Minutes == 60 && items[1].ScheduleText == "每 60 分钟", "Default rotating activity reminder");

            var custom = new ReminderItem { Title = "水 & 茶 <两杯>", Minutes = 45, Enabled = false };
            items.Add(custom);
            ReminderStore.Save(items, path);
            var loaded = ReminderStore.Load(path);
            Check(loaded.Count == 3 && loaded[2].Title == custom.Title && loaded[2].Id == custom.Id &&
                loaded[2].Minutes == 45 && !loaded[2].Enabled && loaded[1].RotateActivity,
                "Chinese text, XML characters, IDs and switches survive a round trip");

            loaded[0].Minutes = 7 * 60 + 5;
            ReminderStore.Save(loaded, path);
            Check(ReminderStore.Load(path)[0].ScheduleText == "每天 07:05", "Replace existing schedule with padded time");
            loaded[0].Minutes = 1440;
            Reject(() => ReminderStore.Save(loaded, path), "Reject 24:00");
            loaded[0].Minutes = 0;
            loaded[1].Minutes = 0;
            Reject(() => ReminderStore.Save(loaded, path), "Reject zero interval");
            loaded[1].Minutes = 60;
            loaded.Add(loaded[1]);
            Reject(() => ReminderStore.Save(loaded, path), "Reject duplicate IDs");
            Check(ReminderStore.Load(path)[0].Minutes == 425, "Failed saves leave previous data intact");

            ReminderStore.Save(new List<ReminderItem>(), path);
            Check(ReminderStore.Load(path).Count == 0, "Deleting all items does not recreate defaults");
            File.WriteAllText(path, "<broken>");
            Reject(() => ReminderStore.Load(path), "Detect malformed XML");
        }

        private static void Timing()
        {
            var now = new DateTime(2026, 5, 8, 22, 0, 0);
            var due = now.AddHours(1);
            var daily = new ReminderItem { Title = "休息", IsDaily = true, Minutes = 23 * 60 };
            var interval = new ReminderItem { Title = "散步", Minutes = 60 };
            var items = new List<ReminderItem> { daily, interval };
            var clock = new ReminderClock();
            clock.Sync(items, now);
            Check(clock.NextDue(daily) == due && clock.NextDue(interval) == due &&
                clock.Tick(due.AddSeconds(-1)).Count == 0, "No early reminders");
            var ready = clock.Tick(due);
            Check(ready.Count == 2 && ready.Contains(daily) && ready.Contains(interval) &&
                clock.Tick(due).Count == 0, "Simultaneous reminders fire once each");
            Check(clock.NextDue(daily) == due.AddDays(1) && clock.NextDue(interval) == due.AddHours(1),
                "Daily and interval reminders advance independently");

            clock.Snooze(daily, due);
            interval.Title = "走动一下";
            clock.Sync(items, due.AddMinutes(1));
            Check(clock.NextDue(daily) == due.AddMinutes(5) && clock.NextDue(interval) == due.AddHours(1) &&
                clock.Tick(due.AddMinutes(5).AddSeconds(-1)).Count == 0, "Snooze is isolated and survives list changes");
            Check(clock.Tick(due.AddMinutes(5)).Single() == daily && clock.NextDue(daily) == due.AddDays(1),
                "Snoozed daily reminder returns to the original hour");

            var wake = due.AddHours(10);
            clock.Reset(wake);
            Check(clock.Tick(wake).Count == 0 && clock.NextDue(interval) == wake.AddHours(1) &&
                clock.NextDue(daily) == due.AddDays(1), "Resume skips missed intervals and preserves daily wall time");

            var midnight = new ReminderItem { Title = "新的一天", IsDaily = true, Minutes = 0 };
            clock.Sync(new List<ReminderItem> { midnight }, due);
            Check(midnight.ScheduleText == "每天 00:00" && clock.Tick(due.Date.AddDays(1)).Single() == midnight &&
                clock.NextDue(midnight) == due.Date.AddDays(2), "Midnight crosses the date boundary");
        }

        private static void Changes()
        {
            var start = new DateTime(2026, 5, 8, 10, 0, 0);
            var clock = new ReminderClock();
            var water = new ReminderItem { Title = "喝水", Minutes = 20 };
            var walk = new ReminderItem { Title = "散步", Minutes = 30 };
            var list = new List<ReminderItem> { water, walk };
            clock.Sync(list, start);
            walk.Minutes = 15;
            clock.Sync(list, start.AddMinutes(2));
            Check(clock.NextDue(water) == start.AddMinutes(20) && clock.NextDue(walk) == start.AddMinutes(17),
                "Editing one interval only resets that timer");

            list.Remove(walk);
            water.Enabled = false;
            clock.Sync(list, start.AddMinutes(3));
            clock.Snooze(walk, start.AddMinutes(4));
            Check(clock.NextDue(walk) == null && clock.NextDue(water) == null &&
                clock.Tick(start.AddHours(1)).Count == 0, "Deleted and disabled reminders cannot be triggered or snoozed");
            water.Enabled = true;
            clock.Sync(list, start.AddHours(1));
            Check(clock.NextDue(water) == start.AddMinutes(80), "Re-enabling starts a fresh interval");
            Check(clock.Tick(start.AddHours(3)).Single() == water && clock.Tick(start.AddHours(3)).Count == 0,
                "Late timer tick never replays an interval backlog");
        }

        private static void GifComposition()
        {
            // A three-pixel canvas, transparent index zero, and red, green and blue palette entries.
            var bytes = new List<byte>(System.Text.Encoding.ASCII.GetBytes("GIF89a"));
            bytes.AddRange(new byte[] { 3,0, 1,0, 0x81,0,0, 0,0,0, 255,0,0, 0,255,0, 0,0,255 });
            void Frame(byte x, byte index, byte disposal)
            {
                bytes.AddRange(new byte[] {
                    0x21,0xf9,4,(byte)(disposal << 2 | 1),10,0,0,0,
                    0x2c,x,0,0,0,1,0,1,0,0,
                    2,2,(byte)(0x44 | index << 3),1,0 // clear, one pixel, end
                });
            }
            Frame(0, 1, 1);
            Frame(1, 2, 3);
            Frame(2, 3, 2);
            Frame(0, 0, 1);
            bytes.Add(0x3b);
            int[] Pixels(int index)
            {
                var result = new int[3];
                AnimatedPet.RenderFrame(bytes.ToArray(), index).CopyPixels(result, 12, 0);
                return result;
            }
            int red = unchecked((int)0xffff0000), green = unchecked((int)0xff00ff00), blue = unchecked((int)0xff0000ff);
            Check(Pixels(1).SequenceEqual(new[] { red, green, 0 }), "GIF offset frames preserve earlier pixels");
            Check(Pixels(2).SequenceEqual(new[] { red, 0, blue }), "GIF restore-previous removes the temporary overlay");
            Check(Pixels(3).SequenceEqual(new[] { red, 0, 0 }), "GIF clear-to-background and transparent pixels");
        }

        private static void PetActions()
        {
            var state = new PetBehavior();
            var zero = TimeSpan.Zero;
            var idle = TimeSpan.FromMinutes(5);
            TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);
            Check(state.Resolve(zero, idle - Ms(1)) == PetAction.Idle &&
                state.NextCheck(zero, idle - Ms(1)) == Ms(1) &&
                state.Resolve(Ms(1), idle) == PetAction.Sleep, "Pet sleeps at exactly five minutes without input");
            Check(state.NextCheck(Ms(1), idle) <= Ms(250) && state.Resolve(Ms(251), zero) == PetAction.Idle,
                "Fresh input wakes a sleeping pet promptly");

            state.Trigger(PetAction.Jump, Ms(500));
            Check(state.Resolve(Ms(1649), idle) == PetAction.Jump && state.NextCheck(Ms(1649), idle) == Ms(1) &&
                state.Resolve(Ms(1650), zero) == PetAction.Idle, "Click jump lasts 1150 ms and takes priority over sleep");
            state.Trigger(PetAction.Wave, Ms(2000));
            Check(state.Resolve(Ms(4999), idle) == PetAction.Wave && state.Resolve(Ms(5000), idle) == PetAction.Sleep,
                "A wave wakes the pet for three seconds and then restores sleep");
            state.Trigger(PetAction.Wave, Ms(6000));
            state.Trigger(PetAction.Jump, Ms(6200));
            Check(state.Resolve(Ms(6200), zero) == PetAction.Jump && state.Resolve(Ms(7350), zero) == PetAction.Idle,
                "A new click supersedes the previous action without replaying it");
            foreach (var action in new[] { PetAction.Jump, PetAction.Wave, PetAction.Sleep })
            {
                state.Trigger(action, Ms(8000), preview: true);
                Check(state.Resolve(Ms(10999), zero) == action && state.Resolve(Ms(11000), zero) == PetAction.Idle,
                    $"Preview {action} for three seconds independently of input");
            }
            state.Trigger(PetAction.Jump, Ms(12000));
            state.Reset();
            Check(state.Resolve(zero, zero) == PetAction.Idle && state.Resolve(zero, idle) == PetAction.Sleep,
                "Reset discards the active action when a hidden pet restarts its clock");
        }

        private static void PetLibrary(byte[] png, byte[] gif, ImageSource fallback)
        {
            var folder = Path.Combine(Path.GetTempPath(), "RestReminder.Pets-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                PetImage.Library Open() => new PetImage.Library(folder, fallback);
                var modePath = Path.Combine(folder, "PetMode.txt");
                var pets = Open();
                Check(pets.Kind == PetKind.Pikachu && !pets.Has(PetAction.Idle) && pets.For(PetAction.Wave).Frame == fallback,
                    "Fresh library starts with Pikachu and has no custom images");
                Check(pets.SizePercent == 100, "Missing size setting preserves the original pet size");
                pets.SaveSize(85);
                Check(pets.SizePercent == 85 && Open().SizePercent == 85, "Pet size survives a restart");
                foreach (string value in new[] { "broken", "49", "201" })
                {
                    File.WriteAllText(Path.Combine(folder, "PetSize.txt"), value);
                    Check(Open().SizePercent == 100, $"Ignore invalid pet size '{value}'");
                }

                File.WriteAllBytes(Path.Combine(folder, "Pet.png"), png);
                pets = Open();
                Check(pets.Kind == PetKind.Custom && pets.Has(PetAction.Idle) && pets.For(PetAction.Idle).Frame != fallback,
                    "Recognize an existing custom image from before the mode setting");
                pets.Clear(PetAction.Idle);
                Check(Open().Kind == PetKind.Custom, "Clearing the legacy image preserves the user's custom mode");

                pets.SelectKind(PetKind.Pikachu);
                pets.Import(PetAction.Idle, gif);
                Check(pets.Kind == PetKind.Custom && Open().Kind == PetKind.Custom,
                    "Importing an image switches from Pikachu to custom mode");
                pets.Import(PetAction.Jump, png);
                pets.Import(PetAction.Wave, gif);
                Check(!pets.Has(PetAction.Sleep) && pets.For(PetAction.Sleep).Animation!.SequenceEqual(gif) &&
                    pets.For(PetAction.Jump).Animation == null && pets.For(PetAction.Wave).Animation != null,
                    "Empty action uses animated idle while other slots keep their own images");
                foreach (var (kind, token) in new[]
                {
                    (PetKind.Pikachu, "pikachu"), (PetKind.Panda, "panda"),
                    (PetKind.Cat, "cat"), (PetKind.Custom, "custom")
                })
                {
                    pets.SelectKind(kind);
                    pets = Open();
                    Check(File.ReadAllText(modePath) == token && pets.Kind == kind &&
                        pets.Has(PetAction.Idle) && pets.Has(PetAction.Wave) && pets.Has(PetAction.Jump),
                        $"Reopening {token} mode preserves custom images");
                }
                Reject(() => pets.Import(PetAction.Wave, new byte[] { 1, 2, 3 }), "Reject incomplete custom image");
                Check(Open().For(PetAction.Wave).Animation!.SequenceEqual(gif),
                    "Invalid replacement leaves the previous animation on disk");
                pets.Import(PetAction.Wave, png);
                pets = Open();
                Check(pets.Has(PetAction.Wave) && pets.For(PetAction.Wave).Animation == null,
                    "Replacing a GIF with a PNG does not resurrect the old GIF on restart");
                pets.Clear(PetAction.Wave);
                Check(!pets.Has(PetAction.Wave) && pets.For(PetAction.Wave).Animation!.SequenceEqual(gif) &&
                    pets.Has(PetAction.Jump), "Clearing one slot restores idle fallback without touching the others");
                pets.Clear(PetAction.Idle);
                pets = Open();
                Check(!pets.Has(PetAction.Idle) && pets.For(PetAction.Sleep).Frame == fallback &&
                    pets.Has(PetAction.Jump), "Clearing idle restores the default fallback but keeps action images");
            }
            finally
            {
                foreach (var file in Directory.GetFiles(folder)) File.Delete(file);
                Directory.Delete(folder);
            }
        }

        private static void PetImages()
        {
            GifComposition();
            // Make two solid 2 x 2 squares entirely in memory, using the same two-color palette.
            var palette = new BitmapPalette(new[] { Colors.CornflowerBlue, Colors.Coral });
            byte[] Encode(BitmapEncoder encoder, params byte[] colors)
            {
                using var stream = new MemoryStream();
                foreach (byte color in colors)
                {
                    var square = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Indexed8, palette,
                        new byte[] { color, color, color, color }, 2);
                    encoder.Frames.Add(BitmapFrame.Create(square));
                }
                encoder.Save(stream);
                return stream.ToArray();
            }

            var pngBytes = Encode(new PngBitmapEncoder(), 0);
            var png = PetImage.Decode(pngBytes);
            Check(png.Frame.Width > 0 && png.Animation == null, "PNG decodes as a still image");
            var data = Encode(new GifBitmapEncoder(), 0, 1);
            var gif = PetImage.Decode(data);
            Check(gif.Frame.Width > 0 && gif.Animation != null, "Animated GIF retains playback data");
            PetLibrary(pngBytes, data, png.Frame);

            byte[] Pixels(int index)
            {
                var frame = AnimatedPet.RenderFrame(gif.Animation!, index);
                var bgra = new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);
                var pixels = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
                bgra.CopyPixels(pixels, bgra.PixelWidth * 4, 0);
                return pixels;
            }
            var first = Pixels(0);
            var second = Pixels(1);
            Check(first.Length == second.Length && !first.SequenceEqual(second),
                "Rendered GIF frames contain different pixels");

            try { PetImage.Decode(data.Take(6).ToArray()); }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is FormatException ||
                ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException ||
                ex is System.Runtime.InteropServices.COMException)
            {
                Check(true, "Reject a truncated GIF header");
                return;
            }
            throw new Exception("Accepted an incomplete GIF");
        }

        private static void Click(ButtonBase button) =>
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));

        // Render the actual XAML tree without showing a window or pumping a live timer.
        private static void Render(Window window, string name)
        {
            if (window.IsVisible) throw new Exception("Expected an offscreen window");
            var root = (FrameworkElement)window.Content;
            var width = double.IsNaN(window.Width) ? double.PositiveInfinity : window.Width;
            var height = double.IsNaN(window.Height) ? double.PositiveInfinity : window.Height;
            root.Measure(new Size(width, height));
            if (double.IsInfinity(width)) width = root.DesiredSize.Width;
            if (double.IsInfinity(height)) height = root.DesiredSize.Height;
            root.Arrange(new Rect(0, 0, width, height));
            root.UpdateLayout();
            var image = new RenderTargetBitmap((int)Math.Ceiling(width), (int)Math.Ceiling(height),
                96, 96, PixelFormats.Pbgra32);
            image.Render(root);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(image));
            using var stream = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png"));
            png.Save(stream);
        }

        private static void Editor(string path)
        {
            var window = new MainWindow(path);
            try
            {
                Render(window, "Settings");
                Click(window.AddButton);
                Render(window, "Editor");
                window.TitleInput.Text = "喝水";
                Click(window.SaveButton);
                var saved = ReminderStore.Load(path);
                Check(saved.Count == 3 && saved.Any(x => x.Title == "喝水" && x.Enabled && !x.IsDaily && x.Minutes == 60),
                    "Editor adds an hourly reminder without replacing the defaults");
                Render(window, "Saved");
                Click(window.AddButton);
                window.TitleInput.Text = "开会";
                window.Daily.IsChecked = true;
                window.TimeInput.Text = "25:01";
                Click(window.SaveButton);
                Check(ReminderStore.Load(path).Count == 3 && window.Editor.Visibility == Visibility.Visible,
                    "Invalid daily time stays in editor and does not change saved data");
                window.TimeInput.Text = "8:25";
                Click(window.SaveButton);
                Check(ReminderStore.Load(path).Last().ScheduleText == "每天 08:25",
                    "Save custom daily time through the editor");
                Render(window, "FourItems");
                Check(window.ListScroll.ScrollableHeight > 0, "Additional reminders can be scrolled into view");
                var edit = FindVisual<Button>(window.Rows, b => b.ToolTip as string == "编辑提醒" &&
                    b.DataContext is ReminderItem item && item.RotateActivity);
                Click(edit ?? throw new Exception("No activity edit button"));
                window.TitleInput.Text = "到阳台走一走";
                Click(window.SaveButton);
                var edited = ReminderStore.Load(path).Single(item => item.Id == "activity");
                Check(edited.Title == "到阳台走一走" && !edited.RotateActivity,
                    "Editing the activity title replaces the rotation with the chosen message");
                Check(MainWindow.TryMinutes("23：46", true, out int min) && min == 1426 &&
                      MainWindow.TryMinutes("0:00", true, out min) && min == 0 &&
                      !MainWindow.TryMinutes("23:60", true, out _) &&
                      !MainWindow.TryMinutes("24:00", true, out _), "Chinese time input and boundaries");
                Check(MainWindow.TryMinutes("1", false, out min) && min == 1 &&
                      MainWindow.TryMinutes("1440", false, out min) && min == 1440 &&
                      !MainWindow.TryMinutes("0", false, out _) &&
                      !MainWindow.TryMinutes("1441", false, out _), "Custom intervals from 1 to 1440 minutes");
            }
            finally { window.Close(); }
        }

        private static void SizeSettings()
        {
            var settings = new PetSettings();
            try
            {
                var slider = settings.PetSizeSlider;
                Check(slider.Minimum == 50 && slider.Maximum == 200 && slider.Value == 100,
                    "Pet size starts at 100% with a 50% to 200% range");
                slider.Value = slider.Minimum;
                Render(settings, "PetSizeSmall");
                double small = settings.PetPreview.ActualWidth;
                var track = (Track)slider.Template.FindName("PART_Track", slider);
                double travel = track.ActualWidth - track.Thumb.ActualWidth;
                track.Thumb.RaiseEvent(new DragDeltaEventArgs(travel / 2, 0) { RoutedEvent = Thumb.DragDeltaEvent });
                Check(slider.Value == 125 && settings.SizeLabel.Text == "125%",
                    "Dragging the thumb to the middle selects and previews 125%");
                Pump(400);
                Check(PetImage.Local.SizePercent == 125, "Pausing a drag saves the size without closing settings");
                slider.Value = slider.Maximum;
                Render(settings, "PetSizeLarge");
                Check(small > 0 && settings.PetPreview.ActualWidth > small,
                    "Changing size updates the pet preview before closing settings");
            }
            finally { settings.Close(); }

            var reopened = new PetSettings();
            try
            {
                Check(reopened.PetSizeSlider.Value == 200, "Reopening settings restores the chosen size");
                Click(reopened.ResetPetSize);
                Check(reopened.PetSizeSlider.Value == 100, "Reset returns the slider to 100%");
            }
            finally { reopened.Close(); }
            Check(PetImage.Local.SizePercent == 100, "Reset saves the default desktop pet size");
        }

        private static void Notifications()
        {
            var settings = new PetSettings();
            try
            {
                Render(settings, "PetSettings");
                var tools = FindVisual<StackPanel>(settings.Motions, panel => panel.Name == "Tools")
                    ?? throw new Exception("Missing custom image controls");
                Check(settings.PikachuMode.IsChecked == true && PetImage.Kind == PetKind.Pikachu &&
                    tools.Visibility == Visibility.Collapsed, "Pet settings default to Pikachu with image controls hidden");
                settings.PandaMode.IsChecked = true;
                Render(settings, "PetSettingsPanda");
                Check(PetImage.Kind == PetKind.Panda && settings.PikachuMode.IsChecked == false &&
                    tools.Visibility == Visibility.Collapsed, "The panda remains available as a built-in pet");
                Click(settings.JumpPreview);
                settings.CatMode.IsChecked = true;
                Render(settings, "PetSettingsCat");
                Check(PetImage.Kind == PetKind.Cat && settings.PetPreview.Action == PetAction.Idle &&
                    tools.Visibility == Visibility.Collapsed, "Switching to the cat resets the preview to idle");
                settings.CustomMode.IsChecked = true;
                Render(settings, "PetSettingsCustom");
                Check(PetImage.Kind == PetKind.Custom && tools.Visibility == Visibility.Visible &&
                    settings.PetPreview.Source == PetImage.For(PetAction.Idle).Frame,
                    "Custom mode shows the user's image and import controls");
                settings.PikachuMode.IsChecked = true;
                Check(PetImage.Kind == PetKind.Pikachu && settings.CustomMode.IsChecked == false &&
                    tools.Visibility == Visibility.Collapsed, "Returning to Pikachu hides the custom controls");
            }
            finally { settings.Close(); }

            var bubble = new DesktopBubble(() => { }, () => { }, () => "测试");
            try
            {
                Render(bubble, "Bubble");
                Check(!bubble.ShowActivated && !bubble.ShowInTaskbar, "Floating icon does not take focus or occupy the taskbar");
                var actions = bubble.Orb.ContextMenu.Items.OfType<MenuItem>().Select(item => item.Tag).OfType<PetAction>();
                Check(new HashSet<PetAction>(actions).SetEquals(new[] { PetAction.Jump, PetAction.Wave, PetAction.Sleep }),
                    "Pet menu contains previews for jump, wave and sleep");
                var preview = new ActivityToast("起来走一走", "每 60 分钟", true, bubble);
                Render(preview, "Preview");
                var sign = preview.Presentation.Sign;
                Check(sign.TimeLabel.Text.Contains("每 60 分钟") && sign.TimeLabel.Text.Contains("预览"),
                    "The activity sign shows its interval and preview status with a hidden desktop pet");
                Check(preview.IsPreview && sign.Message.Text == "起来走一走" && !preview.ShowActivated,
                    "Preview shows the requested activity without taking focus");
                Click(sign.Later);
                Check(!preview.Snoozed, "Preview cannot request a real snooze");

                var toast = new ActivityToast("该休息了", "每天 23:00", false, bubble);
                Render(toast, "Reminder");
                Check(toast.Presentation.Sign.Message.Text == "该休息了" && !toast.ShowActivated &&
                    toast.Topmost, "The rest reminder has a large sign and does not steal focus");
                Click(toast.Presentation.Sign.Later);
                Check(!toast.IsPreview && toast.Snoozed, "Reminder snooze button requests a delay");
                var dismissed = new ActivityToast("喝水", "", false);
                Click(dismissed.Presentation.Sign.CloseSign);
                Check(!dismissed.Snoozed, "Closing a reminder does not request a delay");
            }
            finally { bubble.Close(); }
        }

        // Optional native-window test, without any desktop input injection or changes to the real list.
        private static int CountUpdates(DrawingImage image)
        {
            int updates = 0;
            var frame = new DispatcherFrame();
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(320) };
            void Updated(object? sender, EventArgs e) => ++updates;
            image.Changed += Updated;
            timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
            timer.Start();
            Dispatcher.PushFrame(frame);
            image.Changed -= Updated;
            return updates;
        }

        private static void ActivityPreviews(string path)
        {
            var activity = new ReminderItem { Id = "activity", Title = "起来活动", Minutes = 60, RotateActivity = true };
            int changes = 0;
            using (var session = new ReminderSession(() => ++changes, () => null))
            {
                ActivityToast ShowPreview(ReminderItem item)
                {
                    session.Preview(item);
                    var popup = Application.Current.Windows.OfType<ActivityToast>().Single();
                    popup.Opacity = 0;
                    return popup;
                }

                session.Sync(new List<ReminderItem> { activity });
                var due = session.NextDue(activity);
                ActivityToast? previous = null;
                foreach (var title in new[] { "起来站一站", "起来走一走", "伸个懒腰，放松一下", "起来站一站" })
                {
                    var popup = ShowPreview(activity);
                    var sign = popup.Presentation.Sign;
                    Check(previous?.IsVisible != true && popup.IsVisible && popup.IsPreview &&
                        sign.Message.Text == title && sign.TimeLabel.Text.Contains(activity.ScheduleText),
                        $"A single activity preview rotates to {title}");
                    previous = popup;
                }
                Click(previous!.Presentation.Sign.Later);
                Check(!previous.Snoozed && due.HasValue && session.NextDue(activity) == due && changes == 0,
                    "Replacing and dismissing activity previews never changes the real interval");
                var edited = ReminderStore.Load(path).Single(item => item.Id == activity.Id);
                session.Sync(new List<ReminderItem> { edited });
                var custom = ShowPreview(edited);
                Check(custom.Presentation.Sign.Message.Text == edited.Title,
                    "The renamed activity uses the edited title on its sign");
            }
            Check(!Application.Current.Windows.OfType<ActivityToast>().Any() && changes == 0,
                "Disposing the session closes its preview without scheduling reminders");
        }

        private static void WindowLifecycle(string path)
        {
            var window = new MainWindow(path)
            {
                ShowInTaskbar = false,
                ShowActivated = false,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = SystemParameters.VirtualScreenLeft - 1200,
                Top = SystemParameters.VirtualScreenTop,
                Opacity = 0
            };
            try
            {
                window.MinimizeToBubble();
                var bubble = Application.Current.Windows.OfType<DesktopBubble>().Single();
                Check(PetImage.Kind == PetKind.Pikachu && bubble.IsVisible && !window.IsVisible && bubble.Pet.Source != null,
                    "Background startup displays Pikachu and hides settings");
                bubble.Opacity = 0;
                var art = bubble.Pet.Source as DrawingImage ?? throw new Exception("Missing built-in pet drawing");
                Check(CountUpdates(art) > 0, "Live pet advances its actual drawing while visible");
                DockWindow(bubble);
                var menu = bubble.Orb.ContextMenu.Items.OfType<MenuItem>().ToList();
                foreach (var item in menu.Where(i => i.Tag is PetAction))
                {
                    item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                    Check(bubble.Pet.Action == (PetAction)item.Tag, $"Pet menu plays {item.Tag}");
                }
                var original = DesktopBubble.RestScreen(bubble, 1);
                var attached = new ActivityToast("喝水", "每 45 分钟", false, bubble) { Opacity = 0 };
                try
                {
                    attached.Show();
                    Pump(1150);
                    var sign = attached.Presentation.Sign;
                    Check(!bubble.Orb.IsVisible && sign.IsHitTestVisible && sign.Message.Text == "喝水",
                        "An undocked pet is replaced by one interactive water reminder");
                    Click(sign.Done);
                    Check(!attached.IsVisible && !attached.Snoozed && bubble.Orb.IsVisible &&
                        bubble.DockedEdge == PetEdge.None && DesktopBubble.RestScreen(bubble, 1) == original,
                        "Acknowledging water returns the undocked pet to the same position");
                }
                finally { if (attached.IsVisible) attached.Close(); }
                var restore = menu.Single(i => (string)i.Header == "打开桌面提醒");
                restore.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Check(window.IsVisible && !bubble.IsVisible, "Pet menu opens the settings window");
                Check(CountUpdates(art) == 0, "Hiding the pet stops its animation timer");
                window.UpdateLayout();
                var preview = FindVisual<Button>(window.Rows, b => b.Content as string == "预览");
                Click(preview ?? throw new Exception("No preview button"));
                var popup = Application.Current.Windows.OfType<ActivityToast>().Single();
                popup.Opacity = 0;
                Check(popup.IsVisible && popup.IsPreview && popup.Presentation.Sign.Message.Text == "该休息了",
                    "List preview uses the same rest sign");
                Click(popup.Presentation.Sign.CloseSign);
                window.MinimizeToBubble();
                Check(bubble.IsVisible && !window.IsVisible &&
                    Application.Current.Windows.OfType<DesktopBubble>().Count() == 1, "Minimize reuses the same pet");
                Check(bubble.Pet.Action == PetAction.Idle || bubble.Pet.Action == PetAction.Sleep,
                    "The hidden pet discarded the preview and now reflects actual idle time");
            }
            finally { window.Close(); }
            Check(!Application.Current.Windows.OfType<DesktopBubble>().Any(), "Exit closes the desktop pet");
        }

        private static T? FindVisual<T>(DependencyObject parent, Func<T, bool> match) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); ++i)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typed && match(typed)) return typed;
                var found = FindVisual(child, match);
                if (found != null) return found;
            }
            return null;
        }

        [STAThread]
        private static int Main(string[] args)
        {
            var temp = Path.Combine(Path.GetTempPath(), "RestReminder.Tests-" + Guid.NewGuid().ToString("N"));
            string storePath = temp + ".xml", editorPath = temp + "-editor.xml";
            try
            {
                Storage(storePath);
                Timing();
                Changes();
                PetActions();
                DockGeometry();
                RestTrajectory();
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                try
                {
                    // Never read a real user's chosen image into a test screenshot.
                    PetImage.Local = new PetImage.Library(temp, new DrawingImage());
                    PetImages();
                    PetArtTests.Run(args.Contains("--preview"));
                    Editor(editorPath);
                    SizeSettings();
                    Notifications();
                    RestControls();
                    if (args.Contains("--windows"))
                    {
                        ActivityPreviews(editorPath);
                        WindowLifecycle(editorPath);
                    }
                }
                finally { app.Shutdown(); }
                Console.WriteLine($"{passed} checks passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                File.Delete(storePath);
                File.Delete(editorPath);
                if (Directory.Exists(temp))
                {
                    File.Delete(Path.Combine(temp, "PetMode.txt"));
                    File.Delete(Path.Combine(temp, "PetPosition.txt"));
                    File.Delete(Path.Combine(temp, "PetSize.txt"));
                    Directory.Delete(temp);
                }
            }
        }
    }
}
