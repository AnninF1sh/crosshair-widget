using System;
using System.Threading;

namespace CrosshairWidget
{
    /// <summary>
    /// 同一用户会话内跨进程的轻量控制通道：再次打开快捷方式会唤醒现有实例的设置窗口，
    /// 安装/卸载程序会发送退出信号让程序先保存配置再退出。
    /// </summary>
    internal static class AppControl
    {
        public const string ShowEventName = "CrosshairWidget.Show.v1";
        public const string ExitEventName = "CrosshairWidget.Exit.v1";

        public static bool SignalShow()
        {
            return Signal(ShowEventName);
        }

        public static bool SignalExit()
        {
            return Signal(ExitEventName);
        }

        private static bool Signal(string eventName)
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(eventName))
                {
                    return ev.Set();
                }
            }
            catch
            {
                return false;
            }
        }
    }

    internal sealed class AppControlListener : IDisposable
    {
        private readonly EventWaitHandle _showEvent;
        private readonly EventWaitHandle _exitEvent;
        private Thread _thread;
        private volatile bool _stopping;

        public AppControlListener()
        {
            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppControl.ShowEventName);
            _exitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppControl.ExitEventName);
        }

        public void Start(Action show, Action exit)
        {
            _thread = new Thread(delegate()
            {
                WaitHandle[] handles = new WaitHandle[] { _showEvent, _exitEvent };
                while (!_stopping)
                {
                    int index;
                    try
                    {
                        index = WaitHandle.WaitAny(handles);
                    }
                    catch
                    {
                        break;
                    }
                    if (_stopping) break;
                    if (index == 0)
                    {
                        try { if (show != null) show(); }
                        catch { }
                    }
                    else if (index == 1)
                    {
                        try { if (exit != null) exit(); }
                        catch { }
                        break;
                    }
                }
            });
            _thread.IsBackground = true;
            _thread.Name = "CrosshairWidget control listener";
            _thread.Start();
        }

        public void Dispose()
        {
            _stopping = true;
            try { _exitEvent.Set(); } catch { }
            try
            {
                if (_thread != null && _thread.IsAlive)
                    _thread.Join(500);
            }
            catch { }
            try { _showEvent.Close(); } catch { }
            try { _exitEvent.Close(); } catch { }
        }
    }
}
