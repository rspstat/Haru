using System.Windows;
using System.Windows.Controls;
using Haru.Core;
using Haru.Interop;

namespace Haru.Views
{
    /// <summary>
    /// 확인·알림 창. MessageBox 는 테마와 모서리 설정을 따를 수 없어 대신 쓴다.
    /// (앱이 깨진 상황의 오류 창만 MessageBox 를 유지)
    /// </summary>
    internal static class Dialog
    {
        public static bool Confirm(Window owner, string message, string confirmText = "삭제")
        {
            return Create(owner, message, confirmText, "취소").ShowDialog() == true;
        }

        public static void Notice(string message)
        {
            Create(null, message, "확인", null).ShowDialog();
        }

        private static Window Create(Window owner, string message, string confirmText, string cancelText)
        {
            var window = new Window
            {
                Title = "Haru",
                Width = 360,
                SizeToContent = SizeToContent.Height,
                ResizeMode = ResizeMode.NoResize,
                // 소유 창이 없으면 다른 창에 묻히지 않게 한다
                ShowInTaskbar = owner == null,
                Topmost = owner == null,
                WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen
                                                      : WindowStartupLocation.CenterOwner,
                Owner = owner,
                FontSize = 13,
                UseLayoutRounding = true,
            };
            window.SetResourceReference(Control.BackgroundProperty, "Surface");
            window.SetResourceReference(Control.ForegroundProperty, "Text");
            window.SetResourceReference(Control.FontFamilyProperty, "UiFont");
            window.SourceInitialized += (s, e) =>
            {
                WindowTricks.SetDarkTitleBar(window, Theme.IsDark);
                WindowTricks.SetRoundedCorners(window, Theme.Rounded);
            };

            var buttons = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0),
            };
            if (cancelText != null)
            {
                var cancel = new Button { Content = cancelText, IsCancel = true, Margin = new Thickness(0, 0, 6, 0) };
                cancel.SetResourceReference(FrameworkElement.StyleProperty, "TextButton");
                buttons.Children.Add(cancel);
            }
            var confirm = new Button { Content = confirmText, IsDefault = true, IsCancel = cancelText == null };
            confirm.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
            confirm.Click += (s, e) => window.DialogResult = true;
            buttons.Children.Add(confirm);

            var panel = new StackPanel { Margin = new Thickness(20, 18, 20, 16) };
            panel.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
            panel.Children.Add(buttons);
            window.Content = panel;
            return window;
        }
    }
}
