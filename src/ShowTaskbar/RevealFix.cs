using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Playnite.SDK;

namespace ShowTaskbar
{
    internal static class RevealFix
    {
        private static readonly ILogger _logger = LogManager.GetLogger();

        public static void Apply(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                {
                    _logger.Warn($"Show Taskbar: {window.GetType().FullName} has no HWND yet, skipped.");
                    return;
                }
                if (!NativeMethods.SetProp(hwnd, "NonRudeHWND", (IntPtr)1))
                {
                    _logger.Warn($"Show Taskbar: SetProp failed on {window.GetType().FullName} ({Marshal.GetLastWin32Error()}).");
                    return;
                }
                _logger.Info($"Show Taskbar: reveal fix applied to {window.GetType().FullName} (0x{hwnd.ToInt64():X}, {window.WindowState}).");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: reveal fix failed.");
            }
        }
    }
}
