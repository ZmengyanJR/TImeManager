using System;
using System.IO;
using System.Text.Json;

namespace TimeManager
{
    /// <summary>应用状态快照：主题/音乐设置/计时状态，随退出保存、启动恢复</summary>
    public class AppState
    {
        public bool IsNight { get; set; } = true;
        public int PlayModeIndex { get; set; }   // 0=单曲循环 1=随机 2=顺序
        public string MusicFolder { get; set; } = ""; // 用户选择的音乐文件夹（空 = 未设置）
        public int Volume { get; set; } = 100;
        public int OpacityPercent { get; set; } = 100;
        public bool SpectrumEnabled { get; set; }       // 频谱可视化开关
        public long StopwatchTicks { get; set; }          // 秒表累计时间
        public bool StopwatchRunning { get; set; }        // 退出时是否正在走时
        public long CountdownRemainingTicks { get; set; } // 倒计时剩余时间（未开始时为 0）
        public bool CountdownRunning { get; set; }        // 退出时是否正在倒数（暂停为 false）
    }

    /// <summary>状态持久化：保存在 %APPDATA%\TimeManager\state.json</summary>
    public static class SettingsStore
    {
        private static readonly string Dir =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimeManager");
        private static readonly string FilePath = Path.Combine(Dir, "state.json");

        /// <summary>本次启动加载到的状态</summary>
        public static AppState Current { get; private set; } = new AppState();

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    AppState? state = JsonSerializer.Deserialize<AppState>(File.ReadAllText(FilePath));
                    if (state != null)
                    {
                        Current = state;
                    }
                }
            }
            catch
            {
                // 状态文件损坏时使用默认值
                Current = new AppState();
            }
        }

        public static void Save(AppState state)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
            }
            catch
            {
                // 写入失败（如磁盘只读）时忽略，不影响程序运行
            }
        }
    }
}
