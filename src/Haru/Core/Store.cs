using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace Haru.Core
{
    /// <summary>
    /// 포터블 저장소. exe 옆 data 폴더에 JSON 으로 저장한다.
    /// 쓰기는 tmp 파일 작성 후 교체(직전본은 .bak), 읽기는 손상 시 .bak 으로 복구.
    /// </summary>
    public sealed class Store
    {
        private const string SettingsFile = "settings.json";
        private const string MemosFile = "memos.json";
        private const string NotesFile = "notes.json";

        public string DataDir { get; }
        public Settings Settings { get; private set; }
        public Dictionary<string, DayMemo> Memos { get; private set; }
        public List<StickyNote> Notes { get; private set; }

        /// <summary>손상되어 따로 보관한 파일 목록 (사용자에게 알림용).</summary>
        public List<string> Quarantined { get; } = new List<string>();

        public Store(string dataDir)
        {
            DataDir = dataDir;
            Directory.CreateDirectory(dataDir);
            Settings = Load<Settings>(SettingsFile) ?? new Settings();
            Settings.Normalize();
            Memos = Load<Dictionary<string, DayMemo>>(MemosFile) ?? new Dictionary<string, DayMemo>();
            Notes = Load<List<StickyNote>>(NotesFile) ?? new List<StickyNote>();
        }

        /// <summary>exe 폴더에 쓸 수 없으면(Program Files 등) %APPDATA%\Haru 사용.</summary>
        public static string ResolveDataDir(string exeDir)
        {
            var portable = Path.Combine(exeDir, "data");
            try
            {
                Directory.CreateDirectory(portable);
                var probe = Path.Combine(portable, ".write-test");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return portable;
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Haru");
        }

        public static string Key(DateTime date)
        {
            return date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static bool TryParseKey(string key, out DateTime date)
        {
            return DateTime.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        public DayMemo GetMemo(DateTime date)
        {
            DayMemo memo;
            return Memos.TryGetValue(Key(date), out memo) ? memo : null;
        }

        public void SetMemo(DateTime date, DayMemo memo)
        {
            if (memo == null || memo.IsEmpty()) Memos.Remove(Key(date));
            else Memos[Key(date)] = memo;
        }

        /// <summary>오늘 이후 가장 가까운 D-Day.</summary>
        public bool TryGetNextDDay(DateTime today, out DateTime date, out DayMemo memo)
        {
            date = DateTime.MaxValue;
            memo = null;
            foreach (var pair in Memos)
            {
                DateTime d;
                if (pair.Value == null || !pair.Value.DDay || !TryParseKey(pair.Key, out d)) continue;
                if (d >= today.Date && d < date) { date = d; memo = pair.Value; }
            }
            return memo != null;
        }

        public void SaveSettings() { Save(SettingsFile, Settings); }
        public void SaveMemos() { Save(MemosFile, Memos); }
        public void SaveNotes() { Save(NotesFile, Notes); }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        }

        private T Load<T>(string name) where T : class
        {
            var path = Path.Combine(DataDir, name);
            T value;
            if (TryRead(path, out value)) return value;

            // 원본이 없거나 손상됨 -> 직전 백업
            T backup;
            bool hasBackup = TryRead(path + ".bak", out backup);
            if (File.Exists(path))
            {
                // 빈 데이터로 덮어쓰지 않도록 손상 파일은 따로 보관
                var aside = path + ".corrupt-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                File.Move(path, aside);
                Quarantined.Add(aside);
            }
            return hasBackup ? backup : null;
        }

        private static bool TryRead<T>(string path, out T value) where T : class
        {
            value = null;
            if (!File.Exists(path)) return false;
            // 잠김/권한 문제(IOException)는 그대로 던진다: 덮어쓰면 데이터가 사라진다.
            var json = File.ReadAllText(path, Encoding.UTF8);
            // 형식 오류의 예외 종류가 제각각이라 모두 '손상'으로 본다 (원본은 따로 보관됨)
            try { value = Serializer().Deserialize<T>(json); }
            catch (Exception) { return false; }
            return value != null;
        }

        private void Save(string name, object value)
        {
            Directory.CreateDirectory(DataDir);
            var path = Path.Combine(DataDir, name);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, Serializer().Serialize(value), new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, path + ".bak");
            else File.Move(tmp, path);
        }
    }
}
