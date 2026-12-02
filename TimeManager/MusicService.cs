using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace TimeManager
{
    /// <summary>播放模式：单曲循环 / 随机播放 / 顺序播放</summary>
    public enum PlayMode
    {
        RepeatOne,
        Shuffle,
        Sequential,
    }

    /// <summary>
    /// 音乐播放服务：生命周期独立于设置弹窗，弹窗关闭后音乐继续播放
    /// </summary>
    public static class MusicService
    {
        private static readonly string[] AudioExtensions = { ".mp3", ".wav", ".wma", ".m4a", ".flac", ".ogg" };
        private static MediaPlayer? _player;
        private static string? _playingPath;
        private static bool _paused;
        private static int _volume = 100;

        /// <summary>当前播放模式</summary>
        public static PlayMode Mode { get; private set; } = PlayMode.RepeatOne;

        /// <summary>当前音量 0~100</summary>
        public static int Volume => _volume;

        /// <summary>是否正在播放（未暂停）</summary>
        public static bool IsPlaying => _playingPath != null && !_paused;

        /// <summary>是否处于暂停状态（有曲目但暂停）</summary>
        public static bool IsPaused => _playingPath != null && _paused;

        /// <summary>自动切歌（顺序/随机模式）后触发，订阅者刷新列表高亮</summary>
        public static event Action? PlaybackChanged;

        // 切换到下一种播放模式
        public static void CycleMode()
        {
            Mode = Mode switch
            {
                PlayMode.RepeatOne => PlayMode.Shuffle,
                PlayMode.Shuffle => PlayMode.Sequential,
                _ => PlayMode.RepeatOne,
            };
        }

        // 启动恢复时设置播放模式
        public static void SetMode(PlayMode mode)
        {
            Mode = mode;
        }

        /// <summary>当前正在播放的文件路径；未播放为 null</summary>
        public static string? PlayingPath => _playingPath;

        /// <summary>音乐资源文件夹；默认为程序目录下的 Resources</summary>
        public static string MusicFolder { get; private set; } =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources");

        // 设置音乐资源文件夹（路径合法性由调用方校验）
        public static void SetFolder(string path)
        {
            MusicFolder = path;
        }

        // 读取音乐文件夹下的音频文件，返回（文件名, 完整路径）列表，按名称排序；
        // 隐藏/系统/空文件等无法播放的资源自动跳过
        public static IReadOnlyList<(string Name, string Path)> GetTracks()
        {
            string dir = MusicFolder;
            if (!Directory.Exists(dir))
            {
                return Array.Empty<(string Name, string Path)>();
            }
            try
            {
                return Directory.EnumerateFiles(dir)
                    .Where(f => AudioExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()))
                    .Where(f =>
                    {
                        try
                        {
                            FileInfo info = new FileInfo(f);
                            return info.Length > 0 &&
                                   !info.Attributes.HasFlag(FileAttributes.Hidden) &&
                                   !info.Attributes.HasFlag(FileAttributes.System);
                        }
                        catch
                        {
                            return false;
                        }
                    })
                    .OrderBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .Select(f => (Path.GetFileNameWithoutExtension(f), f))
                    .ToList();
            }
            catch
            {
                // 目录不可读时按无音乐处理
                return Array.Empty<(string Name, string Path)>();
            }
        }

        // 设置音量百分比 0~100
        public static void SetVolume(int percent)
        {
            _volume = Math.Clamp(percent, 0, 100);
            if (_player != null)
            {
                _player.Volume = _volume / 100.0;
            }
        }

        public static void Pause()
        {
            if (_playingPath != null && !_paused)
            {
                _player?.Pause();
                _paused = true;
            }
        }

        public static void Resume()
        {
            if (_playingPath != null && _paused)
            {
                _player?.Play();
                _paused = false;
            }
        }

        // 播放指定曲目（循环）
        public static void Play(string filePath)
        {
            if (filePath == _playingPath)
            {
                return;
            }
            EnsurePlayer();
            _player!.Open(new Uri(filePath));
            _player!.Play();
            _playingPath = filePath;
            _paused = false;
        }

        public static void Stop()
        {
            _player?.Stop();
            _playingPath = null;
            _paused = false;
        }

        // 应用退出时释放资源
        public static void Shutdown()
        {
            _player?.Stop();
            _player?.Close();
            _player = null;
            _playingPath = null;
        }

        private static void EnsurePlayer()
        {
            if (_player == null)
            {
                _player = new MediaPlayer
                {
                    Volume = _volume / 100.0
                };
                // 播完根据当前模式接续下一首
                _player.MediaEnded += (_, _) =>
                {
                    string? next = ResolveNextTrack();
                    if (next == null)
                    {
                        return;
                    }
                    _player!.Open(new Uri(next));
                    _player!.Play();
                    _playingPath = next;
                    PlaybackChanged?.Invoke();
                };
                // 文件无法解码时自动跳到下一首；跳不动则停止
                _player.MediaFailed += (_, _) =>
                {
                    string? next = ResolveNextTrack();
                    if (next == null || next == _playingPath)
                    {
                        Stop();
                    }
                    else
                    {
                        _player!.Open(new Uri(next));
                        _player!.Play();
                        _playingPath = next;
                        _paused = false;
                    }
                    PlaybackChanged?.Invoke();
                };
            }
        }

        // 手动切歌：按列表顺序循环，与播放模式无关
        public static void SwitchTrack(bool next)
        {
            var tracks = GetTracks();
            if (tracks.Count == 0) return;
            if (_playingPath == null)
            {
                Play(tracks[0].Path);
                return;
            }
            int index = 0;
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i].Path == _playingPath) { index = i; break; }
            }
            index = (index + (next ? 1 : -1) + tracks.Count) % tracks.Count;
            Play(tracks[index].Path);
        }

        // 未播放时默认播放第一首；播放中暂停，暂停中继续
        public static void PlayOrToggle()
        {
            if (_playingPath == null)
            {
                var tracks = GetTracks();
                if (tracks.Count > 0) Play(tracks[0].Path);
            }
            else if (_paused) Resume();
            else Pause();
        }

        // 根据当前模式解析下一首；单曲循环返回当前曲目
        private static string? ResolveNextTrack()
        {
            if (Mode == PlayMode.RepeatOne || _playingPath == null)
            {
                return _playingPath;
            }

            IReadOnlyList<(string Name, string Path)> tracks = GetTracks();
            if (tracks.Count == 0)
            {
                return null;
            }

            if (Mode == PlayMode.Shuffle)
            {
                if (tracks.Count == 1)
                {
                    return tracks[0].Path;
                }
                // 随机选一首非当前曲目
                string path;
                do
                {
                    path = tracks[Random.Shared.Next(tracks.Count)].Path;
                }
                while (path == _playingPath);
                return path;
            }

            // 顺序播放：按文件名顺序播完最后一首后回到第一首
            int index = -1;
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i].Path == _playingPath)
                {
                    index = i;
                    break;
                }
            }
            return tracks[(index + 1) % tracks.Count].Path;
        }
    }
}
