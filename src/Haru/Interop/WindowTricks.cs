using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Haru.Core;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;

namespace Haru.Interop
{
    internal static class WindowTricks
    {
        /// <summary>카드 바깥 그림자 여백. 달력과 스티커 메모 XAML 의 Margin 과 같아야 한다.</summary>
        public const int ShadowMargin = 14;
        private const int SnapDistance = 24;

        /// <summary>
        /// 드래그를 놓은 뒤 이웃 창(달력)이나 화면 가장자리에 붙인다.
        /// Windows 는 드래그로 창을 화면 위로 넘기지 못하므로 그림자 여백은 여기서 내보낸다.
        /// </summary>
        public static void SnapAfterDrag(Window window, IntPtr neighbor)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            Rectangle current, other;
            if (!TryGetRect(hwnd, out current)) return;

            double scale = VisualTreeHelper.GetDpi(window).DpiScaleX;
            int margin = (int)Math.Round(ShadowMargin * scale);
            int distance = (int)Math.Round(SnapDistance * scale);

            Point? docked = null;
            if (neighbor != IntPtr.Zero && TryGetRect(neighbor, out other))
                docked = EdgeSnap.ToNeighbor(current, other, margin, distance);
            var target = docked ?? EdgeSnap.Apply(current,
                System.Windows.Forms.Screen.FromHandle(hwnd).WorkingArea, margin, distance);

            if (target == current.Location) return;
            Native.SetWindowPos(hwnd, IntPtr.Zero, target.X, target.Y, 0, 0,
                Native.SWP_NOSIZE | Native.SWP_NOZORDER | Native.SWP_NOACTIVATE);
        }

        private static bool TryGetRect(IntPtr hwnd, out Rectangle rect)
        {
            Native.RECT r;
            bool ok = Native.GetWindowRect(hwnd, out r);
            rect = ok ? Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : Rectangle.Empty;
            return ok;
        }

        /// <summary>바탕화면 아이콘을 담은 최상위 창 (Progman 또는 WorkerW).</summary>
        public static IntPtr FindDesktopHost()
        {
            var progman = Native.FindWindow("Progman", null);
            if (progman != IntPtr.Zero &&
                Native.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null) != IntPtr.Zero)
                return progman;

            var host = IntPtr.Zero;
            Native.EnumWindows((hwnd, l) =>
            {
                if (Native.FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero) return true;
                host = hwnd;
                return false;
            }, IntPtr.Zero);
            return host != IntPtr.Zero ? host : progman;
        }

        /// <summary>
        /// 창의 소유자를 바탕화면으로 지정. '바탕 화면 보기'(Win+D)에도 사라지지 않고,
        /// 작업 표시줄과 Alt+Tab 에 나타나지 않는다. SetParent 와 달리 입력이 정상 동작한다.
        /// </summary>
        public static void AttachToDesktop(Window window)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var ex = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, ex | Native.WS_EX_TOOLWINDOW);

            var host = FindDesktopHost();
            if (host != IntPtr.Zero) Native.SetWindowLong(hwnd, Native.GWLP_HWNDPARENT, host.ToInt64());
        }

        /// <summary>화면 가장자리로 끌어도 최대화/최소화되지 않게 한다.</summary>
        public static void DisableMaximize(Window window)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            var style = Native.GetWindowLong(hwnd, Native.GWL_STYLE);
            Native.SetWindowLong(hwnd, Native.GWL_STYLE, style & ~(Native.WS_MAXIMIZEBOX | Native.WS_MINIMIZEBOX));
        }

        public static void SendToBottom(Window window)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd != IntPtr.Zero)
                Native.SetWindowPos(hwnd, Native.HWND_BOTTOM, 0, 0, 0, 0,
                    Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        /// <summary>제목 표시줄 색을 테마에 맞춘다 (Windows 10 20H1 이상).</summary>
        public static void SetDarkTitleBar(Window window, bool dark)
        {
            var hwnd = new WindowInteropHelper(window).Handle;
            if (hwnd == IntPtr.Zero) return;
            int value = dark ? 1 : 0;
            Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, ref value, sizeof(int));
        }

        /// <summary>제목 표시줄이 있는 일반 창의 모서리 모양 (Windows 10 은 원래 직각이라 무시된다).</summary>
        public static void SetRoundedCorners(Window window, bool rounded)
        {
            SetRoundedCorners(new WindowInteropHelper(window).Handle, rounded);
        }

        public static void SetRoundedCorners(IntPtr hwnd, bool rounded)
        {
            if (hwnd == IntPtr.Zero) return;
            int value = rounded ? Native.DWMWCP_ROUND : Native.DWMWCP_DONOTROUND;
            Native.DwmSetWindowAttribute(hwnd, Native.DWMWA_WINDOW_CORNER_PREFERENCE, ref value, sizeof(int));
        }

        /// <summary>WM_NCHITTEST 처리: 테두리 없는 창의 가장자리 크기 조절. 해당 없으면 0.</summary>
        public static IntPtr HitTestResize(Window window, IntPtr lParam, double grip)
        {
            long raw = lParam.ToInt64();
            var screen = new System.Windows.Point((short)(raw & 0xFFFF), (short)((raw >> 16) & 0xFFFF));
            var p = window.PointFromScreen(screen);

            bool left = p.X <= grip, right = p.X >= window.ActualWidth - grip;
            bool top = p.Y <= grip, bottom = p.Y >= window.ActualHeight - grip;

            int code = 0;
            if (top && left) code = 13;           // HTTOPLEFT
            else if (top && right) code = 14;     // HTTOPRIGHT
            else if (bottom && left) code = 16;   // HTBOTTOMLEFT
            else if (bottom && right) code = 17;  // HTBOTTOMRIGHT
            else if (left) code = 10;             // HTLEFT
            else if (right) code = 11;            // HTRIGHT
            else if (top) code = 12;              // HTTOP
            else if (bottom) code = 15;           // HTBOTTOM
            return new IntPtr(code);
        }

        /// <summary>저장된 위치가 현재 모니터 구성에서 보이는지.</summary>
        public static bool IsOnScreen(double left, double top, double width, double height)
        {
            var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                                  SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
            var visible = Rect.Intersect(screen, new Rect(left, top, Math.Max(1, width), Math.Max(1, height)));
            return !visible.IsEmpty && visible.Width >= 80 && visible.Height >= 60;
        }
    }
}
