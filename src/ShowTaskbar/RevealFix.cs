using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Playnite.SDK;

namespace ShowTaskbar
{
    internal static class RevealFix
    {
        private const string PropertyName = "NonRudeHWND";

        private static readonly ILogger _logger = LogManager.GetLogger();

        // True only when the property is now set on the window.
        public static bool Apply(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero)
                {
                    _logger.Warn($"Show Taskbar: {window.GetType().FullName} has no HWND yet, skipped.");
                    return false;
                }
                if (!NativeMethods.SetProp(hwnd, PropertyName, (IntPtr)1))
                {
                    _logger.Warn($"Show Taskbar: SetProp failed on {window.GetType().FullName} ({Marshal.GetLastWin32Error()}).");
                    return false;
                }
                _logger.Info($"Show Taskbar: reveal fix applied to {window.GetType().FullName} (0x{hwnd.ToInt64():X}, {window.WindowState}).");
                return true;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: reveal fix failed.");
                return false;
            }
        }

        public static void Remove(IntPtr hwnd)
        {
            try
            {
                if (hwnd == IntPtr.Zero) return;
                // Window.Closed can run after the HWND is gone (a hidden window closed at shutdown).
                // Its properties went with it, so there is nothing to remove.
                if (!NativeMethods.IsWindow(hwnd))
                {
                    _logger.Info($"Show Taskbar: window 0x{hwnd.ToInt64():X} already destroyed; nothing to remove.");
                    return;
                }
                if (NativeMethods.RemoveProp(hwnd, PropertyName) == IntPtr.Zero)
                {
                    _logger.Warn($"Show Taskbar: property not found on 0x{hwnd.ToInt64():X} ({Marshal.GetLastWin32Error()}).");
                    return;
                }
                _logger.Info($"Show Taskbar: property removed (0x{hwnd.ToInt64():X}).");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: property removal failed.");
            }
        }
    }
}
