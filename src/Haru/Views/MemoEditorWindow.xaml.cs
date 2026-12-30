using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Haru.Core;
using Haru.Interop;

namespace Haru.Views
{
    /// <summary>날짜 메모 편집. 창을 닫으면 저장하고, '취소'만 변경을 버린다.</summary>
    public partial class MemoEditorWindow : Window
    {
        private static readonly string[] Colors6 = { "", "#E5624C", "#E8930C", "#2FA86B", "#1397AA", "#7C5CFC" };

        private readonly AppController controller;
        private readonly DateTime date;
        private DayMemo saved;
        private string color;
        private bool discard;

        public MemoEditorWindow(AppController controller, DateTime date)
        {
            this.controller = controller;
            this.date = date;
            InitializeComponent();

            saved = controller.Store.GetMemo(date) ?? new DayMemo();
            color = saved.Color ?? "";
            Body.Text = saved.Text ?? "";
            DDayBox.IsChecked = saved.DDay;
            HolidayBox.IsChecked = saved.Holiday;
            DeleteButton.Visibility = saved.IsEmpty() ? Visibility.Hidden : Visibility.Visible;

            DateTitle.Text = date.ToString("M월 d일 dddd", System.Globalization.CultureInfo.GetCultureInfo("ko-KR"));
            DateSub.Text = Describe(date);
            BuildColorRow();

            PlaceNearCursor();
            SourceInitialized += (s, e) =>
            {
                WindowTricks.DisableMaximize(this);
                ApplyTheme();
            };
            Loaded += (s, e) =>
            {
                Body.Focus();
                Body.CaretIndex = Body.Text.Length;
            };
            Closing += (s, e) => Commit();

            SaveButton.Click += (s, e) => Close();
            CancelButton.Click += (s, e) => { discard = true; Close(); };
            DeleteButton.Click += (s, e) => DeleteMemo();
            PreviewKeyDown += OnPreviewKeyDown;
        }

        public void ApplyTheme()
        {
            WindowTricks.SetDarkTitleBar(this, Theme.IsDark);
            WindowTricks.SetRoundedCorners(this, controller.Settings.RoundedCorners);
            BuildColorRow();
        }

        /// <summary>바뀐 내용이 있으면 저장.</summary>
        public void Commit()
        {
            if (discard) return;
            var memo = new DayMemo
            {
                Text = Body.Text.TrimEnd(),
                Color = color,
                DDay = DDayBox.IsChecked == true,
                Holiday = HolidayBox.IsChecked == true,
            };
            bool unchanged = memo.Text == (saved.Text ?? "") && memo.Color == (saved.Color ?? "")
                             && memo.DDay == saved.DDay && memo.Holiday == saved.Holiday;
            if (unchanged) return;
            saved = memo;
            controller.SetMemo(date, memo);
        }

        private static string Describe(DateTime date)
        {
            int month, day;
            bool leap;
            var text = date.Year + "년";
            if (Holidays.TryGetLunar(date, out month, out day, out leap))
                text += " · 음력 " + (leap ? "윤" : "") + month + "월 " + day + "일";
            var holiday = Holidays.Get(date);
            if (holiday != null) text += " · " + holiday;
            return text;
        }

        private void BuildColorRow()
        {
            var accent = (TryFindResource("Accent") as SolidColorBrush)?.Color ?? System.Windows.Media.Colors.RoyalBlue;
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var hex in Colors6)
            {
                var value = hex;
                var swatch = Ui.Swatch(hex.Length == 0 ? accent : Theme.Parse(hex, accent),
                    string.Equals(color, hex, StringComparison.OrdinalIgnoreCase),
                    () => { color = value; BuildColorRow(); }, "표시 색");
                swatch.Margin = new Thickness(0);
                swatch.Width = swatch.Height = 22;
                panel.Children.Add(swatch);
            }
            ColorHost.Content = panel;
        }

        private void DeleteMemo()
        {
            if (!Dialog.Confirm(this, "이 날짜의 메모를 삭제할까요?")) return;
            discard = true;
            controller.SetMemo(date, null);
            Close();
        }

        private void PlaceNearCursor()
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            var cursor = System.Windows.Forms.Cursor.Position;
            // 화면 픽셀 -> DIP
            using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
            {
                double x = cursor.X * 96.0 / g.DpiX, y = cursor.Y * 96.0 / g.DpiY;
                var area = SystemParameters.WorkArea;
                if (x < area.Left || x > area.Right || y < area.Top || y > area.Bottom) return;
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = Math.Max(area.Left, Math.Min(x - Width / 2, area.Right - Width));
                Top = Math.Max(area.Top, Math.Min(y - 60, area.Bottom - Height));
            }
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            bool ctrlEnter = e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (e.Key != Key.Escape && !ctrlEnter) return;
            e.Handled = true;
            Close();
        }
    }
}
