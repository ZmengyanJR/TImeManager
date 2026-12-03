﻿﻿﻿﻿﻿﻿﻿﻿﻿using System;
using System.Windows;
using TimeManager.Views;

namespace TimeManager
{
    /// <summary>
    /// 主窗口：承载 计时器 / 倒计时 两个页面，负责页面切换与悬浮模式
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly FloatingWindow _floating;
        private bool _floatPositioned;

        public MainWindow()
        {
            InitializeComponent();

            // 悬浮窗随主窗口创建，设置弹窗的透明度调节随时可用
            _floating = new FloatingWindow();
            _floating.ReturnRequested += ExitFloatMode;
            _floating.SettingsRequested += () => SettingsDialog.Open(_floating);

            // 右上角按钮：悬浮 / 设置 / 退出
            StopwatchPage.BackRequested += EnterFloatMode;
            CountdownPage.BackRequested += EnterFloatMode;
            StopwatchPage.SettingsRequested += () => SettingsDialog.Open(_floating);
            CountdownPage.SettingsRequested += () => SettingsDialog.Open(_floating);
            StopwatchPage.ExitRequested += ExitApplication;
            CountdownPage.ExitRequested += ExitApplication;
            StopwatchPage.InfoRequested += ShowAbout;
            CountdownPage.InfoRequested += ShowAbout;

            // 恢复上次退出时的状态（主题/音乐模式/音量已在 App.OnStartup 应用）
            AppState state = SettingsStore.Current;
            _floating.Opacity = Math.Clamp(state.OpacityPercent, 20, 100) / 100.0;
            StopwatchPage.RestoreState(new TimeSpan(state.StopwatchTicks), state.StopwatchRunning);
            CountdownPage.RestoreState(new TimeSpan(state.CountdownRemainingTicks), state.CountdownRunning);
            SpectrumService.SetEnabled(state.SpectrumEnabled);

            // 主题切换 / 频谱开关变化时也保存，异常退出后设置不丢
            ThemeManager.ThemeChanged += () => SettingsStore.Save(CollectState());
            SpectrumService.Changed += () => SettingsStore.Save(CollectState());

            // 启动优先显示悬浮条，不显示主面板
            EnterFloatMode();
        }

        // 关于弹窗：版本与应用信息
        private void ShowAbout()
        {
            string version = typeof(App).Assembly.GetName().Version?.ToString(3) ?? "1.0.0";
            //string message =
            //    "应用名称：时间管理器 (TIMER)\n" +
            //    $"版本：{version}\n" +
            //    $"运行环境：.NET {Environment.Version} · WPF\n" +
            //    $"操作系统：{Environment.OSVersion.VersionString}";
            string message = "采桑子・重阳\r\n\r\n毛泽东\r\n\r\n人生易老天难老，岁岁重阳。\r\n今又重阳，战地黄花分外香。\r\n\r\n一年一度秋风劲，不似春光。\r\n胜似春光，寥廓江天万里霜。";
            ThemeDialog.Show("关于", message);
        }

        // 收集当前状态快照
        private AppState CollectState()
        {
            return new AppState
            {
                IsNight = ThemeManager.IsNight,
                PlayModeIndex = (int)MusicService.Mode,
                MusicFolder = MusicService.MusicFolder,
                Volume = MusicService.Volume,
                OpacityPercent = (int)Math.Round(_floating.Opacity * 100),
                SpectrumEnabled = SpectrumService.IsEnabled,
                StopwatchTicks = StopwatchPage.CurrentElapsed.Ticks,
                StopwatchRunning = StopwatchPage.IsCounting,
                CountdownRemainingTicks = CountdownPage.IsCounting ? CountdownPage.CurrentRemaining.Ticks : 0,
                CountdownRunning = CountdownPage.IsActivelyRunning,
            };
        }

        // 右上角退出按钮：关闭主窗口结束应用
        private void ExitApplication()
        {
            Close();
        }

        // 无边框窗口：按住任意空白处可拖动
        private void Window_MouseLeftButtonDown(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // 鼠标状态异常时忽略
            }
        }

        // 侧边箭头：在 计时器 / 倒计时 两个页面间切换
        private void SwitchButton_Click(object sender, RoutedEventArgs e)
        {
            bool showCountdown = StopwatchPage.Visibility == Visibility.Visible;
            StopwatchPage.Visibility = showCountdown ? Visibility.Collapsed : Visibility.Visible;
            CountdownPage.Visibility = showCountdown ? Visibility.Visible : Visibility.Collapsed;
            SwitchButton.Content = showCountdown ? "‹" : "›";
            SwitchButton.HorizontalAlignment = showCountdown ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            SwitchButton.Margin = showCountdown ? new Thickness(4, 0, 0, 0) : new Thickness(0, 0, 4, 0);
        }

        // 进入悬浮模式：主窗口隐藏，显示置顶悬浮计时条
        private void EnterFloatMode()
        {
            // 绑定两个页面：悬浮条根据运行状态自动显示 秒表/倒计时/双行/系统时间
            _floating.Attach(StopwatchPage, CountdownPage);

            // 首次显示时放到屏幕工作区右下角，之后保留用户拖动后的位置
            if (!_floatPositioned)
            {
                Rect workArea = SystemParameters.WorkArea;
                _floating.Left = workArea.Right - _floating.Width - 20;
                _floating.Top = workArea.Bottom - _floating.Height - 20;
                _floatPositioned = true;
            }

            _floating.Show();
            _floating.StartTimer();
            Hide();
        }

        // 从悬浮模式返回主页面
        private void ExitFloatMode()
        {
            _floating.StopTimer();
            _floating.Hide();
            Show();
            Activate();
        }

        // 关闭主窗口时结束整个应用（悬浮窗可能仍处于隐藏状态），并保存当前状态
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            SettingsStore.Save(CollectState());   // 先保存（频谱仍为开启态）
            MusicService.Shutdown();
            SpectrumService.Shutdown();
            Application.Current.Shutdown();
        }
    }
}
