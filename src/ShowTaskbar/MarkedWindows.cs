using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using Playnite.SDK;

namespace ShowTaskbar
{
    // Windows that carry the property, so it can be removed when each one closes.
    // UI thread only: every Playnite window runs on the UI dispatcher, so there is no locking.
    internal sealed class MarkedWindows
    {
        private static readonly ILogger _logger = LogManager.GetLogger();

        private readonly List<Entry> _entries = new List<Entry>();

        // A snapshot, so callers can iterate it while windows close.
        public IReadOnlyList<IntPtr> Handles => _entries.ConvertAll(e => e.Handle);

        public void Add(Window window)
        {
            try
            {
                var hwnd = new WindowInteropHelper(window).Handle;
                if (hwnd == IntPtr.Zero) return;
                if (IndexOf(window) >= 0) return;
                _entries.Add(new Entry(window, hwnd));
                window.Closed += OnClosed;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: could not track window.");
            }
        }

        private void OnClosed(object sender, EventArgs e)
        {
            try
            {
                var index = IndexOf(sender as Window);
                if (index < 0) return;
                var entry = _entries[index];
                entry.Window.Closed -= OnClosed;
                RevealFix.Remove(entry.Handle);
                _entries.RemoveAt(index);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar: cleanup on window close failed.");
            }
        }

        private int IndexOf(Window window) => _entries.FindIndex(e => ReferenceEquals(e.Window, window));

        private struct Entry
        {
            public Entry(Window window, IntPtr handle)
            {
                Window = window;
                Handle = handle;
            }

            public Window Window { get; }
            public IntPtr Handle { get; }
        }
    }
}
