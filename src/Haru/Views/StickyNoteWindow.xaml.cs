using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Haru.Core;
using Haru.Interop;

namespace Haru.Views
{
    public partial class StickyNoteWindow : Window
    {
        private const string Placeholder =
            "-# 눌러서 메모 작성\n-# # 제목   **굵게**   *기울임*   - 목록   `코드`";

        private readonly AppController controller;
        private readonly StickyNote note;
        private bool boundsReady;
        private Rect boundsBeforeMove;

        private bool IsEditing { get { return Body.Visibility == Visibility.Visible; } }

        public StickyNoteWindow(AppController controller, StickyNote note)
        {
            this.controller = controller;
            this.note = note;
            InitializeComponent();

            Body.Text = note.Text ?? "";
            LoadBounds();
            ApplyTheme();
            UpdateTools();

            SourceInitialized += (s, e) =>
            {
                WindowTricks.AttachToDesktop(this);
                WindowTricks.DisableMaximize(this);
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(WndProc);
            };
            Loaded += (s, e) => boundsReady = true;
            LocationChanged += (s, e) => StoreBounds();
            SizeChanged += (s, e) =>
            {
                Body.MaxHeight = Math.Max(Body.MinHeight, ActualHeight * 0.45);
                StoreBounds();
            };
            Activated += (s, e) => UpdateTools();
            Deactivated += (s, e) =>
            {
                EndEdit();
                UpdateTools();
            };
            MouseEnter += (s, e) => UpdateTools();
            MouseLeave += (s, e) => UpdateTools();

            Body.TextChanged += (s, e) =>
            {
                note.Text = Body.Text;
                controller.NotesChanged();
                RenderPreview();
                FollowCaret();
            };
            // 링크와 가려진 스포일러는 스스로 클릭을 처리하므로 여기까지 오지 않는다
            PreviewScroll.MouseLeftButtonUp += (s, e) => BeginEdit();
            Bar.MouseLeftButtonDown += OnBarMouseDown;
            AddButton.Click += (s, e) => controller.NewNote(note.Color);
            CloseButton.Click += (s, e) => controller.CloseNote(note);
            DeleteButton.Click += (s, e) => controller.DeleteNote(note, this);
            ColorButton.Click += (s, e) => ColorPopup.IsOpen = true;
            PinButton.Click += (s, e) =>
            {
                note.Topmost = !note.Topmost;
                Topmost = note.Topmost;
                UpdateTools();
                controller.NotesChanged();
            };
            PreviewKeyDown += OnPreviewKeyDown;
        }

        /// <summary>입력칸을 열고 포커스를 준다.</summary>
        public void FocusBody()
        {
            BeginEdit();
        }

        public void ApplyTheme()
        {
            var settings = controller.Settings;
            if (note.Color == Theme.CalendarColor)
            {
                Ui.ApplyCalendarBackground(this, settings);
                Paper.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, "CardBg");
            }
            else
            {
                Resources.Clear();
                var paper = Theme.NoteColor(note.Color, Theme.IsDark);
                paper.A = (byte)Math.Round(settings.NoteOpacity * 255);
                Paper.Background = Theme.Frozen(paper);
            }
            Paper.CornerRadius = new CornerRadius(settings.RoundedCorners ? 18 : 0);
            Topmost = note.Topmost;
            Body.FontSize = 13.5 * settings.FontScale;
            BuildColorPanel();
            RenderPreview();
        }

        // ── 마크다운 보기 / 입력 ─────────────────────────────────────

        private void BeginEdit()
        {
            if (!IsEditing)
            {
                Body.Visibility = Visibility.Visible;
                Body.CaretIndex = Body.Text.Length;
                RenderPreview();
                Dispatcher.BeginInvoke(new Action(FollowCaret), DispatcherPriority.Loaded);
            }
            Body.Focus();
        }

        private void EndEdit()
        {
            if (!IsEditing) return;
            Body.Visibility = Visibility.Collapsed;
            Keyboard.ClearFocus();
            RenderPreview();
        }

        private void RenderPreview()
        {
            bool empty = string.IsNullOrWhiteSpace(Body.Text);
            Preview.Content = MarkdownView.Build(empty ? Placeholder : Body.Text, 13.5 * controller.Settings.FontScale);
        }

        /// <summary>입력 중인 줄이 결과 화면에서도 보이도록 따라 스크롤한다.</summary>
        private void FollowCaret()
        {
            if (!IsEditing) return;
            PreviewScroll.UpdateLayout();
            if (Body.CaretIndex >= Body.Text.TrimEnd().Length)
            {
                PreviewScroll.ScrollToEnd();
                return;
            }
            int line = Body.GetLineIndexFromCharacterIndex(Body.CaretIndex);
            if (line < 0 || Body.LineCount < 2) return;
            PreviewScroll.ScrollToVerticalOffset(PreviewScroll.ScrollableHeight * line / (Body.LineCount - 1));
        }

        private void OnPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.System && e.SystemKey == Key.F4)
            {
                e.Handled = true;
                controller.CloseNote(note);
                return;
            }
            bool ctrlEnter = e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (IsEditing && (e.Key == Key.Escape || ctrlEnter))
            {
                e.Handled = true;
                EndEdit();
            }
        }

        // ── 색 / 버튼 ───────────────────────────────────────────────

        private void BuildColorPanel()
        {
            ColorPanel.Children.Clear();
            foreach (var name in Theme.NoteColors)
            {
                var value = name;
                bool calendarColor = name == Theme.CalendarColor;
                var color = calendarColor
                    ? Theme.CalendarBackground(controller.Settings)
                    : Theme.NoteColor(name, Theme.IsDark);
                ColorPanel.Children.Add(Ui.Swatch(color, note.Color == name, () =>
                {
                    note.Color = value;
                    ColorPopup.IsOpen = false;
                    ApplyTheme();
                    controller.NotesChanged();
                }, calendarColor ? "달력과 같게" : null));
            }
        }

        /// <summary>평소에는 버튼을 숨겨 종이처럼 보이게 한다.</summary>
        private void UpdateTools()
        {
            bool show = IsActive || IsMouseOver;
            double opacity = show ? 1 : 0;
            LeftTools.Opacity = RightTools.Opacity = CloseButton.Opacity = opacity;
            PinButton.Opacity = show || note.Topmost ? 1 : 0;
            PinButton.Content = note.Topmost ? "" : "";
            PinButton.ToolTip = note.Topmost ? "항상 위 해제" : "항상 위에";
        }

        // ── 위치와 크기 ─────────────────────────────────────────────

        private void LoadBounds()
        {
            var area = SystemParameters.WorkArea;
            Width = Math.Max(MinWidth, note.Width);
            Height = Math.Max(MinHeight, note.Height);
            WindowStartupLocation = WindowStartupLocation.Manual;
            bool visible = WindowTricks.IsOnScreen(note.Left, note.Top, Width, Height);
            Left = visible ? note.Left : area.Left + 60;
            Top = visible ? note.Top : area.Top + 60;
        }

        private void StoreBounds()
        {
            if (!boundsReady || !IsVisible || WindowState != WindowState.Normal) return;
            note.Left = Left;
            note.Top = Top;
            note.Width = ActualWidth;
            note.Height = ActualHeight;
            controller.NotesChanged();
        }

        internal System.Drawing.RectangleF Bounds
        {
            get { return new System.Drawing.RectangleF((float)Left, (float)Top, (float)ActualWidth, (float)ActualHeight); }
        }

        /// <summary>달력을 따라 움직일 때. 위치 저장은 StoreBounds 가 처리한다.</summary>
        internal void MoveTo(System.Drawing.RectangleF target)
        {
            Left = target.X;
            Top = target.Y;
            if (Math.Abs(ActualHeight - target.Height) > 0.5) Height = target.Height;
        }

        private void OnBarMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            DragMove();
            WindowTricks.SnapAfterDrag(this, controller.CalendarWindowHandle);
        }

        private Rect CurrentBounds()
        {
            return new Rect(Left, Top, ActualWidth, ActualHeight);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_ENTERSIZEMOVE)
            {
                boundsBeforeMove = CurrentBounds();
            }
            else if (msg == Native.WM_EXITSIZEMOVE)
            {
                // 드래그 후 붙이기까지 끝난 뒤, 사용자가 실제로 바꿨으면 다음 새 메모의 기준으로 기억
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    var now = CurrentBounds();
                    if (now != boundsBeforeMove) controller.RememberNoteBounds(now);
                }));
            }
            else if (msg == Native.WM_NCHITTEST)
            {
                var code = WindowTricks.HitTestResize(this, lParam, 18);
                if (code != IntPtr.Zero) handled = true;
                return code;
            }
            return IntPtr.Zero;
        }
    }
}
