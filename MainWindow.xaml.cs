using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RestReminder
{
    public partial class MainWindow : Window
    {
        private readonly string? configPath;
        private readonly ReminderSession session;
        private List<ReminderItem> items;
        private ReminderItem? editing;
        private DesktopBubble? bubble;
        private string tooltip = "";

        internal MainWindow(string? configPath = null)
        {
            this.configPath = configPath;
            items = ReminderStore.Load(configPath);
            InitializeComponent();
            Pet.Source = PetImage.Current;
            session = new ReminderSession(UpdateNext, () => bubble);
            try { Startup.IsChecked = Schedule.IsEnabled(); }
            catch (InvalidOperationException ex)
            {
                Startup.IsEnabled = false;
                Startup.ToolTip = ex.Message;
            }
            Refresh();
        }

        private void Refresh()
        {
            Rows.ItemsSource = items;
            Empty.Visibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            session.Sync(items);
            UpdateNext();
        }

        private void UpdateNext()
        {
            var next = items.Where(x => x.Enabled).OrderBy(session.NextDue).FirstOrDefault();
            var due = next == null ? null : session.NextDue(next);
            NextLabel.Text = next == null ? "暂无待办提醒" : $"下次提醒 · {next.Title}";
            NextTime.Text = due?.ToString("HH:mm") ?? "--:--";
            tooltip = due == null ? "暂无待办提醒" : $"下一条 · {due:MM/dd HH:mm}  {next!.Title}";
            NextLabel.ToolTip = tooltip;
        }

        internal void MinimizeToBubble()
        {
            bubble ??= new DesktopBubble(RestoreSettings, Close, () => tooltip);
            bubble.Show();
            Hide();
        }

        internal void RestoreSettings()
        {
            bubble?.Hide();
            Show();
            WindowState = WindowState.Normal;
            Activate();
        }

        private void Minimize(object sender, RoutedEventArgs e) => MinimizeToBubble();

        private void ChangePicture(object sender, RoutedEventArgs e)
        {
            var menu = new ContextMenu { PlacementTarget = (Button)sender };
            var select = new MenuItem { Header = "选择 PNG 图片…" };
            var reset = new MenuItem { Header = "恢复默认宠物" };
            select.Click += (_, _) => SetPicture(() => PetImage.Choose(this));
            reset.Click += (_, _) =>
            {
                if (MessageBox.Show(this, "恢复默认宠物会移除本应用保存的自定义图片副本。继续吗？", Title,
                    MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK)
                    SetPicture(PetImage.Reset);
            };
            menu.Items.Add(select);
            menu.Items.Add(reset);
            menu.IsOpen = true;
        }

        private void SetPicture(Action update)
        {
            try
            {
                update();
                Pet.Source = PetImage.Current;
            }
            catch (Exception ex) { Warn(ex); }
        }

        private void ToggleStartup(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Startup.IsChecked == true) Schedule.Enable();
                else Schedule.Disable();
            }
            catch (Exception ex)
            {
                Startup.IsChecked = !Startup.IsChecked;
                Warn(ex);
            }
        }

        private static ReminderItem Item(object sender) => (ReminderItem)((FrameworkElement)sender).DataContext;
        private void Preview(object sender, RoutedEventArgs e) => session.Preview(Item(sender));
        private void Add(object sender, RoutedEventArgs e) => OpenEditor(null);
        private void Edit(object sender, RoutedEventArgs e) => OpenEditor(Item(sender));
        private void Cancel(object sender, RoutedEventArgs e) => ShowList();

        private void OpenEditor(ReminderItem? item)
        {
            editing = item;
            EditTitle.Text = item == null ? "添加提醒" : "编辑提醒";
            DeleteButton.Visibility = item == null ? Visibility.Collapsed : Visibility.Visible;
            Home.Visibility = Visibility.Collapsed;
            Editor.Visibility = Visibility.Visible;
            TitleInput.Text = item?.Title ?? "";
            if (item?.IsDaily == true) Daily.IsChecked = true;
            else Interval.IsChecked = true;
            SetTimeField();
            TitleInput.Focus();
            TitleInput.SelectAll();
        }

        private void ShowList()
        {
            Editor.Visibility = Visibility.Collapsed;
            Home.Visibility = Visibility.Visible;
            editing = null;
        }

        private void ModeChanged(object sender, RoutedEventArgs e) => SetTimeField();

        private void SetTimeField()
        {
            bool daily = Daily.IsChecked == true;
            int minutes = editing != null && editing.IsDaily == daily ? editing.Minutes : daily ? 23 * 60 : 60;
            TimeCaption.Text = daily ? "每天" : "每隔";
            TimeInput.Text = daily ? $"{minutes / 60:00}:{minutes % 60:00}" : minutes.ToString();
            TimeUnit.Text = daily ? "提醒我（24 小时制）" : "分钟提醒我";
            Hint.Foreground = Brushes.LightSteelBlue;
            Hint.Text = editing?.RotateActivity == true
                ? "保留原名称时，会轮流提醒站立、走动和伸展。"
                : daily ? "到点显示提醒气泡，不会改变电脑电源状态。" : "可以设置 1 到 1440 分钟，例如每 45 分钟喝水。";
        }

        private void Error(string message)
        {
            Hint.Text = message;
            Hint.Foreground = Brushes.LightSalmon;
        }

        internal static bool TryMinutes(string text, bool daily, out int minutes)
        {
            if (!daily)
                return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out minutes)
                    && minutes >= 1 && minutes <= 1440;
            bool parsed = DateTime.TryParseExact(text.Trim().Replace('：', ':'), new[] { "H:mm", "HH:mm" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var time);
            minutes = time.Hour * 60 + time.Minute;
            return parsed;
        }

        private void Save(object sender, RoutedEventArgs e)
        {
            string title = TitleInput.Text.Trim();
            if (title.Length == 0)
            {
                Error("请写下要提醒的事项。");
                return;
            }
            bool daily = Daily.IsChecked == true;
            if (!TryMinutes(TimeInput.Text, daily, out int minutes))
            {
                Error(daily ? "请输入 00:00 到 23:59 的时间，例如 21:30。" : "请输入 1 到 1440 之间的整数。");
                return;
            }
            var value = new ReminderItem { Title = title, IsDaily = daily, Minutes = minutes };
            if (editing != null)
            {
                value.Id = editing.Id;
                value.Enabled = editing.Enabled;
                value.RotateActivity = editing.RotateActivity && title == editing.Title;
            }
            if (Commit(editing, value))
            {
                bool added = editing == null;
                ShowList();
                if (added) ListScroll.ScrollToEnd();
            }
        }

        private void Toggle(object sender, RoutedEventArgs e)
        {
            var item = Item(sender);
            var value = new ReminderItem
            {
                Id = item.Id, Title = item.Title, Minutes = item.Minutes, IsDaily = item.IsDaily,
                RotateActivity = item.RotateActivity, Enabled = !item.Enabled
            };
            if (!Commit(item, value)) Rows.Items.Refresh();
        }

        private void Delete(object sender, RoutedEventArgs e)
        {
            if (editing != null && MessageBox.Show(this, $"删除提醒「{editing.Title}」？", Title,
                MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK &&
                Commit(editing, null)) ShowList();
        }

        private bool Commit(ReminderItem? previous, ReminderItem? value)
        {
            var updated = new List<ReminderItem>(items);
            if (previous == null) updated.Add(value!);
            else if (value == null) updated.Remove(previous);
            else updated[updated.IndexOf(previous)] = value;
            try { ReminderStore.Save(updated, configPath); }
            catch (Exception ex)
            {
                Warn(ex);
                return false;
            }
            items = updated;
            Refresh();
            return true;
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            session.Dispose();
            bubble?.Close();
        }

        private void DragHeader(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                if (Editor.Visibility == Visibility.Visible) ShowList();
                else MinimizeToBubble();
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Editor.Visibility == Visibility.Visible && e.OriginalSource is TextBox)
            {
                Save(sender, e);
                e.Handled = true;
            }
        }

        private void Warn(Exception ex) =>
            MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
