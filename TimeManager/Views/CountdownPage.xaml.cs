using System;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace TimeManager.Views
{
    /// <summary>
    /// 倒计时页：滚轮选择时分秒，开始/暂停/继续/取消，结束提示
    /// </summary>
    public partial class CountdownPage : UserControl
    {
        // 从应用资源取当前主题画刷，保证日/夜间切换后取到新配色
        private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

        private readonly DispatcherTimer _uiTimer;
        private readonly System.Diagnostics.Stopwatch _stopwatch = new System.Diagnostics.Stopwatch();
        private TimeSpan _total = TimeSpan.Zero;

        /// <summary>请求进入悬浮模式（右上角悬浮按钮触发）</summary>
        public event Action? BackRequested;

        /// <summary>请求打开设置（右上角设置按钮触发）</summary>
        public event Action? SettingsRequested;

        /// <summary>请求退出应用（右上角退出按钮触发）</summary>
        public event Action? ExitRequested;

        /// <summary>请求显示应用信息（关于）</summary>
        public event Action? InfoRequested;

        /// <summary>当前剩余时间，供悬浮窗读取；选择状态返回已选时长</summary>
        public TimeSpan CurrentRemaining
        {
            get
            {
                if (PickerPanel.Visibility == Visibility.Visible)
                {
                    return GetPickedTime();
                }
                TimeSpan remaining = _total - _stopwatch.Elapsed;
                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }
        }

        /// <summary>倒计时进行中（运行或暂停，未取消/未结束）</summary>
        public bool IsCounting => PickerPanel.Visibility != Visibility.Visible;

        /// <summary>是否正在倒数（暂停中为 false）</summary>
        public bool IsActivelyRunning => PickerPanel.Visibility != Visibility.Visible && _stopwatch.IsRunning;

        // 启动恢复：载入上次退出时的剩余时间；退出时正在倒数则继续倒数
        public void RestoreState(TimeSpan remaining, bool running)
        {
            if (remaining <= TimeSpan.Zero)
            {
                return;
            }
            _total = remaining;
            _stopwatch.Reset();
            PickerPanel.Visibility = Visibility.Collapsed;
            RunningPanel.Visibility = Visibility.Visible;
            CancelButton.IsEnabled = true;
            RemainingText.Text = FormatTime(remaining);
            if (running)
            {
                _stopwatch.Start();
                _uiTimer.Start();
                StartPauseButton.Content = "暂停";
                StartPauseButton.Foreground = Res("PauseOrangeBrush");
            }
            else
            {
                StartPauseButton.Content = "继续";
                StartPauseButton.Foreground = Res("AccentGreenBrush");
            }
        }

        public CountdownPage()
        {
            InitializeComponent();
            FillWheel(HourWheel, 240);
            FillWheel(MinuteWheel, 60);
            FillWheel(SecondWheel, 60);
            MinuteWheel.SelectedIndex = 5; // 默认 5 分钟，便于演示

            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _uiTimer.Tick += UiTimer_Tick;
            ThemeManager.ThemeChanged += RefreshTheme;
        }

        // 主题切换后刷新代码中设置的画刷（按钮颜色随状态更新）
        public void RefreshTheme()
        {
            if (PickerPanel.Visibility == Visibility.Visible)
            {
                StartPauseButton.Foreground = Res("AccentGreenBrush");
            }
            else
            {
                StartPauseButton.Foreground = _stopwatch.IsRunning ? Res("PauseOrangeBrush") : Res("AccentGreenBrush");
            }
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            BackRequested?.Invoke();
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            SettingsRequested?.Invoke();
        }

        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            ExitRequested?.Invoke();
        }

        // 关于
        private void InfoButton_Click(object sender, RoutedEventArgs e)
        {
            InfoRequested?.Invoke();
        }

        // 填充滚轮数字 00 ~ count-1
        private static void FillWheel(ListBox wheel, int count)
        {
            for (int i = 0; i < 25; i++)
            {
                wheel.Items.Add(i.ToString("00"));
            }
            for (int i = 36; i <= count; i=i+12)
            {
                wheel.Items.Add(i.ToString("00"));
            }
            wheel.SelectedIndex = 0;
        }

        // 选中项滚动到可见区域
        private void Wheel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ListBox wheel = (ListBox)sender;
            if (wheel.SelectedItem != null)
            {
                wheel.ScrollIntoView(wheel.SelectedItem);
            }
        }

        // 供悬浮窗控制：暂停/继续、结束（回到选择）、重新开始（恢复本次设置的时长）
        public void TogglePause()
        {
            if (IsCounting) StartPauseButton_Click(StartPauseButton, new RoutedEventArgs());
        }

        public void EndTimer() => ResetToPicker();

        public void RestartTimer()
        {
            if (_total <= TimeSpan.Zero) return;
            _stopwatch.Restart();
            _uiTimer.Start();
            PickerPanel.Visibility = Visibility.Collapsed;
            RunningPanel.Visibility = Visibility.Visible;
            RemainingText.Text = FormatTime(_total);
            StartPauseButton.Content = "暂停";
            StartPauseButton.Foreground = Res("PauseOrangeBrush");
            CancelButton.IsEnabled = true;
        }

        // 开始 / 暂停 / 继续
        private void StartPauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_stopwatch.IsRunning && PickerPanel.Visibility == Visibility.Visible)
            {
                // 选择状态 → 开始
                TimeSpan total = GetPickedTime();
                if (total <= TimeSpan.Zero)
                {
                    ThemeDialog.Show("倒计时", "请先选择倒计时时长");
                    return;
                }
                _total = total;
                _stopwatch.Restart();
                _uiTimer.Start();
                PickerPanel.Visibility = Visibility.Collapsed;
                RunningPanel.Visibility = Visibility.Visible;
                RemainingText.Text = FormatTime(_total);
                StartPauseButton.Content = "暂停";
                StartPauseButton.Foreground = Res("PauseOrangeBrush");
                CancelButton.IsEnabled = true;
            }
            else if (_stopwatch.IsRunning)
            {
                // 运行中 → 暂停
                _stopwatch.Stop();
                StartPauseButton.Content = "继续";
                StartPauseButton.Foreground = Res("AccentGreenBrush");
            }
            else
            {
                // 暂停中 → 继续
                _stopwatch.Start();
                StartPauseButton.Content = "暂停";
                StartPauseButton.Foreground = Res("PauseOrangeBrush");
            }
        }

        // 取消：回到选择状态
        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            ResetToPicker();
        }

        private void UiTimer_Tick(object? sender, EventArgs e)
        {
            TimeSpan remaining = _total - _stopwatch.Elapsed;
            if (remaining <= TimeSpan.Zero)
            {
                ResetToPicker();
                SystemSounds.Beep.Play();
                ThemeDialog.Show("倒计时", "时间到！");
                return;
            }
            RemainingText.Text = FormatTime(remaining);
        }

        // 复位到时间选择状态
        private void ResetToPicker()
        {
            _stopwatch.Reset();
            _uiTimer.Stop();
            RunningPanel.Visibility = Visibility.Collapsed;
            PickerPanel.Visibility = Visibility.Visible;
            StartPauseButton.Content = "开始";
            StartPauseButton.Foreground = Res("AccentGreenBrush");
            CancelButton.IsEnabled = false;
        }

        private TimeSpan GetPickedTime()
        {
            return new TimeSpan(int.Parse(HourWheel.SelectedItem.ToString()), MinuteWheel.SelectedIndex, SecondWheel.SelectedIndex);
        }

        // 总小时数用 TotalHours 拼接，避免 hh 超过 24 小时后回零丢失
        private static string FormatTime(TimeSpan t)
        {
            int hours = (int)t.TotalHours;
            return hours.ToString("00") + t.ToString(@"\:mm\:ss");
        }
    }
}
