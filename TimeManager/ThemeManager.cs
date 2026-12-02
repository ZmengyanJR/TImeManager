using System;
using System.Windows;
using System.Windows.Media;

namespace TimeManager
{
    /// <summary>
    /// 主题管理器：日间/夜间模式切换；后续皮肤可在此扩展为多套色板
    /// </summary>
    public static class ThemeManager
    {
        public static bool IsNight { get; private set; } = true;

        /// <summary>主题切换后触发，订阅者刷新代码中设置的画刷</summary>
        public static event Action? ThemeChanged;

        public static void Apply(bool night)
        {
            IsNight = night;
            ResourceDictionary res = Application.Current.Resources;
            foreach (var (key, hex) in night ? NightColors : DayColors)
            {
                res[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            }
            ThemeChanged?.Invoke();
        }

        // 夜间模式（默认，与 App.xaml 初始色板一致）
        private static readonly (string Key, string Hex)[] NightColors =
        {
            ("WindowBgBrush", "#16181D"),
            ("PanelBgBrush", "#20232A"),
            ("PanelStrokeBrush", "#3A3F47"),
            ("ButtonFillBrush", "#22252C"),
            ("ButtonFillHoverBrush", "#2E323B"),
            ("ButtonFillPressedBrush", "#1B1E23"),
            ("TextPrimaryBrush", "#F2F3F5"),
            ("TextSecondaryBrush", "#C9CDD4"),
            ("TextDimBrush", "#8A8F98"),
            ("TextDisabledBrush", "#4A4F57"),
            ("AccentGreenBrush", "#81C784"),
            ("DangerRedBrush", "#E57373"),
            ("PauseOrangeBrush", "#FFB374"),
        };

        // 日间模式
        private static readonly (string Key, string Hex)[] DayColors =
        {
            ("WindowBgBrush", "#EEF0F3"),
            ("PanelBgBrush", "#FFFFFF"),
            ("PanelStrokeBrush", "#D5DAE1"),
            ("ButtonFillBrush", "#F7F8FA"),
            ("ButtonFillHoverBrush", "#E9ECF0"),
            ("ButtonFillPressedBrush", "#DDE1E6"),
            ("TextPrimaryBrush", "#1F2328"),
            ("TextSecondaryBrush", "#454B54"),
            ("TextDimBrush", "#8A9099"),
            ("TextDisabledBrush", "#B9BEC5"),
            ("AccentGreenBrush", "#2E9E4F"),
            ("DangerRedBrush", "#E05252"),
            ("PauseOrangeBrush", "#E8862E"),
        };
    }
}
