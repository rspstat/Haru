using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Haru.Core;
using Haru.Interop;
using Forms = System.Windows.Forms;

namespace Haru.Views
{
    /// <summary>여러 화면에서 공유하는 작은 UI 조각.</summary>
    internal static class Ui
    {
        public static readonly string[] Backgrounds =
        {
            "", "#FFF9F0", "#EFF5FF", "#F1F8EF", "#FFF1F4", "#1B2233", "#101113",
        };

        public static TextBlock Text(string text, double size, string brushKey)
        {
            var block = new TextBlock { Text = text, FontSize = size };
            block.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return block;
        }

        /// <summary>창에 달력과 같은 배경("CardBg")과 글자색을 적용한다.</summary>
        public static void ApplyCalendarBackground(FrameworkElement scope, Settings settings)
        {
            var background = Theme.CalendarBackground(settings);
            scope.Resources.Clear();
            if (settings.Background.Length > 0)
            {
                // 직접 고른 배경색은 밝기에 맞춰 글자색을 고른다
                foreach (var pair in Theme.Palette(!Theme.IsBright(background), settings.Accent))
                    scope.Resources[pair.Key] = pair.Value;
            }
            scope.Resources["CardBg"] = Theme.Frozen(Color.FromArgb(
                (byte)Math.Round(settings.Opacity * 255), background.R, background.G, background.B));
        }

        public static Button Swatch(Color color, bool selected, Action onClick, string tooltip = null)
        {
            var button = new Button
            {
                Background = Theme.Frozen(color),
                Tag = selected ? "selected" : null,
                ToolTip = tooltip,
            };
            button.SetResourceReference(FrameworkElement.StyleProperty, "Swatch");
            button.Click += (s, e) => onClick();
            return button;
        }

        /// <summary>색상 견본 줄 + '직접 선택' 버튼. 선택 상태는 스스로 갱신한다.</summary>
        public static FrameworkElement ColorRow(string[] choices, Func<string> current, Action<string> select, Color emptyColor)
        {
            var panel = new WrapPanel { MaxWidth = 300 };
            Action rebuild = null;
            rebuild = () =>
            {
                panel.Children.Clear();
                foreach (var hex in choices)
                {
                    var value = hex;
                    var color = hex.Length == 0 ? emptyColor : Theme.Parse(hex, emptyColor);
                    var selected = string.Equals(current(), hex, StringComparison.OrdinalIgnoreCase);
                    panel.Children.Add(Swatch(color, selected, () => { select(value); rebuild(); },
                                              hex.Length == 0 ? "기본" : null));
                }

                var custom = new Button { Content = "", ToolTip = "직접 선택", Width = 24, Height = 24, Margin = new Thickness(2) };
                custom.SetResourceReference(FrameworkElement.StyleProperty, "IconButton");
                custom.Click += (s, e) =>
                {
                    var picked = PickColor(current());
                    if (picked != null) { select(picked); rebuild(); }
                };
                panel.Children.Add(custom);
            };
            rebuild();
            return panel;
        }

        /// <summary>Windows 색 대화상자에도 모서리 설정을 적용한다.</summary>
        private sealed class CornerColorDialog : Forms.ColorDialog
        {
            private const int WM_INITDIALOG = 0x0110;

            protected override IntPtr HookProc(IntPtr hWnd, int msg, IntPtr wparam, IntPtr lparam)
            {
                if (msg == WM_INITDIALOG) WindowTricks.SetRoundedCorners(hWnd, Theme.Rounded);
                return base.HookProc(hWnd, msg, wparam, lparam);
            }
        }

        private static string PickColor(string currentHex)
        {
            using (var dialog = new CornerColorDialog { FullOpen = true })
            {
                var c = Theme.Parse(currentHex, Colors.White);
                dialog.Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B);
                if (dialog.ShowDialog() != Forms.DialogResult.OK) return null;
                return string.Format("#{0:X2}{1:X2}{2:X2}", dialog.Color.R, dialog.Color.G, dialog.Color.B);
            }
        }
    }
}
