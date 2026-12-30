using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using Haru.Interop;
using Haru.Views;
using Forms = System.Windows.Forms;

namespace Haru
{
    /// <summary>알림 영역 아이콘. 좌클릭: 보이기/최소화, 우클릭: 메뉴.</summary>
    internal sealed class TrayIcon : IDisposable
    {
        private readonly Forms.NotifyIcon icon;

        public TrayIcon(AppController controller)
        {
            icon = new Forms.NotifyIcon { Text = "Haru 달력", Icon = LoadIcon(), Visible = true };
            icon.MouseClick += (s, e) =>
            {
                if (e.Button == Forms.MouseButtons.Left) controller.ToggleVisibility();
                else if (e.Button == Forms.MouseButtons.Right) ShowMenu(controller);
            };
        }

        private static void ShowMenu(AppController controller)
        {
            var menu = Menus.Tray(controller);
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
            // 포그라운드를 가져와야 바깥 클릭 시 메뉴가 닫힌다
            var source = PresentationSource.FromVisual(menu) as HwndSource;
            if (source != null) Native.SetForegroundWindow(source.Handle);
        }

        private static System.Drawing.Icon LoadIcon()
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("haru.ico"))
                return new System.Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
        }
    }
}
