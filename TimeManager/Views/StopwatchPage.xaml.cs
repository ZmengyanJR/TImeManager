using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace TimeManager.Views
{
    /// <summary>
    /// 计时器（秒表）页：走时、开始/停止、计次、复位
    /// </summary>
    public partial class StopwatchPage : UserControl
    {
        private static readonly FontFamily MonoFont = new FontFamily("Consolas");

        // 从应用资源取当前主题画刷，保证日/夜间切换后取到新配色
        private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

        private readonly System.Diagnostics.Stopwatch _stopwatch = new System.Diagnostics.Stopwatch();
        private readonly DispatcherTimer _uiTimer;
        private TimeSpan _offset = TimeSpan.Zero;   // 恢复历史计时：叠加在秒表读数上的偏移
        private TimeSpan _lastLapTime = TimeSpan.Zero;
        private int _lapCount;

        /// <summary>请求进入悬浮模式（右上角悬浮按钮触发）</summary>
        public event Action? BackRequested;

        /// <summary>请求打开设置（右上角设置按钮触发）</summary>
        public event Action? SettingsRequested;

        /// <summary>请求退出应用（右上角退出按钮触发）</summary>
        public event Action? ExitRequested;

        /// <summary>请求显示应用信息（关于）</summary>
        public event Action? InfoRequested;

        /// <summary>当前累计计时，供悬浮窗读取</summary>
        public TimeSpan CurrentElapsed => _offset + _stopwatch.Elapsed;

        /// <summary>秒表是否正在走时</summary>
        public bool IsCounting => _stopwatch.IsRunning;

        /// <summary>是否有进行中的秒表会话（含暂停中），悬浮窗据此保持显示</summary>
        public bool HasSession => IsCounting || CurrentElapsed > TimeSpan.Zero;

        public StopwatchPage()
        {
            InitializeComponent();
            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
            _uiTimer.Tick += UiTimer_Tick;
            ThemeManager.ThemeChanged += RefreshTheme;
        }

        // 主题切换后刷新代码中设置的画刷（按钮颜色、计次行文字颜色）
        public void RefreshTheme()
        {
            StartStopButton.Foreground = _stopwatch.IsRunning ? Res("DangerRedBrush") : Res("AccentGreenBrush");
            foreach (Grid row in LapList.Children)
            {
                if (row.Children[0] is TextBlock number) number.Foreground = Res("TextDimBrush");
                if (row.Children[1] is TextBlock split) split.Foreground = Res("TextDimBrush");
                if (row.Children[2] is TextBlock total) total.Foreground = Res("TextSecondaryBrush");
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

        // 启动恢复：载入上次退出时的计时；退出时正在走时则继续走
        public void RestoreState(TimeSpan elapsed, bool running)
        {
            if (elapsed <= TimeSpan.Zero)
            {
                return;
            }
            _offset = elapsed;
            UpdateDisplay(elapsed);
            if (running && elapsed < TimeSpan.FromDays(15))
            {
                _stopwatch.Start();
                _uiTimer.Start();
                StartStopButton.Content = "停止";
                StartStopButton.Foreground = Res("DangerRedBrush");
                LapResetButton.Content = "计次";
                LapResetButton.IsEnabled = true;
            }
        }

        // 供悬浮窗控制：暂停/继续、结束清零、重新开始
        public void ToggleRunning() => StartStopButton_Click(StartStopButton, new RoutedEventArgs());

        public void EndTimer()
        {
            if (_stopwatch.IsRunning) ToggleRunning();
            LapResetButton_Click(LapResetButton, new RoutedEventArgs());
        }

        public void RestartTimer()
        {
            EndTimer();
            ToggleRunning();
        }

        // 开始 / 停止
        private void StartStopButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stopwatch.IsRunning)
            {
                _stopwatch.Stop();
                _uiTimer.Stop();
                StartStopButton.Content = "开始";
                StartStopButton.Foreground = Res("AccentGreenBrush");
                LapResetButton.Content = "复位";
            }
            else
            {
                _stopwatch.Start();
                _uiTimer.Start();
                StartStopButton.Content = "停止";
                StartStopButton.Foreground = Res("DangerRedBrush");
                LapResetButton.Content = "计次";
                LapResetButton.IsEnabled = true;
            }
        }

        // 计次（运行中） / 复位（停止后）
        private void LapResetButton_Click(object sender, RoutedEventArgs e)
        {
            if (_stopwatch.IsRunning)
            {
                TimeSpan total = CurrentElapsed;
                TimeSpan split = total - _lastLapTime;
                _lastLapTime = total;
                _lapCount++;
                LapList.Children.Insert(0, CreateLapRow(_lapCount, split, total));
            }
            else
            {
                _stopwatch.Reset();
                _offset = TimeSpan.Zero;
                UpdateDisplay(TimeSpan.Zero);
                LapList.Children.Clear();
                _lapCount = 0;
                _lastLapTime = TimeSpan.Zero;
                LapResetButton.Content = "计次";
                LapResetButton.IsEnabled = false;
            }
        }

        private void UiTimer_Tick(object? sender, EventArgs e)
        {
            TimeSpan elapsed = CurrentElapsed;
            // 达到 15 天上限自动暂停
            if (elapsed.TotalDays >= 15)
            {
                elapsed = TimeSpan.FromDays(15);
                _stopwatch.Stop();
                _uiTimer.Stop();
                StartStopButton.Content = "开始";
                StartStopButton.Foreground = Res("AccentGreenBrush");
                LapResetButton.Content = "复位";
            }
            UpdateDisplay(elapsed);
        }

        // 同步更新天数框与时分秒显示（小时归零，由天数承载）
        private void UpdateDisplay(TimeSpan t)
        {
            DaysText.Text = ((int)t.TotalDays).ToString("00") + "天";
            StopwatchText.Text = t.ToString(@"hh\:mm\:ss\.f");
        }

        // 计次列表时间格式：天数 > 0 时才带天数前缀，避免三列文字互相遮挡
        private static string FormatTime(TimeSpan t)
        {
            int days = (int)t.TotalDays;
            return (days > 0 ? days + "天 " : "") + t.ToString(@"hh\:mm\:ss\.f");
        }

        // 生成一行计次记录：计次编号 | 分段时间 | 计次时刻总时间
        private static Grid CreateLapRow(int number, TimeSpan split, TimeSpan total)
        {
            Grid row = new Grid { Margin = new Thickness(4, 7, 4, 7) };
            row.Children.Add(new TextBlock
            {
                Text = "计次 " + number,
                Foreground = Res("TextDimBrush"),
                FontSize = 13
            });
            row.Children.Add(new TextBlock
            {
                Text = FormatTime(split),
                Foreground = Res("TextDimBrush"),
                FontSize = 13,
                FontFamily = MonoFont,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            row.Children.Add(new TextBlock
            {
                Text = FormatTime(total),
                Foreground = Res("TextSecondaryBrush"),
                FontSize = 13,
                FontFamily = MonoFont,
                HorizontalAlignment = HorizontalAlignment.Right
            });
            return row;
        }
    }
}
