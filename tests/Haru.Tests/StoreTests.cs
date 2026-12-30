using System;
using System.IO;
using Haru.Core;
using Xunit;

namespace Haru.Tests
{
    public sealed class StoreTests : IDisposable
    {
        private readonly string dir = Path.Combine(Path.GetTempPath(), "haru-test-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }

        [Fact]
        public void RoundTrip()
        {
            var store = new Store(dir);
            store.SetMemo(new DateTime(2027, 1, 3), new DayMemo { Text = "회의 <10시>\n\"점심\"", DDay = true });
            store.Notes.Add(new StickyNote { Text = "장보기", Color = "green" });
            store.Settings.Theme = "dark";
            store.SaveMemos();
            store.SaveNotes();
            store.SaveSettings();

            var loaded = new Store(dir);
            Assert.Equal("회의 <10시>\n\"점심\"", loaded.GetMemo(new DateTime(2027, 1, 3)).Text);
            Assert.True(loaded.GetMemo(new DateTime(2027, 1, 3)).DDay);
            Assert.Equal("green", Assert.Single(loaded.Notes).Color);
            Assert.Equal("dark", loaded.Settings.Theme);
        }

        [Fact]
        public void EmptyMemoIsRemoved()
        {
            var store = new Store(dir);
            var date = new DateTime(2027, 1, 3);
            store.SetMemo(date, new DayMemo { Text = "a" });
            store.SetMemo(date, new DayMemo { Text = "  " });
            Assert.Null(store.GetMemo(date));
        }

        [Fact]
        public void CorruptFile_RecoversFromBackup_AndKeepsOriginal()
        {
            var store = new Store(dir);
            store.Notes.Add(new StickyNote { Text = "첫 저장" });
            store.SaveNotes();
            store.SaveNotes();   // 두 번째 저장에서 .bak 생성
            File.WriteAllText(Path.Combine(dir, "notes.json"), "{ broken");

            var loaded = new Store(dir);
            Assert.Equal("첫 저장", Assert.Single(loaded.Notes).Text);
            var aside = Assert.Single(loaded.Quarantined);
            Assert.Equal("{ broken", File.ReadAllText(aside));
        }

        [Fact]
        public void WrongType_IsTreatedAsCorrupt()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"Opacity\":\"abc\"}");
            var store = new Store(dir);
            Assert.Equal("system", store.Settings.Theme);
            Assert.Single(store.Quarantined);
        }

        [Fact]
        public void MissingSettingsFields_UseDefaults()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "settings.json"), "{\"Theme\":\"light\",\"Opacity\":0}");
            var settings = new Store(dir).Settings;
            Assert.Equal("light", settings.Theme);
            Assert.True(settings.ShowHolidays);
            Assert.Equal(Settings.MinOpacity, settings.Opacity);
        }

        [Fact]
        public void NextDDay_SkipsPast()
        {
            var store = new Store(dir);
            store.SetMemo(new DateTime(2026, 1, 1), new DayMemo { Text = "지남", DDay = true });
            store.SetMemo(new DateTime(2027, 3, 1), new DayMemo { Text = "나중", DDay = true });
            store.SetMemo(new DateTime(2027, 2, 1), new DayMemo { Text = "가까움", DDay = true });

            DateTime date;
            DayMemo memo;
            Assert.True(store.TryGetNextDDay(new DateTime(2026, 12, 30), out date, out memo));
            Assert.Equal("가까움", memo.Text);
        }
    }
}
