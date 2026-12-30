using System;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Haru.Core;

namespace Haru
{
    public partial class App : Application
    {
        private Mutex instanceMutex;
        private EventWaitHandle showSignal;
        private AppController controller;
        private string dataDir;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // 중복 실행이면 기존 인스턴스를 화면에 띄우고 종료
            bool first;
            instanceMutex = new Mutex(true, @"Local\Haru.SingleInstance", out first);
            showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\Haru.Show");
            if (!first)
            {
                showSignal.Set();
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnUnhandledException;

            try
            {
                var exeDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                dataDir = Store.ResolveDataDir(exeDir);
                controller = new AppController(new Store(dataDir));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                MessageBox.Show("데이터를 열 수 없어 종료합니다.\n\n" + ex.Message, "Haru",
                                MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown(1);
                return;
            }

            controller.Start();

            ThreadPool.RegisterWaitForSingleObject(showSignal,
                (state, timedOut) => Dispatcher.BeginInvoke(new Action(controller.ShowAll)),
                null, Timeout.Infinite, false);
            SessionEnding += (s, args) => controller.Flush();
        }

        private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            e.Handled = true;
            try
            {
                if (dataDir != null)
                    File.AppendAllText(Path.Combine(dataDir, "error.log"),
                                       DateTime.Now.ToString("s") + " " + e.Exception + Environment.NewLine);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            MessageBox.Show("오류가 발생했습니다.\n\n" + e.Exception.Message, "Haru",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
}
