using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Haru.Core;

namespace Haru.Views
{
    /// <summary>우클릭 메뉴. 상태를 반영하도록 열 때마다 새로 만든다.</summary>
    internal static class Menus
    {
        public static ContextMenu Calendar(AppController c, DateTime? date)
        {
            var s = c.Settings;
            var menu = new ContextMenu();

            if (date.HasValue)
            {
                var day = date.Value;
                var hasMemo = c.Store.GetMemo(day) != null;
                menu.Items.Add(Item(day.ToString("M월 d일") + (hasMemo ? " 메모 편집" : " 메모 추가"), () => c.OpenMemo(day)));
                if (hasMemo) menu.Items.Add(Item("이 날짜 메모 삭제", () => ConfirmDeleteMemo(c, day)));
                menu.Items.Add(new Separator());
            }

            menu.Items.Add(Item("새 스티커 메모", () => c.NewNote()));
            menu.Items.Add(NotesMenu(c));
            menu.Items.Add(new Separator());

            var theme = Item("테마", null);
            foreach (var option in new[] { new[] { "system", "시스템 설정" }, new[] { "light", "라이트" }, new[] { "dark", "다크" } })
            {
                var value = option[0];
                theme.Items.Add(Check(option[1], s.Theme == value, () => { s.Theme = value; c.SettingsChanged(); }));
            }
            menu.Items.Add(theme);

            var colors = Item("색상", null);
            colors.Items.Add(Panel("강조색", Ui.ColorRow(Theme.Accents, () => s.Accent,
                hex => { s.Accent = hex; c.SettingsChanged(); }, Colors.RoyalBlue)));
            colors.Items.Add(Panel("배경색", Ui.ColorRow(Ui.Backgrounds, () => s.Background,
                hex => { s.Background = hex; c.SettingsChanged(); }, Theme.IsDark ? Color.FromRgb(0x20, 0x21, 0x25) : Colors.White)));
            menu.Items.Add(colors);

            var slider = new Slider
            {
                Minimum = 0, Maximum = (1 - Settings.MinOpacity) * 100, Value = (1 - s.Opacity) * 100,
                Width = 170, IsMoveToPointEnabled = true,
            };
            slider.ValueChanged += (sender, e) => { s.Opacity = 1 - e.NewValue / 100; c.SettingsChanged(); };
            menu.Items.Add(Panel("투명도", slider));

            var view = Item("보기", null);
            view.Items.Add(Check("음력", s.ShowLunar, () => { s.ShowLunar = !s.ShowLunar; c.SettingsChanged(); }));
            view.Items.Add(Check("공휴일", s.ShowHolidays, () => { s.ShowHolidays = !s.ShowHolidays; c.SettingsChanged(); }));
            view.Items.Add(Check("격자선", s.ShowGridLines, () => { s.ShowGridLines = !s.ShowGridLines; c.SettingsChanged(); }));
            view.Items.Add(Check("월요일부터 시작", s.WeekStartsMonday, () => { s.WeekStartsMonday = !s.WeekStartsMonday; c.SettingsChanged(); }));
            menu.Items.Add(view);
            menu.Items.Add(new Separator());

            menu.Items.Add(Check("항상 위에 표시", s.AlwaysOnTop, () => { s.AlwaysOnTop = !s.AlwaysOnTop; c.SettingsChanged(); }));
            menu.Items.Add(Check("위치·크기 잠금", s.Locked, () => { s.Locked = !s.Locked; c.SettingsChanged(); }));
            menu.Items.Add(AutoStartItem(c));
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("설정…", c.OpenSettings));
            menu.Items.Add(Item("최소화", c.Minimize));
            menu.Items.Add(Item("종료", c.Exit));
            return menu;
        }

        public static ContextMenu Tray(AppController c)
        {
            var menu = new ContextMenu();
            menu.Items.Add(Item(c.IsMinimized ? "달력 보이기" : "최소화", c.ToggleVisibility));
            menu.Items.Add(Item("새 스티커 메모", () => c.NewNote()));
            menu.Items.Add(NotesMenu(c));
            menu.Items.Add(new Separator());
            menu.Items.Add(AutoStartItem(c));
            menu.Items.Add(Item("설정…", c.OpenSettings));
            menu.Items.Add(Item("종료", c.Exit));
            return menu;
        }

        private static MenuItem AutoStartItem(AppController c)
        {
            bool enabled = AutoStart.IsEnabled();
            return Check("윈도우 시작 시 자동 실행", enabled, () => { AutoStart.Set(!enabled); c.SettingsChanged(); });
        }

        private static MenuItem NotesMenu(AppController c)
        {
            var root = Item("스티커 메모 목록", null);
            if (c.Store.Notes.Count == 0)
            {
                root.Items.Add(new MenuItem { Header = "메모가 없습니다", IsEnabled = false });
                return root;
            }

            foreach (var note in c.Store.Notes.AsEnumerable().Reverse())
            {
                var target = note;
                // TextBlock: 메모의 '_' 가 단축키 표시로 해석되지 않게 한다
                var item = new MenuItem { Header = new TextBlock { Text = note.Title() }, IsChecked = note.Open };
                item.Click += (s, e) => c.ShowNote(target, true);
                root.Items.Add(item);
            }
            root.Items.Add(new Separator());
            root.Items.Add(Item("모두 보이기", c.ShowAllNotes));
            root.Items.Add(Item("모두 숨기기", c.HideAllNotes));
            return root;
        }

        private static void ConfirmDeleteMemo(AppController c, DateTime date)
        {
            if (Dialog.Confirm(null, date.ToString("M월 d일") + " 메모를 삭제할까요?")) c.SetMemo(date, null);
        }

        private static MenuItem Item(string header, Action onClick)
        {
            var item = new MenuItem { Header = header };
            if (onClick != null) item.Click += (s, e) => onClick();
            return item;
        }

        private static MenuItem Check(string header, bool isChecked, Action onClick)
        {
            var item = Item(header, onClick);
            item.IsChecked = isChecked;
            return item;
        }

        /// <summary>슬라이더, 색 견본 등 컨트롤을 담는 메뉴 칸.</summary>
        private static MenuItem Panel(string label, FrameworkElement content)
        {
            var panel = new StackPanel { Margin = new Thickness(0, 2, 0, 2) };
            var title = Ui.Text(label, 11, "TextMuted");
            title.Margin = new Thickness(2, 0, 0, 4);
            panel.Children.Add(title);
            panel.Children.Add(content);
            var item = new MenuItem { Header = panel, StaysOpenOnClick = true };
            item.SetResourceReference(FrameworkElement.StyleProperty, "PanelMenuItem");
            return item;
        }
    }
}
