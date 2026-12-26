using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace RestReminder
{
    public partial class PetSettings : Window
    {
        private readonly DispatcherTimer returnToIdle = new DispatcherTimer();
        private readonly DispatcherTimer saveSizeDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        private readonly Dictionary<RadioButton, PetKind> modes;
        private readonly Motion[] motions =
        {
            new Motion(PetAction.Idle, "待机", "偶尔眨眨眼"),
            new Motion(PetAction.Jump, "跳跃", "单击桌面宠物"),
            new Motion(PetAction.Wave, "挥手", "右键菜单可预览"),
            new Motion(PetAction.Sleep, "睡觉", "键鼠空闲 5 分钟")
        };

        public PetSettings()
        {
            InitializeComponent();
            MaxHeight = SystemParameters.WorkArea.Height;
            PetSizeSlider.Minimum = PetSize.Minimum;
            PetSizeSlider.Maximum = PetSize.Maximum;
            PetSizeSlider.Value = PetImage.Local.SizePercent;
            PreviewStage.Width = PreviewStage.Height = PetSize.Side(PetSize.Maximum);
            UpdateSizePreview();
            PetSizeSlider.ValueChanged += (_, _) =>
            {
                UpdateSizePreview();
                saveSizeDelay.Stop();
                saveSizeDelay.Start();
            };
            saveSizeDelay.Tick += (_, _) => SaveSize();
            Closing += (_, _) => SaveSize();
            modes = new()
            {
                [PikachuMode] = PetKind.Pikachu,
                [PandaMode] = PetKind.Panda,
                [CatMode] = PetKind.Cat,
                [CustomMode] = PetKind.Custom
            };
            Motions.ItemsSource = motions;
            returnToIdle.Tick += (_, _) => Play(PetAction.Idle);
            Refresh(PetAction.Idle);
        }

        private void UpdateSizePreview()
        {
            int percent = (int)Math.Round(PetSizeSlider.Value);
            SizeLabel.Text = $"{percent}%";
            double side = PetSize.Side(percent);
            PetPreview.Width = PetPreview.Height = side;
            PetShadow.Width = side * .82;
            PetShadow.Height = side * .08;
        }

        private void ResetSize(object sender, RoutedEventArgs e) => PetSizeSlider.Value = PetSize.Default;

        private void SaveSize()
        {
            saveSizeDelay.Stop();
            try { PetImage.Local.SaveSize((int)Math.Round(PetSizeSlider.Value)); }
            catch (InvalidOperationException ex)
            {
                PetSizeSlider.Value = PetImage.Local.SizePercent;
                saveSizeDelay.Stop();
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void OnClosed(object? sender, EventArgs e)
        {
            saveSizeDelay.Stop();
            returnToIdle.Stop();
        }

        private void DragHeader(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragMove();
        }

        private void Refresh(PetAction action)
        {
            var kind = PetImage.Kind;
            foreach (var mode in modes)
                mode.Key.IsChecked = mode.Value == kind;
            Hint.Text = kind == PetKind.Custom ? "GIF / PNG · 未设置的动作使用待机图" : "点击下方动作播放";
            Play(action);
        }

        private void Play(PetAction action)
        {
            returnToIdle.Stop();
            PetPreview.Play(action, restart: true);
            foreach (var motion in motions)
            {
                motion.Update(action);
                if (motion.Playing) PreviewState.Text = motion.Name;
            }
            if (action == PetAction.Jump || action == PetAction.Wave)
            {
                returnToIdle.Interval = TimeSpan.FromMilliseconds(action == PetAction.Jump ? 1150 : 3000);
                returnToIdle.Start();
            }
        }

        private void Jump(object sender, RoutedEventArgs e) => Play(PetAction.Jump);
        private static Motion Row(object sender) => (Motion)((FrameworkElement)sender).DataContext;
        private void PreviewAction(object sender, RoutedEventArgs e) => Play(Row(sender).Action);

        private void ChangeMode(object sender, RoutedEventArgs e)
        {
            var kind = modes[(RadioButton)sender];
            if (PetImage.Kind != kind)
                Apply(() => PetImage.SelectKind(kind), PetAction.Idle);
        }

        private void ImportImage(object sender, RoutedEventArgs e)
        {
            var action = Row(sender).Action;
            Apply(() => PetImage.Choose(this, action), action);
        }

        private void ClearImage(object sender, RoutedEventArgs e)
        {
            var motion = Row(sender);
            if (!motion.HasImage) return;
            if (MessageBox.Show(this, $"清除「{motion.Name}」的自定义图片？原始文件会保留。", Title,
                MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK)
                Apply(() => PetImage.Clear(motion.Action), motion.Action);
        }

        private void Apply(Action change, PetAction action)
        {
            returnToIdle.Stop();
            try { change(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, Title, MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            Refresh(action);
        }

        private sealed class Motion : INotifyPropertyChanged
        {
            private readonly string trigger;

            public Motion(PetAction action, string name, string trigger)
            {
                Action = action;
                Name = name;
                this.trigger = trigger;
            }

            public PetAction Action { get; }
            public string Name { get; }
            public bool Playing { get; private set; }
            public bool Custom => PetImage.Kind == PetKind.Custom;
            public bool HasImage => Custom && PetImage.Has(Action);
            public string Trigger => Custom && Action == PetAction.Idle ? "平时显示" :
                Custom && Action == PetAction.Wave ? "举牌时显示" : trigger;
            public string ImportText => HasImage ? "更换" : "导入";
            public string PreviewLabel => "预览" + Name;
            public string ImportLabel => ImportText + Name + "图片";
            public string ClearLabel => "清除" + Name + "图片";
            public event PropertyChangedEventHandler? PropertyChanged;

            public void Update(PetAction action)
            {
                Playing = Action == action;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
            }
        }
    }
}
