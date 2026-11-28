using System;
using System.Windows;

namespace ShowTaskbar
{
    internal sealed class WindowWatcher
    {
        private readonly Action<Window> _apply;
        private bool _started;
        private volatile bool _stopped;

        public WindowWatcher(Action<Window> apply) { _apply = apply; }

        public void Start()
        {
            if (_started) return;
            _started = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler(OnLoaded));
            foreach (Window w in Application.Current.Windows) _apply(w);   // safety-net sweep (design D2)
        }

        public void Stop() { _stopped = true; }   // class handlers can't be unregistered (D2)

        private void OnLoaded(object sender, RoutedEventArgs e)
        {
            if (_stopped) return;
            if (sender is Window w) _apply(w);
        }
    }
}
