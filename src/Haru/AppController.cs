using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using Haru.Core;
using Haru.Interop;
using Haru.Views;
using Microsoft.Win32;

namespace Haru
{
    /// <summary>창의 수명주기와 저장 시점을 관리한다. 뷰는 여기를 통해서만 데이터를 바꾼다.</summary>
    public sealed class AppController
    {
        public Store Store { get; }
        public Settings Settings { get { return Store.Settings; } }
        public bool IsMinimized { get; private set; }

        private readonly Dictionary<string, StickyNoteWindow> noteWindows = new Dictionary<string, StickyNoteWindow>();
        private readonly Debouncer settingsSaver;
        private readonly Debouncer memoSaver;
        private readonly Debouncer noteSaver;

        private CalendarWindow calendar;
        private MemoEditorWindow editor;
        private SettingsWindow settingsWindow;
        private TrayIcon tray;
        private HwndSource messageSink;
        private uint taskbarCreated;
        private bool saveErrorShown;
        private Dictionary<StickyNoteWindow, RectangleF> followers;    // 달력을 옮기는 동안만 존재
        private RectangleF followFrom;

        public AppController(Store store)
        {
            Store = store;
            settingsSaver = new Debouncer(store.SaveSettings, OnSaveError);
            memoSaver = new Debouncer(store.SaveMemos, OnSaveError, 100);
            noteSaver = new Debouncer(store.SaveNotes, OnSaveError);
        }

        public void Start()
        {
            Theme.Apply(Settings);
            AutoStart.Refresh();
            tray = new TrayIcon(this);

            // 탐색기가 재시작되면 바탕화면에 붙인 창을 다시 만든다
            taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
            messageSink = new HwndSource(new HwndSourceParameters("Haru.Messages") { Width = 0, Height = 0, WindowStyle = 0 });
            messageSink.AddHook(OnMessage);

            SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
            ShowAll();

            if (Store.Quarantined.Count > 0)
                Dialog.Notice("손상된 데이터 파일이 있어 따로 보관하고, 가능한 경우 백업에서 복구했습니다.\n\n" +
                              string.Join("\n", Store.Quarantined));
        }

        // ── 표시 / 최소화 ────────────────────────────────────────────

        public void ShowAll()
        {
            IsMinimized = false;
            ShowCalendar();
            foreach (var note in Store.Notes.Where(n => n.Open).ToList()) ShowNote(note, false);
        }

        public void Minimize()
        {
            IsMinimized = true;
            editor?.Close();
            settingsWindow?.Close();
            calendar?.Hide();
            foreach (var window in noteWindows.Values) window.Hide();
            Flush();
        }

        public void ToggleVisibility()
        {
            if (IsMinimized) ShowAll();
            else Minimize();
        }

        private void ShowCalendar()
        {
            if (calendar == null)
            {
                var window = new CalendarWindow(this);
                window.Closed += (s, e) => { if (calendar == window) calendar = null; };
                calendar = window;
            }
            calendar.Show();
        }

        // ── 날짜 메모 ────────────────────────────────────────────────

        public void OpenMemo(DateTime date)
        {
            editor?.Close();    // 열려 있던 편집 내용은 저장하고 교체
            var window = new MemoEditorWindow(this, date.Date);
            window.Closed += (s, e) => { if (editor == window) editor = null; };
            editor = window;
            window.Show();
            window.Activate();
        }

        public void SetMemo(DateTime date, DayMemo memo)
        {
            Store.SetMemo(date, memo);
            calendar?.Render();
            memoSaver.Trigger();
        }

        // ── 스티커 메모 ──────────────────────────────────────────────

        public void NewNote(string color = null)
        {
            if (IsMinimized) ShowAll();

            var note = new StickyNote { Color = color ?? Theme.CalendarColor };
            PlaceNewNote(note);
            Store.Notes.Add(note);
            noteSaver.Trigger();
            ShowNote(note, true);
        }

        public IntPtr CalendarWindowHandle
        {
            get
            {
                return calendar != null && calendar.IsVisible ? new WindowInteropHelper(calendar).Handle : IntPtr.Zero;
            }
        }

        /// <summary>사용자가 메모를 옮기거나 크기를 바꾸면 다음 새 메모의 기준으로 저장.</summary>
        public void RememberNoteBounds(Rect window)
        {
            var area = CalendarBounds();
            var bounds = new RectangleF((float)window.X, (float)window.Y, (float)window.Width, (float)window.Height);

            // 달력에 붙어 있으면 좌표 대신 '도킹'으로 기억해 달력을 옮겨도 따라간다
            Settings.NoteFloating = !NoteLayout.IsDocked(bounds, area, WindowTricks.ShadowMargin);
            if (Settings.NoteFloating)
            {
                Settings.NoteLeft = window.X;
                Settings.NoteTop = window.Y;
            }
            Settings.NoteWidth = window.Width;
            Settings.NoteHeight = Math.Abs(window.Height - area.Height) <= 1.5 ? 0 : window.Height;
            SaveSettingsSoon();
        }

        private RectangleF CalendarBounds()
        {
            return calendar == null
                ? new RectangleF((float)Settings.Left, (float)Settings.Top, (float)Settings.Width, (float)Settings.Height)
                : new RectangleF((float)calendar.Left, (float)calendar.Top,
                    (float)(calendar.ActualWidth > 0 ? calendar.ActualWidth : calendar.Width),
                    (float)(calendar.ActualHeight > 0 ? calendar.ActualHeight : calendar.Height));
        }

        private void PlaceNewNote(StickyNote note)
        {
            float screenLeft = (float)SystemParameters.VirtualScreenLeft;
            var area = CalendarBounds();
            float width = Settings.NoteWidth > 0 ? (float)Settings.NoteWidth : NoteLayout.DefaultWidth;
            float height = Settings.NoteHeight > 0 ? (float)Settings.NoteHeight : area.Height;

            var target = Settings.NoteFloating && WindowTricks.IsOnScreen(Settings.NoteLeft, Settings.NoteTop, width, height)
                ? new RectangleF((float)Settings.NoteLeft, (float)Settings.NoteTop, width, height)
                : NoteLayout.Dock(area, width, height, WindowTricks.ShadowMargin, screenLeft);

            var open = Store.Notes.Where(n => n.Open)
                .Select(n => new RectangleF((float)n.Left, (float)n.Top, (float)n.Width, (float)n.Height))
                .ToList();
            target = NoteLayout.AvoidOverlap(target, open, WindowTricks.ShadowMargin, screenLeft);

            note.Left = target.X;
            note.Top = target.Y;
            note.Width = target.Width;
            note.Height = target.Height;
        }

        // ── 달력을 따라 움직이기 ─────────────────────────────────────

        /// <summary>달력 이동/크기 조절 시작: 열린 메모의 처음 자리를 기억한다.</summary>
        public void BeginCalendarChange()
        {
            followFrom = CalendarBounds();
            followers = noteWindows.Values.Where(w => w.IsVisible).ToDictionary(w => w, w => w.Bounds);
        }

        public void FollowCalendar()
        {
            if (followers == null) return;
            var to = CalendarBounds();
            foreach (var pair in followers) pair.Key.MoveTo(NoteLayout.Follow(pair.Value, followFrom, to));
        }

        /// <summary>손을 뗀 뒤: 화면 밖으로 나간 메모를 되돌리고, 기억해 둔 자리도 함께 옮긴다.</summary>
        public void EndCalendarChange()
        {
            if (followers == null) return;
            var to = CalendarBounds();
            if (to != followFrom)
            {
                var screen = new RectangleF(
                    (float)SystemParameters.VirtualScreenLeft, (float)SystemParameters.VirtualScreenTop,
                    (float)SystemParameters.VirtualScreenWidth, (float)SystemParameters.VirtualScreenHeight);
                foreach (var pair in followers)
                {
                    var target = NoteLayout.Follow(pair.Value, followFrom, to);
                    pair.Key.MoveTo(NoteLayout.KeepOnScreen(target, to, screen, WindowTricks.ShadowMargin));
                }

                if (Settings.NoteFloating)
                {
                    var spot = NoteLayout.Follow(new RectangleF(
                        (float)Settings.NoteLeft, (float)Settings.NoteTop,
                        Settings.NoteWidth > 0 ? (float)Settings.NoteWidth : NoteLayout.DefaultWidth,
                        Settings.NoteHeight > 0 ? (float)Settings.NoteHeight : followFrom.Height), followFrom, to);
                    Settings.NoteLeft = spot.X;
                    Settings.NoteTop = spot.Y;
                    SaveSettingsSoon();
                }
            }
            followers = null;
        }

        public void ShowNote(StickyNote note, bool activate)
        {
            StickyNoteWindow window;
            if (!noteWindows.TryGetValue(note.Id, out window))
            {
                var created = new StickyNoteWindow(this, note);
                created.Closed += (s, e) =>
                {
                    StickyNoteWindow current;
                    if (noteWindows.TryGetValue(note.Id, out current) && current == created) noteWindows.Remove(note.Id);
                };
                noteWindows[note.Id] = window = created;
            }

            if (!note.Open)
            {
                note.Open = true;
                noteSaver.Trigger();
            }
            window.Show();
            if (activate)
            {
                window.Activate();
                window.FocusBody();
            }
        }

        /// <summary>닫기: 내용이 있으면 보관하고, 비어 있으면 삭제.</summary>
        public void CloseNote(StickyNote note)
        {
            if (string.IsNullOrWhiteSpace(note.Text)) Store.Notes.Remove(note);
            else note.Open = false;
            CloseNoteWindow(note);
            noteSaver.Trigger();
        }

        public void DeleteNote(StickyNote note, Window owner)
        {
            if (!string.IsNullOrWhiteSpace(note.Text) &&
                !Dialog.Confirm(owner, "이 메모를 삭제할까요?\n\n" + note.Title()))
                return;
            Store.Notes.Remove(note);
            CloseNoteWindow(note);
            noteSaver.Trigger();
        }

        public void ShowAllNotes()
        {
            foreach (var note in Store.Notes.ToList()) ShowNote(note, true);
        }

        public void HideAllNotes()
        {
            foreach (var note in Store.Notes.Where(n => n.Open).ToList()) CloseNote(note);
        }

        public void NotesChanged()
        {
            noteSaver.Trigger();
        }

        private void CloseNoteWindow(StickyNote note)
        {
            StickyNoteWindow window;
            if (!noteWindows.TryGetValue(note.Id, out window)) return;
            noteWindows.Remove(note.Id);
            window.Close();
        }

        // ── 설정 ─────────────────────────────────────────────────────

        public void OpenSettings()
        {
            if (settingsWindow == null)
            {
                var window = new SettingsWindow(this);
                window.Closed += (s, e) => { if (settingsWindow == window) settingsWindow = null; };
                settingsWindow = window;
                window.Show();
            }
            settingsWindow.Activate();
        }

        /// <summary>모양/달력 설정 변경을 즉시 반영하고 저장.</summary>
        public void SettingsChanged()
        {
            Settings.Normalize();
            Theme.Apply(Settings);
            calendar?.ApplySettings();
            foreach (var window in noteWindows.Values) window.ApplyTheme();
            editor?.ApplyTheme();
            settingsWindow?.ApplyTheme();
            settingsSaver.Trigger();
        }

        /// <summary>창 위치처럼 화면 갱신이 필요 없는 변경.</summary>
        public void SaveSettingsSoon()
        {
            settingsSaver.Trigger();
        }

        public void OpenDataFolder()
        {
            Process.Start("explorer.exe", "\"" + Store.DataDir + "\"");
        }

        // ── 종료 / 시스템 이벤트 ─────────────────────────────────────

        public void Flush()
        {
            editor?.Commit();
            settingsSaver.Flush();
            memoSaver.Flush();
            noteSaver.Flush();
        }

        public void Exit()
        {
            Flush();
            SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
            messageSink?.Dispose();
            tray?.Dispose();
            Application.Current.Shutdown();
        }

        private void OnSaveError(Exception ex)
        {
            if (saveErrorShown) return;
            saveErrorShown = true;
            Dialog.Notice("저장에 실패했습니다. 다음 변경 때 다시 시도합니다.\n\n" + ex.Message);
        }

        private void OnSystemPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General || Settings.Theme != "system") return;
            Application.Current.Dispatcher.BeginInvoke(new Action(SettingsChanged));
        }

        private IntPtr OnMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != 0 && (uint)msg == taskbarCreated)
            {
                var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                timer.Tick += (s, e) => { timer.Stop(); RecreateDesktopWindows(); };
                timer.Start();
            }
            return IntPtr.Zero;
        }

        private void RecreateDesktopWindows()
        {
            var oldNotes = noteWindows.Values.ToList();
            noteWindows.Clear();
            foreach (var window in oldNotes) window.Close();

            var oldCalendar = calendar;
            calendar = null;
            oldCalendar?.Close();

            if (!IsMinimized) ShowAll();
        }
    }
}
