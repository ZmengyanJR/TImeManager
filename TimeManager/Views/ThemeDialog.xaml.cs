using System;
using System.Windows;
using System.Windows.Input;

namespace TimeManager.Views
{
    /// <summary>
    /// 深色风格弹窗：替代系统 MessageBox，保持与应用一致外观
    /// </summary>
    public partial class ThemeDialog : Window
    {
        public ThemeDialog()
        {
            InitializeComponent();
        }

        public static void Show(string title, string message)
        {
            ThemeDialog dialog = new ThemeDialog();
            dialog.TitleText.Text = title;
            dialog.MessageText.Text = message;
            dialog.ShowDialog();
        }

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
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
    }
}
