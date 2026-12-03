using System;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;

namespace TimeManager.Views
{
    /// <summary>
    /// 悬浮计时条：置顶显示计时状态；鼠标悬浮向上弹出菜单（拖动时不弹出）；可拖动
    /// 显示规则：双计时进行中 → 两行并排；单计时 → 单行；都没有 → 系统当前时间
    /// </summary>
    public partial class FloatingWindow : Window
    {
        private const double SingleRowHeight = 54;

        private StopwatchPage? _stopwatchPage;
        private CountdownPage? _countdownPage;
        private readonly DispatcherTimer _uiTimer;
        private readonly DispatcherTimer _closeTimer;
        private bool _suppressPopup; // 拖动期间不弹出菜单
        private bool _allowClose;    // 退出应用时允许直接关闭悬浮窗
        private const string PauseGlyph = "\xE769";
        private const string PlayGlyph = "\xE768";

        public event Action? ReturnRequested;
        public event Action? SettingsRequested;

        public FloatingWindow()
        {
            InitializeComponent();
            SpectrumService.Changed += () => Dispatcher.Invoke(RefreshTime);
            _uiTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _uiTimer.Tick += (_, _) => RefreshTime();
            _closeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };
            _closeTimer.Tick += CloseTimer_Tick;
        }

        // 绑定两个计时页面，根据运行状态自动决定显示内容
        public void Attach(StopwatchPage stopwatchPage, CountdownPage countdownPage)
        {
            _stopwatchPage = stopwatchPage;
            _countdownPage = countdownPage;
            RefreshTime();
        }

        public void StartTimer() => _uiTimer.Start();

        public void StopTimer()
        {
            _uiTimer.Stop();
            _closeTimer.Stop();
            MenuPopup.IsOpen = false;
        }

        // 按运行状态刷新显示：双计时两行并排，单计时单行，空闲显示系统时间
        private void RefreshTime()
        {
            // 第一行固定为当前时间（样式不变）；计时行在其下方增减
            Chip1Text.Text = "现在";
            Time1.Text = DateTime.Now.ToString(@"HH\:mm\:ss");
            DateText.Text = DateTime.Now.ToString("MM-dd ddd");

            // 页面尚未 Attach（如初始化阶段频谱开关事件先触发 RefreshTime）时跳过，避免空引用
            if (_stopwatchPage == null || _countdownPage == null) return;

            bool sw = _stopwatchPage.HasSession;
            bool cd = _countdownPage.IsCounting;

            // 第二行：秒表（含暂停中）
            Row2.Visibility = sw ? Visibility.Visible : Visibility.Collapsed;
            if (sw)
            {
                Chip2Text.Text = DaysText(_stopwatchPage.CurrentElapsed);
                Time2.Text = _stopwatchPage.CurrentElapsed.ToString(@"hh\:mm\:ss\.f");
                Btn2Pause.Content = _stopwatchPage.IsCounting ? PauseGlyph : PlayGlyph;
            }

            // 第三行：倒计时
            Row3.Visibility = cd ? Visibility.Visible : Visibility.Collapsed;
            if (cd)
            {
                Chip3Text.Text = "倒计时";
                Time3.Text = _countdownPage.CurrentRemaining.ToString(@"hh\:mm\:ss");
                Btn3Pause.Content = _countdownPage.IsActivelyRunning ? PauseGlyph : PlayGlyph;
            }

            RefreshMusicRow();

            // 频谱行：开启后显示并按最新采样刷新
            SpectrumRow.Visibility = SpectrumService.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            if (SpectrumRow.Visibility == Visibility.Visible)
            {
                SpectrumViz.Update(SpectrumService.Latest);
            }

            // 高度仅在目标值变化时设置，避免每 tick 重复布局造成闪烁
            double targetHeight = SingleRowHeight + (sw ? 28 : 0) + (cd ? 28 : 0)
                + (MusicRow.Visibility == Visibility.Visible ? 34 : 0)
                + (SpectrumRow.Visibility == Visibility.Visible ? 40 : 0);
            if (Math.Abs(Height - targetHeight) > 0.5)
            {
                Height = targetHeight;
            }
        }

        // ===== 行内控制按钮：第二行秒表，第三行倒计时 =====
        private void Row2Pause_Click(object sender, RoutedEventArgs e)
        {
            _stopwatchPage?.ToggleRunning();
            RefreshTime();
        }

        private void Row2Stop_Click(object sender, RoutedEventArgs e)
        {
            _stopwatchPage?.EndTimer();
            RefreshTime();
        }

        private void Row2Restart_Click(object sender, RoutedEventArgs e)
        {
            _stopwatchPage?.RestartTimer();
            RefreshTime();
        }

        private void Row3Pause_Click(object sender, RoutedEventArgs e)
        {
            _countdownPage?.TogglePause();
            RefreshTime();
        }

        private void Row3Stop_Click(object sender, RoutedEventArgs e)
        {
            _countdownPage?.EndTimer();
            RefreshTime();
        }

        private void Row3Restart_Click(object sender, RoutedEventArgs e)
        {
            _countdownPage?.RestartTimer();
            RefreshTime();
        }

        // ===== 音乐控制行 =====
        private bool _musicRowOn; // 用户点过音乐按钮后保持显示

        private void RefreshMusicRow()
        {
            MusicRow.Visibility = (_musicRowOn || MusicService.PlayingPath != null)
                ? Visibility.Visible : Visibility.Collapsed;
            if (MusicRow.Visibility != Visibility.Visible) return;
            MusicNameText.Text = MusicService.PlayingPath != null
                ? Path.GetFileNameWithoutExtension(MusicService.PlayingPath) : "未在播放";
            MusicPlayPauseBtn.Content = MusicService.IsPlaying ? PauseGlyph : PlayGlyph;
            MusicModeBtn.Content = MusicService.Mode == PlayMode.RepeatOne ? "\xE8ED"
                : MusicService.Mode == PlayMode.Shuffle ? "\xE8B1" : "\xE8EE";
        }

        private void MusicButton_Click(object sender, RoutedEventArgs e)
        {
            // 再点一次：停止播放并移除音乐行
            if (_musicRowOn || MusicService.PlayingPath != null)
            {
                MusicService.Stop();
                _musicRowOn = false;
            }
            else
            {
                _musicRowOn = true;
                MusicService.PlayOrToggle();
            }
            RefreshMusicRow();
        }

        private void MusicMode_Click(object sender, RoutedEventArgs e)
        {
            MusicService.CycleMode();
            RefreshMusicRow();
        }

        private void MusicPrev_Click(object sender, RoutedEventArgs e)
        {
            MusicService.SwitchTrack(false);
            RefreshMusicRow();
        }

        private void MusicNext_Click(object sender, RoutedEventArgs e)
        {
            MusicService.SwitchTrack(true);
            RefreshMusicRow();
        }

        private void MusicPlayPause_Click(object sender, RoutedEventArgs e)
        {
            MusicService.PlayOrToggle();
            RefreshMusicRow();
        }

        private static string DaysText(TimeSpan t) => ((int)t.TotalDays).ToString("00") + "天";

        // 悬浮弹出菜单：进入时打开，离开（计时条与菜单都离开）后延迟关闭
        private void HostBorder_MouseEnter(object sender, MouseEventArgs e)
        {
            if (_suppressPopup)
            {
                return;
            }
            _closeTimer.Stop();
            MenuPopup.IsOpen = true;
        }

        private void HostBorder_MouseLeave(object sender, MouseEventArgs e) => ScheduleClose();

        private void MenuPanel_MouseEnter(object sender, MouseEventArgs e) => _closeTimer.Stop();

        private void MenuPanel_MouseLeave(object sender, MouseEventArgs e) => ScheduleClose();

        private void ScheduleClose()
        {
            _closeTimer.Stop();
            _closeTimer.Start();
        }

        private void CloseTimer_Tick(object? sender, EventArgs e)
        {
            _closeTimer.Stop();
            if (MenuPopup.IsOpen && !HostBorder.IsMouseOver && !MenuPanel.IsMouseOver)
            {
                MenuPopup.IsOpen = false;
            }
        }

        private void HomeButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            ReturnRequested?.Invoke();
        }

        private void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            MenuPopup.IsOpen = false;
            SettingsRequested?.Invoke();
        }

        // 退出整个应用：立即关闭悬浮窗再结束应用，避免关闭延迟
        private void ExitButton_Click(object sender, RoutedEventArgs e)
        {
            _allowClose = true;
            Close();
            Application.Current.Shutdown();
        }

        // 左键按住可拖动悬浮条；拖动期间不弹出菜单，松开且仍悬停时恢复弹出
        private void HostBorder_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            MenuPopup.IsOpen = false;
            _suppressPopup = true;
            try
            {
                DragMove();
            }
            catch (InvalidOperationException)
            {
                // 鼠标状态异常时忽略
            }
            finally
            {
                _suppressPopup = false;
                _closeTimer.Stop();
                if (HostBorder.IsMouseOver)
                {
                    MenuPopup.IsOpen = true;
                }
            }
        }

        // 用户直接关闭悬浮窗视为“回到主页”；退出应用或应用关闭中则放行
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (_allowClose || Dispatcher.HasShutdownStarted)
            {
                return;
            }
            if (ReturnRequested != null)
            {
                e.Cancel = true;
                ReturnRequested.Invoke();
            }
        }
    }
}
