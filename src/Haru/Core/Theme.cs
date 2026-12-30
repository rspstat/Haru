using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Haru.Core
{
    /// <summary>라이트/다크 팔레트. 모든 색은 DynamicResource 키로 노출한다.</summary>
    public static class Theme
    {
        public static readonly string[] Accents =
        {
            "#4F7CFF", "#7C5CFC", "#E8548C", "#E5624C", "#E8930C", "#2FA86B", "#1397AA", "#6B7280",
        };

        public const string CalendarColor = "calendar";     // 달력 배경색·투명도를 따르는 메모
        public static readonly string[] NoteColors = { CalendarColor, "yellow", "pink", "green", "blue", "purple", "gray" };

        public static bool IsDark { get; private set; }
        public static bool Rounded { get; private set; } = true;

        public static void Apply(Settings settings)
        {
            IsDark = settings.Theme == "dark" || (settings.Theme == "system" && SystemUsesDark());
            Rounded = settings.RoundedCorners;
            var resources = Application.Current.Resources;
            foreach (var pair in Palette(IsDark, settings.Accent)) resources[pair.Key] = pair.Value;

            // 직사각형 모드: 항목을 지우면 Controls.xaml 의 둥근 기본값으로 돌아간다
            foreach (var key in new[] { "ControlRadius", "ItemRadius", "PopupRadius", "BoxRadius", "SwitchRadius", "KnobRadius",
                                        "SwatchRadius", "TrackRadius" })
            {
                if (settings.RoundedCorners) resources.Remove(key);
                else resources[key] = new CornerRadius(0);
            }
        }

        public static Dictionary<string, Brush> Palette(bool dark, string accentHex)
        {
            var accent = Parse(accentHex, Parse(Accents[0], Colors.RoyalBlue));
            var p = new Dictionary<string, Brush>();
            Action<string, string> add = (key, hex) => p[key] = Frozen(Parse(hex, Colors.Magenta));

            add("Surface", dark ? "#202125" : "#FFFFFF");
            add("Popup", dark ? "#292A2F" : "#FFFFFF");
            add("Input", dark ? "#2D2F35" : "#F3F4F6");
            add("Text", dark ? "#F2F3F5" : "#1B1D22");
            add("TextSub", dark ? "#B6BBC6" : "#565D6B");
            add("TextMuted", dark ? "#7C8391" : "#959CA9");
            add("Line", dark ? "#1FFFFFFF" : "#16000000");
            add("CodeBg", dark ? "#18FFFFFF" : "#12000000");    // 반투명: 어떤 메모 배경 위에서도 보인다
            add("Hover", dark ? "#16FFFFFF" : "#0D000000");
            add("Sunday", dark ? "#FF7276" : "#E0393F");
            add("Saturday", dark ? "#74A4FF" : "#2F6FE4");

            p["Accent"] = Frozen(accent);
            p["AccentSoft"] = Frozen(Color.FromArgb(dark ? (byte)0x30 : (byte)0x1C, accent.R, accent.G, accent.B));
            p["AccentText"] = Frozen(IsBright(accent) ? Color.FromRgb(0x14, 0x15, 0x18) : Colors.White);
            return p;
        }

        /// <summary>달력 카드의 배경색 (투명도 제외).</summary>
        public static Color CalendarBackground(Settings settings)
        {
            var fallback = IsDark ? Color.FromRgb(0x20, 0x21, 0x25) : Colors.White;
            return Parse(settings.Background, fallback);
        }

        public static Color NoteColor(string name, bool dark)
        {
            string hex;
            switch (name)
            {
                case "pink": hex = dark ? "#4B2C37" : "#FFDCE5"; break;
                case "green": hex = dark ? "#27432F" : "#DAF3D6"; break;
                case "blue": hex = dark ? "#243A55" : "#D9EAFF"; break;
                case "purple": hex = dark ? "#382F55" : "#EADFFF"; break;
                case "gray": hex = dark ? "#2C2D32" : "#F4F4F2"; break;
                default: hex = dark ? "#4A4222" : "#FFF2B8"; break;
            }
            return Parse(hex, Colors.LightYellow);
        }

        public static Color Parse(string hex, Color fallback)
        {
            if (string.IsNullOrEmpty(hex)) return fallback;
            try { return (Color)ColorConverter.ConvertFromString(hex); }
            catch (FormatException) { return fallback; }
        }

        public static bool IsBright(Color c)
        {
            return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 160;
        }

        public static SolidColorBrush Frozen(Color color)
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            return brush;
        }

        private static bool SystemUsesDark()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
            {
                var value = key?.GetValue("AppsUseLightTheme");
                return value is int && (int)value == 0;
            }
        }
    }
}
