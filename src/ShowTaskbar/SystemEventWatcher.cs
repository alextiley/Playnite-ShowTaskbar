using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Playnite.SDK;

namespace ShowTaskbar
{
    internal sealed class SystemEventWatcher
    {
        private static readonly ILogger _logger = LogManager.GetLogger();

        private readonly Action<string> _onEvent;
        private readonly int _taskbarCreatedMsg;

        private Window _main;
        private HwndSource _source;
        private IntPtr _hwnd;
        private bool _sessionRegistered;

        public SystemEventWatcher(Action<string> onEvent)
        {
            _onEvent = onEvent;
            _taskbarCreatedMsg = (int)NativeMethods.RegisterWindowMessage("TaskbarCreated");
            if (_taskbarCreatedMsg == 0)
                _logger.Warn($"Show Taskbar: RegisterWindowMessage(TaskbarCreated) failed ({Marshal.GetLastWin32Error()}).");
        }

        public void Attach(Window main)
        {
            try
            {
                if (_source != null) return;
                var hwnd = new WindowInteropHelper(main).Handle;
                if (hwnd == IntPtr.Zero)
                {
                    _logger.Warn("Show Taskbar: main window has no HWND; system event hook not attached.");
                    return;
                }
                var source = HwndSource.FromHwnd(hwnd);
                if (source == null)
                {
                    _logger.Warn("Show Taskbar: no HwndSource for main window; system event hook not attached.");
                    return;
                }
                source.AddHook(WndProc);
                _sessionRegistered = NativeMethods.WTSRegisterSessionNotification(hwnd, NativeMethods.NOTIFY_FOR_THIS_SESSION);
                if (!_sessionRegistered)
                    _logger.Warn($"Show Taskbar: WTSRegisterSessionNotification failed ({Marshal.GetLastWin32Error()}); lock/unlock not observed.");
                _main = main;
                _source = source;
                _hwnd = hwnd;
                _logger.Info($"Show Taskbar: system event hook attached (0x{hwnd.ToInt64():X}, auto-hide {ReadAutoHide()}).");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: attaching system event hook failed.");
            }
        }

        public void Detach()
        {
            try
            {
                if (_source == null) return;
                _source.RemoveHook(WndProc);
                if (_sessionRegistered) NativeMethods.WTSUnRegisterSessionNotification(_hwnd);
                _source = null;
                _main = null;
                _hwnd = IntPtr.Zero;
                _sessionRegistered = false;
                _logger.Info("Show Taskbar: system event hook detached.");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: detaching system event hook failed.");
            }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            try
            {
                if (msg == NativeMethods.WM_NCDESTROY)
                {
                    Detach();
                    return IntPtr.Zero;
                }
                var name = SystemEventClassifier.Classify(msg, wParam, _taskbarCreatedMsg);
                if (name == null) return IntPtr.Zero;

                var autoHide = ReadAutoHide();
                var area = "";
                if (msg == NativeMethods.WM_SETTINGCHANGE)
                    area = $" (area={(lParam == IntPtr.Zero ? "(none)" : Marshal.PtrToStringUni(lParam))})";
                _logger.Info($"Show Taskbar: event {name}{area}, auto-hide {autoHide}.");

                var main = _main;
                main?.Dispatcher.BeginInvoke(new Action(() => SafeInvoke(name)));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: system event handling failed.");
            }
            return IntPtr.Zero;
        }

        private void SafeInvoke(string name)
        {
            try
            {
                _onEvent(name);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, $"Show Taskbar: handling event {name} failed.");
            }
        }

        private static string ReadAutoHide()
        {
            try
            {
                var data = new NativeMethods.APPBARDATA { cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.APPBARDATA)) };
                var state = (uint)NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETSTATE, ref data).ToUInt64();
                return SystemEventClassifier.IsAutoHide(state) ? "on" : "off";
            }
            catch
            {
                return "unknown";
            }
        }
    }
}
