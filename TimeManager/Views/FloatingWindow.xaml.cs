using System;
using System.ComponentModel;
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
        private const double TwoRowHeight = 82;

        private StopwatchPage? _stopwatchPage;
        private CountdownPage? _countdownPage;
        private readonly DispatcherTimer _uiTimer;
        private readonly DispatcherTimer _closeTimer;
        private bool _suppressPopup; // 拖动期间不弹出菜单
        private bool _allowClose;    // 退出应用时允许直接关闭悬浮窗

        public event Action? ReturnRequested;
        public event Action? SettingsRequested;

        public FloatingWindow()
        {
            InitializeComponent();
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
            bool stopwatchActive = _stopwatchPage != null && _stopwatchPage.IsCounting;
            bool countdownActive = _countdownPage != null && _countdownPage.IsCounting;

            if (stopwatchActive && countdownActive)
            {
                Row2.Visibility = Visibility.Visible;
                Height = TwoRowHeight;
                Chip1Text.Text = DaysText(_stopwatchPage!.CurrentElapsed);
                Time1.Text = _stopwatchPage.CurrentElapsed.ToString(@"hh\:mm\:ss\.f");
                Chip2Text.Text = "倒计时";
                Time2.Text = _countdownPage!.CurrentRemaining.ToString(@"hh\:mm\:ss");
            }
            else if (stopwatchActive)
            {
                Row2.Visibility = Visibility.Collapsed;
                Height = SingleRowHeight;
                Chip1Text.Text = DaysText(_stopwatchPage!.CurrentElapsed);
                Time1.Text = _stopwatchPage.CurrentElapsed.ToString(@"hh\:mm\:ss\.f");
            }
            else if (countdownActive)
            {
                Row2.Visibility = Visibility.Collapsed;
                Height = SingleRowHeight;
                Chip1Text.Text = "倒计时";
                Time1.Text = _countdownPage!.CurrentRemaining.ToString(@"hh\:mm\:ss");
            }
            else
            {
                Row2.Visibility = Visibility.Collapsed;
                Height = SingleRowHeight;
                Chip1Text.Text = "现在";
                Time1.Text = DateTime.Now.ToString(@"HH\:mm\:ss");
            }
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
