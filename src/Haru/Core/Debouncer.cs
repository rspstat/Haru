using System;
using System.IO;
using System.Windows.Threading;

namespace Haru.Core
{
    /// <summary>연속 입력을 모아 한 번만 저장한다. 실패하면 대기 상태를 유지해 다음에 재시도.</summary>
    public sealed class Debouncer
    {
        private readonly DispatcherTimer timer;
        private readonly Action action;
        private readonly Action<Exception> onError;
        private bool pending;

        public Debouncer(Action action, Action<Exception> onError, int milliseconds = 500)
        {
            this.action = action;
            this.onError = onError;
            timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
            timer.Tick += (s, e) => Flush();
        }

        public void Trigger()
        {
            pending = true;
            timer.Stop();
            timer.Start();
        }

        public void Flush()
        {
            timer.Stop();
            if (!pending) return;
            try
            {
                action();
                pending = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                onError(ex);
            }
        }
    }
}
