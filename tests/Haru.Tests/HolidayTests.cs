using System;
using System.Linq;
using Haru.Core;
using Xunit;

namespace Haru.Tests
{
    public class HolidayTests
    {
        private static string[] Substitutes(int year)
        {
            return Holidays.ForYear(year).Where(p => p.Value == "대체공휴일")
                           .Select(p => p.Key.ToString("MM-dd")).OrderBy(x => x).ToArray();
        }

        [Fact]
        public void Substitutes_2027()
        {
            Assert.Equal(new[] { "02-09", "05-03", "07-19", "08-16", "10-04", "10-11", "12-27" }, Substitutes(2027));
        }

        [Fact]
        public void Substitutes_2026()
        {
            // 삼일절(일), 부처님오신날(일), 광복절(토), 개천절(토)
            Assert.Equal(new[] { "03-02", "05-25", "08-17", "10-05" }, Substitutes(2026));
        }

        [Fact]
        public void Overlap_2028_ChuseokAndFoundationDay()
        {
            Assert.Equal("개천절·추석", Holidays.Get(new DateTime(2028, 10, 3)));
            Assert.Equal("대체공휴일", Holidays.Get(new DateTime(2028, 10, 5)));
        }

        [Fact]
        public void Overlap_2025_ChildrensDayAndBuddha()
        {
            Assert.Equal("대체공휴일", Holidays.Get(new DateTime(2025, 5, 6)));
        }

        [Theory]
        [InlineData(2027, 2, 7, "설날")]
        [InlineData(2027, 9, 15, "추석")]
        [InlineData(2027, 5, 13, "부처님오신날")]
        public void LunarHolidays(int y, int m, int d, string name)
        {
            Assert.Equal(name, Holidays.Get(new DateTime(y, m, d)));
        }

        [Fact]
        public void LunarDate()
        {
            int month, day;
            bool leap;
            Assert.True(Holidays.TryGetLunar(new DateTime(2027, 2, 7), out month, out day, out leap));
            Assert.Equal((1, 1, false), (month, day, leap));
        }

        [Fact]
        public void LunarOutOfRange_DoesNotThrow()
        {
            int month, day;
            bool leap;
            Assert.False(Holidays.TryGetLunar(new DateTime(2090, 1, 1), out month, out day, out leap));
            Assert.Equal("신정", Holidays.Get(new DateTime(2090, 1, 1)));
        }
    }
}
