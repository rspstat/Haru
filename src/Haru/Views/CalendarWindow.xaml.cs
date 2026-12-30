using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Haru.Core;
using Haru.Interop;

namespace Haru.Views
{
    public partial class CalendarWindow : Window
    {
        private static readonly string[] DayNames = { "일", "월", "화", "수", "목", "금", "토" };

        private readonly AppController controller;
        private readonly DispatcherTimer clock;
        private DateTime today = DateTime.Today;
        private DateTime month;
        private DateTime ddayDate;
        private bool boundsReady;

        private Settings Settings { get { return controller.Settings; } }

        public CalendarWindow(AppController controller)
        {
            this.controller = controller;
            InitializeComponent();
            month = new DateTime(today.Year, today.Month, 1);

            LoadBounds();
            ApplySettings();

            SourceInitialized += OnSourceInitialized;
            Loaded += (s, e) => boundsReady = true;
            LocationChanged += (s, e) => OnBoundsChanged();
            SizeChanged += (s, e) => OnBoundsChanged();

            PrevButton.Click += (s, e) => GoTo(month.AddMonths(-1));
            NextButton.Click += (s, e) => GoTo(month.AddMonths(1));
            TodayButton.Click += (s, e) => GoTo(DateTime.Today);
            NoteButton.Click += (s, e) => controller.NewNote();
            MenuButton.Click += (s, e) => OpenMenu(null);
            MinimizeButton.Click += (s, e) => controller.Minimize();
            DDayChip.Click += (s, e) => GoTo(ddayDate);
            Header.MouseLeftButtonDown += OnHeaderMouseDown;
            MouseWheel += (s, e) => GoTo(month.AddMonths(e.Delta > 0 ? -1 : 1));
            MouseRightButtonUp += OnRightClick;
            KeyDown += OnKeyDown;

            // 자정이 지나면 '오늘' 표시를 옮긴다
            clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
            clock.Tick += (s, e) => OnClockTick();
            clock.Start();
            Closed += (s, e) => clock.Stop();
        }

        // ── 창 동작 ──────────────────────────────────────────────────

        private void LoadBounds()
        {
            var area = SystemParameters.WorkArea;
            Width = Math.Max(MinWidth, Math.Min(Settings.Width, area.Width));
            Height = Math.Max(MinHeight, Math.Min(Settings.Height, area.Height));

            WindowStartupLocation = WindowStartupLocation.Manual;
            if (Settings.HasBounds && WindowTricks.IsOnScreen(Settings.Left, Settings.Top, Width, Height))
            {
                Left = Settings.Left;
                Top = Settings.Top;
            }
            else
            {
                // 첫 실행: 카드가 오른쪽 위 모서리에 딱 붙도록 그림자 여백만큼 화면 밖으로
                Left = area.Right - Width + WindowTricks.ShadowMargin;
                Top = area.Top - WindowTricks.ShadowMargin;
            }
        }

        private void OnBoundsChanged()
        {
            StoreBounds();
            controller.FollowCalendar();    // 드래그 중에만 열린 메모가 따라온다
        }

        private void StoreBounds()
        {
            if (!boundsReady || !IsVisible || WindowState != WindowState.Normal) return;
            Settings.HasBounds = true;
            Settings.Left = Left;
            Settings.Top = Top;
            Settings.Width = ActualWidth;
            Settings.Height = ActualHeight;
            controller.SaveSettingsSoon();
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            WindowTricks.AttachToDesktop(this);
            WindowTricks.DisableMaximize(this);
            HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WndProc);
            if (!Settings.AlwaysOnTop) WindowTricks.SendToBottom(this);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_WINDOWPOSCHANGING && !Settings.AlwaysOnTop)
            {
                // 클릭해도 다른 창 위로 올라오지 않도록 맨 아래에 고정
                var pos = Marshal.PtrToStructure<Native.WINDOWPOS>(lParam);
                if ((pos.flags & Native.SWP_NOZORDER) == 0)
                {
                    pos.hwndInsertAfter = Native.HWND_BOTTOM;
                    Marshal.StructureToPtr(pos, lParam, false);
                }
            }
            else if (msg == Native.WM_ENTERSIZEMOVE)
            {
                controller.BeginCalendarChange();
            }
            else if (msg == Native.WM_EXITSIZEMOVE)
            {
                // 놓은 뒤 화면 가장자리에 붙이는 것까지 끝나고 마무리한다
                Dispatcher.BeginInvoke(new Action(controller.EndCalendarChange));
            }
            else if (msg == Native.WM_NCHITTEST && !Settings.Locked)
            {
                var code = WindowTricks.HitTestResize(this, lParam, 18);
                if (code != IntPtr.Zero)
                {
                    handled = true;
                    return code;
                }
            }
            return IntPtr.Zero;
        }

        private void OnHeaderMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) GoTo(DateTime.Today);
            else if (!Settings.Locked && e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();     // 마우스를 놓을 때까지 반환하지 않는다
                WindowTricks.SnapAfterDrag(this, IntPtr.Zero);
            }
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.System && e.SystemKey == Key.F4)
            {
                e.Handled = true;
                controller.Minimize();
            }
            else if (e.Key == Key.Left || e.Key == Key.PageUp) GoTo(month.AddMonths(-1));
            else if (e.Key == Key.Right || e.Key == Key.PageDown) GoTo(month.AddMonths(1));
            else if (e.Key == Key.Home) GoTo(DateTime.Today);
        }

        private void OnRightClick(object sender, MouseButtonEventArgs e)
        {
            DateTime? date = null;
            var node = e.OriginalSource as DependencyObject;
            while (node != null && node != this)
            {
                var element = node as FrameworkElement;
                if (element != null && element.Tag is DateTime) { date = (DateTime)element.Tag; break; }
                node = node is Visual ? VisualTreeHelper.GetParent(node) : LogicalTreeHelper.GetParent(node);
            }
            e.Handled = true;
            OpenMenu(date);
        }

        private void OpenMenu(DateTime? date)
        {
            Activate();     // 포그라운드여야 바깥 클릭 시 메뉴가 닫힌다
            var menu = Menus.Calendar(controller, date);
            menu.PlacementTarget = this;
            menu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
            menu.IsOpen = true;
        }

        private void OnClockTick()
        {
            if (DateTime.Today == today) return;
            bool wasShowingToday = month.Year == today.Year && month.Month == today.Month;
            today = DateTime.Today;
            if (wasShowingToday) month = new DateTime(today.Year, today.Month, 1);
            Render();
        }

        // ── 그리기 ───────────────────────────────────────────────────

        public void ApplySettings()
        {
            Ui.ApplyCalendarBackground(this, Settings);

            Card.CornerRadius = new CornerRadius(Settings.RoundedCorners ? 18 : 0);

            bool wasTopmost = Topmost;
            Topmost = Settings.AlwaysOnTop;
            if (wasTopmost && !Topmost) WindowTricks.SendToBottom(this);

            Render();
        }

        private void GoTo(DateTime date)
        {
            if (date.Year < 1900 || date.Year > 2100) return;
            month = new DateTime(date.Year, date.Month, 1);
            Render();
        }

        public void Render()
        {
            MonthText.Text = month.Month + "월";
            YearText.Text = month.Year.ToString();
            RenderDDay();

            int firstDay = Settings.WeekStartsMonday ? 1 : 0;
            WeekHeader.Children.Clear();
            for (int i = 0; i < 7; i++)
            {
                int dow = (firstDay + i) % 7;
                var label = Ui.Text(DayNames[dow], 11.5, dow == 0 ? "Sunday" : dow == 6 ? "Saturday" : "TextMuted");
                label.FontWeight = FontWeights.SemiBold;
                label.TextAlignment = TextAlignment.Center;
                // 날짜 숫자와 같은 축에 맞춘다
                label.Width = 22 * Settings.FontScale;
                label.HorizontalAlignment = HorizontalAlignment.Left;
                label.Margin = new Thickness(5, 0, 0, 0);
                WeekHeader.Children.Add(label);
            }

            int offset = ((int)month.DayOfWeek - firstDay + 7) % 7;
            int rows = (offset + DateTime.DaysInMonth(month.Year, month.Month) + 6) / 7;
            var start = month.AddDays(-offset);
            DaysGrid.Rows = rows;
            DaysGrid.Children.Clear();
            for (int i = 0; i < rows * 7; i++) DaysGrid.Children.Add(CreateCell(start.AddDays(i)));
        }

        private void RenderDDay()
        {
            DateTime date;
            DayMemo memo;
            if (!controller.Store.TryGetNextDDay(today, out date, out memo))
            {
                DDayChip.Visibility = Visibility.Collapsed;
                return;
            }

            ddayDate = date;
            int days = (date - today).Days;
            var title = (memo.Text ?? "").Trim().Split('\n')[0].Trim();
            if (title.Length > 14) title = title.Substring(0, 14) + "…";
            var label = (days == 0 ? "D-DAY" : "D-" + days) + (title.Length > 0 ? "  " + title : "");
            DDayChip.Content = new TextBlock { Text = label, TextTrimming = TextTrimming.CharacterEllipsis };
            DDayChip.Visibility = Visibility.Visible;
        }

        private Border CreateCell(DateTime date)
        {
            double scale = Settings.FontScale;
            var memo = controller.Store.GetMemo(date);
            var holiday = Settings.ShowHolidays ? Holidays.Get(date) : null;
            bool isToday = date == today;
            bool red = holiday != null || (memo != null && memo.Holiday) || date.DayOfWeek == DayOfWeek.Sunday;

            var number = Ui.Text(date.Day.ToString(), 12.5 * scale,
                isToday ? "AccentText" : red ? "Sunday" : date.DayOfWeek == DayOfWeek.Saturday ? "Saturday" : "Text");
            number.FontWeight = isToday ? FontWeights.Bold : FontWeights.SemiBold;
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.VerticalAlignment = VerticalAlignment.Center;

            var badge = new Border
            {
                Width = 22 * scale, Height = 22 * scale, CornerRadius = new CornerRadius(Settings.RoundedCorners ? 11 * scale : 0), Child = number,
            };
            if (isToday) badge.SetResourceReference(Border.BackgroundProperty, "Accent");

            var head = new DockPanel();
            DockPanel.SetDock(badge, Dock.Left);
            head.Children.Add(badge);

            // 음력은 초하루와 보름만 표시해 화면을 단순하게 유지 (전체는 툴팁)
            int lunarMonth, lunarDay;
            bool leap;
            bool hasLunar = Holidays.TryGetLunar(date, out lunarMonth, out lunarDay, out leap);
            var lunarText = hasLunar ? "음 " + (leap ? "윤" : "") + lunarMonth + "." + lunarDay : null;
            if (Settings.ShowLunar && hasLunar && (lunarDay == 1 || lunarDay == 15))
            {
                var lunar = Ui.Text(lunarText, 9.5 * scale, "TextMuted");
                lunar.VerticalAlignment = VerticalAlignment.Center;
                lunar.Margin = new Thickness(0, 0, 3, 0);
                DockPanel.SetDock(lunar, Dock.Right);
                head.Children.Add(lunar);
            }

            var name = Ui.Text(holiday ?? "", 10.5 * scale, "Sunday");
            name.TextTrimming = TextTrimming.CharacterEllipsis;
                        name.VerticalAlignment = VerticalAlignment.Center;
            name.Margin = new Thickness(3, 0, 4, 0);
            head.Children.Add(name);

            var body = new DockPanel();
            DockPanel.SetDock(head, Dock.Top);
            body.Children.Add(head);

            var text = memo == null ? "" : (memo.Text ?? "").Trim();
            if (text.Length > 0)
            {
                var content = Ui.Text(text, 11.5 * scale, "Text");
                content.TextWrapping = TextWrapping.Wrap;
                content.TextTrimming = TextTrimming.CharacterEllipsis;
                var bar = new Border
                {
                    BorderThickness = new Thickness(2.5, 0, 0, 0),
                    Padding = new Thickness(5, 0, 0, 0),
                    Margin = new Thickness(3, 3, 0, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = content,
                };
                if (string.IsNullOrEmpty(memo.Color)) bar.SetResourceReference(Border.BorderBrushProperty, "Accent");
                else bar.BorderBrush = Theme.Frozen(Theme.Parse(memo.Color, Colors.Gray));
                body.Children.Add(bar);
            }
            else
            {
                body.Children.Add(new Border());
            }

            var cell = new Border { Child = body, Tag = date, ClipToBounds = true };
            cell.SetResourceReference(StyleProperty, isToday ? "TodayCell" : "DayCell");
            if (date.Month != month.Month) body.Opacity = 0.35;
            if (Settings.ShowGridLines)
            {
                cell.Margin = new Thickness(0);
                cell.CornerRadius = new CornerRadius(0);
                cell.BorderThickness = new Thickness(0, 1, 0, 0);
                cell.SetResourceReference(Border.BorderBrushProperty, "Line");
            }

            if (holiday != null || text.Length > 0)
            {
                var tip = date.ToString("M월 d일") + " (" + DayNames[(int)date.DayOfWeek] + ")";
                if (Settings.ShowLunar && hasLunar) tip += " · " + lunarText;
                if (holiday != null) tip += "\n" + holiday;
                if (text.Length > 0) tip += "\n\n" + text;
                cell.ToolTip = new TextBlock { Text = tip };
            }

            cell.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount != 2) return;
                e.Handled = true;
                controller.OpenMemo(date);
            };
            return cell;
        }
    }
}
