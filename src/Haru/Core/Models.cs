using System;

namespace Haru.Core
{
    /// <summary>data/settings.json</summary>
    public sealed class Settings
    {
        public const double MinOpacity = 0.15;

        public string Theme { get; set; } = "system";      // system | light | dark
        public string Accent { get; set; } = "#4F7CFF";
        public string Background { get; set; } = "";        // "" = 테마 기본색
        public double Opacity { get; set; } = 0.88;         // 달력 배경
        public double NoteOpacity { get; set; } = 1.0;      // 스티커 메모 배경
        public double FontScale { get; set; } = 1.0;
        public bool WeekStartsMonday { get; set; }
        public bool ShowLunar { get; set; } = true;
        public bool ShowHolidays { get; set; } = true;
        public bool ShowGridLines { get; set; }
        public bool RoundedCorners { get; set; } = true;    // false = 직사각형 창
        public bool AlwaysOnTop { get; set; }
        public bool Locked { get; set; }

        // 사용자가 마지막으로 조정한 스티커 메모 배치. 새 메모가 이 값을 따른다.
        public bool NoteFloating { get; set; }              // false = 달력 옆에 도킹
        public double NoteLeft { get; set; }
        public double NoteTop { get; set; }
        public double NoteWidth { get; set; }               // 0 = 기본 너비
        public double NoteHeight { get; set; }              // 0 = 달력 높이

        public bool HasBounds { get; set; }
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; } = 760;
        public double Height { get; set; } = 600;

        /// <summary>손으로 고친 JSON 의 범위 밖 값을 보정.</summary>
        public void Normalize()
        {
            if (Theme != "light" && Theme != "dark") Theme = "system";
            if (string.IsNullOrEmpty(Accent)) Accent = "#4F7CFF";
            if (Background == null) Background = "";
            Opacity = Clamp(Opacity, MinOpacity, 1);
            NoteOpacity = Clamp(NoteOpacity, 0.4, 1);
            FontScale = Clamp(FontScale, 0.8, 1.5);
        }

        private static double Clamp(double v, double min, double max)
        {
            return double.IsNaN(v) ? max : Math.Max(min, Math.Min(max, v));
        }
    }

    /// <summary>data/memos.json 의 값. 키는 yyyy-MM-dd.</summary>
    public sealed class DayMemo
    {
        public string Text { get; set; } = "";
        public string Color { get; set; } = "";   // "" = 강조색
        public bool DDay { get; set; }
        public bool Holiday { get; set; }         // 임시공휴일, 휴가 등 직접 지정

        public bool IsEmpty()
        {
            return string.IsNullOrWhiteSpace(Text) && !DDay && !Holiday;
        }
    }

    /// <summary>data/notes.json 의 항목.</summary>
    public sealed class StickyNote
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Text { get; set; } = "";
        public string Color { get; set; } = Theme.CalendarColor;
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; } = NoteLayout.DefaultWidth;
        public double Height { get; set; } = 270;
        public bool Topmost { get; set; }
        public bool Open { get; set; } = true;

        public string Title()
        {
            var line = Markdown.FirstLine(Text);
            if (line.Length == 0) return "(빈 메모)";
            return line.Length > 24 ? line.Substring(0, 24) + "…" : line;
        }
    }
}
