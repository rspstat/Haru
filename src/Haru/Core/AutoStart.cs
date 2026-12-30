using Microsoft.Win32;

namespace Haru.Core
{
    /// <summary>윈도우 시작 시 실행 (HKCU Run). 기본은 꺼짐.</summary>
    public static class AutoStart
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        private const string Name = "Haru";

        private static string Command
        {
            get { return "\"" + System.Reflection.Assembly.GetExecutingAssembly().Location + "\""; }
        }

        public static bool IsEnabled()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                if (key?.GetValue(Name) == null) return false;

            // 작업 관리자의 '시작 앱'에서 끈 경우: 첫 바이트가 홀수
            using (var key = Registry.CurrentUser.OpenSubKey(ApprovedKey))
            {
                var state = key?.GetValue(Name) as byte[];
                return state == null || state.Length == 0 || (state[0] & 1) == 0;
            }
        }

        public static void Set(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.SetValue(Name, Command);
                else key.DeleteValue(Name, false);
            }
            // 작업 관리자의 이전 '사용 안 함' 기록을 지워 여기서 고른 값이 적용되게 한다
            using (var key = Registry.CurrentUser.OpenSubKey(ApprovedKey, true))
                key?.DeleteValue(Name, false);
        }

        /// <summary>포터블 폴더를 옮긴 경우 등록된 경로를 갱신.</summary>
        public static void Refresh()
        {
            if (IsEnabled()) Set(true);
        }
    }
}
