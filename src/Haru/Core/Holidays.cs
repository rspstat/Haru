using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Haru.Core
{
    /// <summary>한국 공휴일(대체공휴일 포함)과 음력. 외부 데이터 없이 계산한다.</summary>
    public static class Holidays
    {
        private enum Substitute { None, Weekend, SundayOnly }

        private sealed class Entry
        {
            public DateTime Date;
            public string Name;
            public Substitute Rule;
            public DateTime BlockEnd;   // 연휴의 마지막 날: 대체공휴일 탐색 시작점
        }

        private static readonly KoreanLunisolarCalendar Lunar = new KoreanLunisolarCalendar();
        private static readonly Dictionary<int, Dictionary<DateTime, string>> Cache =
            new Dictionary<int, Dictionary<DateTime, string>>();

        public static string Get(DateTime date)
        {
            string name;
            return ForYear(date.Year).TryGetValue(date.Date, out name) ? name : null;
        }

        public static IReadOnlyDictionary<DateTime, string> ForYear(int year)
        {
            Dictionary<DateTime, string> result;
            if (!Cache.TryGetValue(year, out result)) Cache[year] = result = Build(year);
            return result;
        }

        public static bool TryGetLunar(DateTime date, out int month, out int day, out bool leap)
        {
            month = day = 0;
            leap = false;
            if (date < Lunar.MinSupportedDateTime || date > Lunar.MaxSupportedDateTime) return false;
            int year = Lunar.GetYear(date);
            int raw = Lunar.GetMonth(date);
            int leapMonth = Lunar.GetLeapMonth(year);   // 윤달의 순번(1~13), 없으면 0
            leap = leapMonth > 0 && raw == leapMonth;
            month = leapMonth > 0 && raw >= leapMonth ? raw - 1 : raw;
            day = Lunar.GetDayOfMonth(date);
            return true;
        }

        private static DateTime? FromLunar(int year, int month, int day)
        {
            if (year <= Lunar.MinSupportedDateTime.Year || year >= Lunar.MaxSupportedDateTime.Year) return null;
            int leapMonth = Lunar.GetLeapMonth(year);
            int raw = leapMonth > 0 && month >= leapMonth ? month + 1 : month;
            return Lunar.ToDateTime(year, raw, day, 0, 0, 0, 0);
        }

        private static Dictionary<DateTime, string> Build(int year)
        {
            var list = new List<Entry>();

            Action<DateTime, string, Substitute> add = (date, name, rule) =>
                list.Add(new Entry { Date = date, Name = name, Rule = rule, BlockEnd = date });
            Action<int, int, string, Substitute> solar = (m, d, name, rule) =>
                add(new DateTime(year, m, d), name, rule);
            // 대체공휴일이 도입된 연도부터 적용
            Func<int, Substitute> weekendSince = since => year >= since ? Substitute.Weekend : Substitute.None;

            solar(1, 1, "신정", Substitute.None);
            solar(3, 1, "삼일절", weekendSince(2021));
            if (year >= 2026) solar(5, 1, "노동절", Substitute.Weekend);
            solar(5, 5, "어린이날", weekendSince(2014));
            solar(6, 6, "현충일", Substitute.None);
            if (year >= 2026 || year <= 2007) solar(7, 17, "제헌절", weekendSince(2026));
            solar(8, 15, "광복절", weekendSince(2021));
            solar(10, 3, "개천절", weekendSince(2021));
            solar(10, 9, "한글날", weekendSince(2021));
            solar(12, 25, "성탄절", weekendSince(2023));

            var buddha = FromLunar(year, 4, 8);
            if (buddha.HasValue) add(buddha.Value, "부처님오신날", weekendSince(2023));

            foreach (var feast in new[] { new { Month = 1, Day = 1, Name = "설날" }, new { Month = 8, Day = 15, Name = "추석" } })
            {
                var main = FromLunar(year, feast.Month, feast.Day);
                if (!main.HasValue) continue;
                var rule = year >= 2014 ? Substitute.SundayOnly : Substitute.None;
                for (int offset = -1; offset <= 1; offset++)
                {
                    list.Add(new Entry
                    {
                        Date = main.Value.AddDays(offset),
                        Name = offset == 0 ? feast.Name : feast.Name + " 연휴",
                        Rule = rule,
                        BlockEnd = main.Value.AddDays(1),
                    });
                }
            }

            // 확정된 선거일 (그 밖의 임시공휴일은 메모의 '휴일' 표시로 지정)
            if (year == 2026) solar(6, 3, "지방선거", Substitute.None);
            if (year == 2028) solar(4, 12, "국회의원선거", Substitute.None);

            var result = list.GroupBy(e => e.Date)
                             .ToDictionary(g => g.Key, g => string.Join("·", g.Select(e => e.Name)));

            // 주말 또는 다른 공휴일과 겹치면 날짜당 대체공휴일 하루
            foreach (var day in list.GroupBy(e => e.Date).OrderBy(g => g.Key))
            {
                var eligible = day.FirstOrDefault(e =>
                    (e.Rule == Substitute.Weekend && (IsWeekend(e.Date) || day.Count() > 1)) ||
                    (e.Rule == Substitute.SundayOnly && (e.Date.DayOfWeek == DayOfWeek.Sunday || day.Count() > 1)));
                if (eligible == null) continue;

                var next = eligible.BlockEnd.AddDays(1);
                while (IsWeekend(next) || result.ContainsKey(next)) next = next.AddDays(1);
                result[next] = "대체공휴일";
            }

            return result;
        }

        private static bool IsWeekend(DateTime d)
        {
            return d.DayOfWeek == DayOfWeek.Saturday || d.DayOfWeek == DayOfWeek.Sunday;
        }
    }
}
