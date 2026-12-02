using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace TimeManager
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        private const string MutexName = "TimeManager_SingleInstance_Mutex";
        private const string ActivateEventName = "TimeManager_Activate_Event";

        private Mutex? _mutex;
        private EventWaitHandle? _activateEvent;

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, MutexName, out bool createdNew);
            if (!createdNew)
            {
                bool owned = false;
                try
                {
                    owned = _mutex.WaitOne(0);
                }
                catch (AbandonedMutexException)
                {
                    owned = true; // 上个实例异常退出，接管互斥体
                }
                if (!owned)
                {
                    // 已有实例在运行：通知它显示主窗口，随后退出当前进程
                    EventWaitHandle.OpenExisting(ActivateEventName).Set();
                    Shutdown();
                    return;
                }
            }

            _activateEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ActivateEventName);
            Thread listener = new Thread(WaitForActivateSignal)
            {
                IsBackground = true
            };
            listener.Start();

            // 在主窗口创建前恢复上次状态：主题先应用避免闪屏
            SettingsStore.Load();
            ThemeManager.Apply(SettingsStore.Current.IsNight);
            MusicService.SetMode((PlayMode)SettingsStore.Current.PlayModeIndex);
            MusicService.SetVolume(SettingsStore.Current.Volume);
            if (!string.IsNullOrWhiteSpace(SettingsStore.Current.MusicFolder)
                && System.IO.Directory.Exists(SettingsStore.Current.MusicFolder))
            {
                MusicService.SetFolder(SettingsStore.Current.MusicFolder);
            }

            // 手动创建主窗口：构造内直接进入悬浮模式，启动不显示主面板
            MainWindow = new MainWindow();
            base.OnStartup(e);
        }

        // 收到第二个实例的激活信号：把主窗口拉到前台
        private void WaitForActivateSignal()
        {
            while (_activateEvent!.WaitOne())
            {
                Dispatcher.Invoke(() =>
                {
                    if (MainWindow == null)
                    {
                        return;
                    }
                    MainWindow.Show();
                    MainWindow.WindowState = WindowState.Normal;
                    MainWindow.Activate();
                });
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch (ApplicationException)
            {
                // 未持有互斥体时忽略
            }
            _mutex?.Dispose();
            base.OnExit(e);
        }
    }
}
