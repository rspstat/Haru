using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Haru.Core;
using Haru.Interop;

namespace Haru.Views
{
    /// <summary>설정 창. 확인 버튼 없이 바로 적용한다.</summary>
    public partial class SettingsWindow : Window
    {
        private readonly AppController controller;
        private bool loading;

        private Settings Settings { get { return controller.Settings; } }

        public SettingsWindow(AppController controller)
        {
            this.controller = controller;
            InitializeComponent();

            Load();
            SourceInitialized += (s, e) => ApplyTheme();
            ThemeSystem.Checked += (s, e) => Change(() => Settings.Theme = "system");
            ThemeLight.Checked += (s, e) => Change(() => Settings.Theme = "light");
            ThemeDark.Checked += (s, e) => Change(() => Settings.Theme = "dark");
            OpacitySlider.ValueChanged += (s, e) => Change(() => Settings.Opacity = 1 - e.NewValue / 100);
            NoteOpacitySlider.ValueChanged += (s, e) => Change(() => Settings.NoteOpacity = 1 - e.NewValue / 100);
            FontSlider.ValueChanged += (s, e) => Change(() => Settings.FontScale = e.NewValue / 100);
            Bind(RoundedBox, v => Settings.RoundedCorners = v);
            Bind(LunarBox, v => Settings.ShowLunar = v);
            Bind(HolidayBox, v => Settings.ShowHolidays = v);
            Bind(GridBox, v => Settings.ShowGridLines = v);
            Bind(MondayBox, v => Settings.WeekStartsMonday = v);
            Bind(TopBox, v => Settings.AlwaysOnTop = v);
            Bind(LockBox, v => Settings.Locked = v);
            Bind(AutoStartBox, AutoStart.Set);
            FolderButton.Click += (s, e) => controller.OpenDataFolder();
        }

        /// <summary>설정이 어디서 바뀌든(우클릭 메뉴 포함) 화면을 다시 맞춘다.</summary>
        public void ApplyTheme()
        {
            WindowTricks.SetDarkTitleBar(this, Theme.IsDark);
            WindowTricks.SetRoundedCorners(this, Settings.RoundedCorners);
            Load();
        }

        private void Load()
        {
            loading = true;
            ThemeSystem.IsChecked = Settings.Theme == "system";
            ThemeLight.IsChecked = Settings.Theme == "light";
            ThemeDark.IsChecked = Settings.Theme == "dark";
            OpacitySlider.Value = (1 - Settings.Opacity) * 100;
            NoteOpacitySlider.Value = (1 - Settings.NoteOpacity) * 100;
            FontSlider.Value = Settings.FontScale * 100;
            RoundedBox.IsChecked = Settings.RoundedCorners;
            LunarBox.IsChecked = Settings.ShowLunar;
            HolidayBox.IsChecked = Settings.ShowHolidays;
            GridBox.IsChecked = Settings.ShowGridLines;
            MondayBox.IsChecked = Settings.WeekStartsMonday;
            TopBox.IsChecked = Settings.AlwaysOnTop;
            LockBox.IsChecked = Settings.Locked;
            AutoStartBox.IsChecked = AutoStart.IsEnabled();
            UpdateLabels();

            AccentHost.Content = Ui.ColorRow(Theme.Accents, () => Settings.Accent,
                hex => Change(() => Settings.Accent = hex), Colors.RoyalBlue);
            BackgroundHost.Content = Ui.ColorRow(Ui.Backgrounds, () => Settings.Background,
                hex => Change(() => Settings.Background = hex),
                Theme.IsDark ? Color.FromRgb(0x20, 0x21, 0x25) : Colors.White);

            DataPath.Text = controller.Store.DataDir;
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            VersionText.Text = "Haru " + version.Major + "." + version.Minor;
            loading = false;
        }

        private void Bind(ToggleButton box, Action<bool> apply)
        {
            RoutedEventHandler handler = (s, e) => Change(() => apply(box.IsChecked == true));
            box.Checked += handler;
            box.Unchecked += handler;
        }

        private void Change(Action apply)
        {
            if (loading) return;
            apply();
            controller.SettingsChanged();
            UpdateLabels();
        }

        private void UpdateLabels()
        {
            OpacityValue.Text = Math.Round(OpacitySlider.Value) + "%";
            NoteOpacityValue.Text = Math.Round(NoteOpacitySlider.Value) + "%";
            FontValue.Text = Math.Round(FontSlider.Value) + "%";
        }
    }
}
