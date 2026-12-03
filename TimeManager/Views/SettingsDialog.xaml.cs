using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TimeManager.Views
{
    /// <summary>
    /// 设置弹窗：播放音乐 / 外观模式 / 修改透明度 三个选项，点击或滚轮切换；
    /// 音乐由 MusicService 播放，弹窗关闭后继续播放
    /// </summary>
    public partial class SettingsDialog : Window
    {
        private readonly FloatingWindow? _floating;
        private static readonly FontFamily Mdl2Font = new FontFamily("Segoe MDL2 Assets");
        private IReadOnlyList<(string Name, string Path)> _tracks = Array.Empty<(string, string)>();
        private bool _loadingList;
        private string _searchText = "";      // 预选中正在播放的曲目时不触发播放逻辑
        private int _selectedIndex = 1; // 默认显示外观模式

        public SettingsDialog(FloatingWindow? floating)
        {
            InitializeComponent();
            _floating = floating;
            ThemeManager.ThemeChanged += OnThemeChanged;
            MusicService.PlaybackChanged += OnPlaybackChanged;
            RefreshPlayModeButton();
            RefreshPlayPauseButton();
            LoadMusicList();
            MusicFolderBox.Text = MusicService.MusicFolder;
            VolumeSlider.Value = MusicService.Volume;
            if (_floating != null)
            {
                OpacitySlider.Value = Math.Round(_floating.Opacity * 100);
            }
            SelectOption(_selectedIndex);
            RefreshModeSelection();
            RefreshAutoStart();
            RefreshSpectrum();
        }

        public static void Open(FloatingWindow? floating)
        {
            new SettingsDialog(floating).ShowDialog();
        }

        // 从应用资源取当前主题画刷
        private static Brush Res(string key) => (Brush)Application.Current.Resources[key];

        // ===== 三个选项的切换 =====

        private void MusicOption_Click(object sender, RoutedEventArgs e) => SelectOption(0);

        private void AppearanceOption_Click(object sender, RoutedEventArgs e) => SelectOption(1);

        private void OpacityOption_Click(object sender, RoutedEventArgs e) => SelectOption(2);

        // 滚轮在三个选项间循环切换
        private void OptionsPanel_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            SelectOption(_selectedIndex + (e.Delta > 0 ? -1 : 1));
            e.Handled = true;
        }

        // 选中的选项完全显示，未选中的降低不透明度；下方只显示对应面板
        private void SelectOption(int index)
        {
            _selectedIndex = (index + 3) % 3;
            Button[] options = { MusicOption, AppearanceOption, OpacityOption };
            for (int i = 0; i < options.Length; i++)
            {
                bool selected = i == _selectedIndex;
                options[i].Opacity = selected ? 1.0 : 0.4;
                options[i].BorderBrush = selected ? Res("AccentGreenBrush") : Res("PanelStrokeBrush");
                options[i].Foreground = selected ? Res("AccentGreenBrush") : Res("TextSecondaryBrush");
            }

            MusicPanel.Visibility = _selectedIndex == 0 ? Visibility.Visible : Visibility.Collapsed;
            AppearancePanel.Visibility = _selectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
            OpacityPanel.Visibility = _selectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;

            // 底部播放控制行与文件夹选择行只属于“播放音乐”选项
            bool music = _selectedIndex == 0;
            PlaybackBar.Visibility = music ? Visibility.Visible : Visibility.Collapsed;
            MusicFolderBar.Visibility = music ? Visibility.Visible : Visibility.Collapsed;
        }

        // ===== 1. 播放音乐 =====

        // 读取曲目列表；正在播放的曲目预选中高亮
        private void LoadMusicList()
        {
            _loadingList = true;
            _tracks = MusicService.GetTracks();
            // 搜索过滤：名称包含关键词（不区分大小写）
            if (_searchText.Length > 0)
            {
                _tracks = _tracks.Where(t => t.Name.Contains(_searchText, StringComparison.OrdinalIgnoreCase)).ToList();
            }
            MusicList.Items.Clear();
            foreach (var (name, _) in _tracks)
            {
                MusicList.Items.Add(name);
            }

            string? playing = MusicService.PlayingPath;
            if (_searchText.Length > 0 && MusicList.Items.Count > 0)
            {
                // 搜索时定位到第一条匹配结果
                MusicList.SelectedIndex = 0;
                MusicList.ScrollIntoView(MusicList.SelectedItem);
            }
            else if (playing != null)
            {
                for (int i = 0; i < _tracks.Count; i++)
                {
                    if (_tracks[i].Path == playing)
                    {
                        MusicList.SelectedIndex = i;
                        MusicList.ScrollIntoView(MusicList.SelectedItem);
                        break;
                    }
                }
            }

            MusicEmptyHint.Visibility = MusicList.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _loadingList = false;
        }

        // 搜索框：实时过滤并定位到匹配音乐
        private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _searchText = SearchBox.Text.Trim();
            LoadMusicList();
        }

        // 点击曲目播放；再次点击同一曲目停止
        private void MusicList_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingList)
            {
                return;
            }
            int index = MusicList.SelectedIndex;
            if (index < 0 || index >= _tracks.Count)
            {
                return;
            }

            string path = _tracks[index].Path;
            if (path == MusicService.PlayingPath)
            {
                MusicService.Stop();
                MusicList.SelectedIndex = -1;
                RefreshPlayPauseButton();
                return;
            }
            MusicService.Play(path);
            RefreshPlayPauseButton();
        }

        // ===== 音乐资源文件夹 =====

        // 图标按钮：在资源管理器中打开当前音乐文件夹
        private void MusicFolderButton_Click(object sender, RoutedEventArgs e)
        {
            string dir = MusicFolderBox.Text.Trim().Trim('"');
            if (Directory.Exists(dir))
            {
                System.Diagnostics.Process.Start("explorer.exe", dir);
            }
            else
            {
                ApplyMusicFolder();
            }
        }

        // 输入路径后按回车应用
        private void MusicFolderBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                ApplyMusicFolder();
                e.Handled = true;
            }
        }

        // 校验并应用音乐文件夹：无效路径提示且不生效，有效则刷新列表并保存；留空表示清除
        private void ApplyMusicFolder()
        {
            string dir = MusicFolderBox.Text.Trim().Trim('"');
            if (string.IsNullOrEmpty(dir))
            {
                MusicService.SetFolder("");
                SettingsStore.Current.MusicFolder = "";
                SettingsStore.Save(SettingsStore.Current);
                LoadMusicList();
                return;
            }
            if (!Directory.Exists(dir))
            {
                ThemeDialog.Show("提示", "文件夹不存在，请检查路径是否正确");
                return;
            }
            MusicService.SetFolder(dir);
            SettingsStore.Current.MusicFolder = dir;
            SettingsStore.Save(SettingsStore.Current);
            LoadMusicList();
        }

        // 关闭弹窗时保存输入框中尚未应用的音乐文件夹
        private void ApplyMusicFolderOnClose()
        {
            string dir = MusicFolderBox.Text.Trim().Trim('"');
            if (dir == MusicService.MusicFolder) return;
            if (dir.Length == 0 || Directory.Exists(dir))
            {
                ApplyMusicFolder();
            }
        }

        // ===== 播放控制（音量 / 暂停继续） =====

        // 音量滑条实时调整播放音量
        private void VolumeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            MusicService.SetVolume((int)e.NewValue);
        }

        // 暂停 / 继续播放；从未播放过时默认从第一首开始
        private void PlayPauseButton_Click(object sender, RoutedEventArgs e)
        {
            if (MusicService.PlayingPath == null)
            {
                if (_tracks.Count == 0)
                {
                    return;
                }
                MusicService.Play(_tracks[0].Path);
                // 程序化选中需挂起选择事件，否则会被当作"点击正在播放的曲目"而停止
                _loadingList = true;
                MusicList.SelectedIndex = 0;
                MusicList.ScrollIntoView(MusicList.SelectedItem);
                _loadingList = false;
                RefreshPlayPauseButton();
                return;
            }
            if (MusicService.IsPaused)
            {
                MusicService.Resume();
            }
            else
            {
                MusicService.Pause();
            }
            RefreshPlayPauseButton();
        }

        // 暂停 ⏸ / 播放 ▶ 图标随状态切换
        private void RefreshPlayPauseButton()
        {
            bool playing = MusicService.IsPlaying;
            PlayPauseButton.Content = new TextBlock
            {
                Text = playing ? "\uE769" : "\uE768",
                FontFamily = Mdl2Font,
                FontSize = 13
            };
            PlayPauseButton.ToolTip = playing ? "暂停" : "继续播放";
        }

        // 播放模式按钮：点击在 单曲循环 → 随机 → 顺序 间切换；未播放时顺带从第一首开始
        private void PlayModeButton_Click(object sender, RoutedEventArgs e)
        {
            MusicService.CycleMode();
            if (MusicService.PlayingPath == null && _tracks.Count > 0)
            {
                MusicService.Play(_tracks[0].Path);
                // 同上：挂起选择事件避免误触发停止
                _loadingList = true;
                MusicList.SelectedIndex = 0;
                MusicList.ScrollIntoView(MusicList.SelectedItem);
                _loadingList = false;
            }
            RefreshPlayModeButton();
            RefreshPlayPauseButton();
        }

        private void RefreshPlayModeButton()
        {
            switch (MusicService.Mode)
            {
                case PlayMode.RepeatOne:
                    // 循环箭头 + "1" 角标
                    Grid badge = new Grid { Width = 18, Height = 18 };
                    badge.Children.Add(new TextBlock { Text = "\uE8EE", FontFamily = Mdl2Font, FontSize = 16 });
                    badge.Children.Add(new TextBlock
                    {
                        Text = "1",
                        FontSize = 8,
                        FontWeight = FontWeights.Bold,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Bottom,
                        Margin = new Thickness(0, 0, -4, -2)
                    });
                    PlayModeButton.Content = badge;
                    PlayModeButton.ToolTip = "单曲循环";
                    PlayModeText.Text = "单曲循环";
                    break;
                case PlayMode.Shuffle:
                    PlayModeButton.Content = new TextBlock { Text = "\uE8B1", FontFamily = Mdl2Font, FontSize = 16 };
                    PlayModeButton.ToolTip = "随机播放";
                    PlayModeText.Text = "随机播放";
                    break;
                default:
                    PlayModeButton.Content = new TextBlock { Text = "\uE72A", FontFamily = Mdl2Font, FontSize = 15 };
                    PlayModeButton.ToolTip = "顺序播放";
                    PlayModeText.Text = "顺序播放";
                    break;
            }
        }

        // 自动切歌（顺序/随机）后同步列表高亮
        private void OnPlaybackChanged()
        {
            if (_loadingList)
            {
                return;
            }
            string? playing = MusicService.PlayingPath;
            int select = -1;
            for (int i = 0; i < _tracks.Count; i++)
            {
                if (_tracks[i].Path == playing)
                {
                    select = i;
                    break;
                }
            }
            _loadingList = true;
            MusicList.SelectedIndex = select;
            if (select >= 0)
            {
                MusicList.ScrollIntoView(MusicList.SelectedItem);
            }
            _loadingList = false;
            RefreshPlayPauseButton();
        }

        // ===== 2. 外观模式 =====

        // ThemeChanged 事件会同步刷新顶部选项与模式高亮的配色
        private void DayButton_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Apply(false);
        }

        private void NightButton_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Apply(true);
        }

        // 选中项高亮：边框与文字用强调色
        private void RefreshModeSelection()
        {
            Brush accent = Res("AccentGreenBrush");
            Brush stroke = Res("PanelStrokeBrush");
            Brush text = Res("TextSecondaryBrush");

            NightButton.BorderBrush = ThemeManager.IsNight ? accent : stroke;
            NightButton.Foreground = ThemeManager.IsNight ? accent : text;
            DayButton.BorderBrush = ThemeManager.IsNight ? stroke : accent;
            DayButton.Foreground = ThemeManager.IsNight ? text : accent;
        }

        // ===== 开机自启动（注册表 Run 键，仅当前用户） =====
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "TimeManager";
        private bool _autoStart;

        private void RefreshAutoStart()
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKeyPath))
            {
                _autoStart = key?.GetValue(RunValueName) is string v && v == Environment.ProcessPath;
            }
            AutoStartButton.Content = _autoStart ? "已开启" : "已关闭";
            AutoStartButton.BorderBrush = Res(_autoStart ? "AccentGreenBrush" : "PanelStrokeBrush");
            AutoStartButton.Foreground = Res(_autoStart ? "AccentGreenBrush" : "TextSecondaryBrush");
        }

        private void AutoStartButton_Click(object sender, RoutedEventArgs e)
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (_autoStart) key.DeleteValue(RunValueName, false);
                else key.SetValue(RunValueName, Environment.ProcessPath!);
            }
            RefreshAutoStart();
        }

        // ===== 频谱可视化（系统扬声器音频柱状律动） =====
        private void RefreshSpectrum()
        {
            bool on = SpectrumService.IsEnabled;
            SpectrumButton.Content = on ? "已开启" : "已关闭";
            SpectrumButton.BorderBrush = Res(on ? "AccentGreenBrush" : "PanelStrokeBrush");
            SpectrumButton.Foreground = Res(on ? "AccentGreenBrush" : "TextSecondaryBrush");
        }

        private void SpectrumButton_Click(object sender, RoutedEventArgs e)
        {
            SpectrumService.SetEnabled(!SpectrumService.IsEnabled);
            RefreshSpectrum();
        }

        // ===== 3. 修改透明度 =====

        // 滑轴实时调整悬浮窗不透明度
        private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (OpacityValueText != null)
            {
                OpacityValueText.Text = ((int)e.NewValue).ToString();
            }
            if (_floating != null)
            {
                _floating.Opacity = e.NewValue / 100.0;
            }
        }

        // ===== 通用 =====

        // 主题切换后即时刷新代码中设置的画刷
        private void OnThemeChanged()
        {
            SelectOption(_selectedIndex);
            RefreshModeSelection();
            RefreshAutoStart();
            RefreshSpectrum();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            ApplyMusicFolderOnClose();
            Close();
        }

        // 按住弹窗任意位置可拖动
        private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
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

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            ThemeManager.ThemeChanged -= OnThemeChanged;
            MusicService.PlaybackChanged -= OnPlaybackChanged;
        }
    }
}
