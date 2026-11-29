using System;
using System.Windows;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Plugins;

namespace ShowTaskbar
{
    public class ShowTaskbarPlugin : GenericPlugin
    {
        private static readonly ILogger _logger = LogManager.GetLogger();

        private WindowWatcher _watcher;
        private SystemEventWatcher _systemEvents;
        private readonly MarkedWindows _marked = new MarkedWindows();

        public override Guid Id { get; } = new Guid(AddonIdentity.PluginGuid);

        public ShowTaskbarPlugin(IPlayniteAPI api) : base(api)
        {
            try
            {
                var mode = api.ApplicationInfo.Mode;
                _logger.Info($"Show Taskbar: loaded in {mode} mode.");
                if (!ShouldActivate(mode)) return;
                var app = Application.Current;
                if (app == null || !app.Dispatcher.CheckAccess())
                {
                    _logger.Warn("Show Taskbar: not on the UI thread at load; reveal fix not started.");
                    return;
                }
                _systemEvents = new SystemEventWatcher(_ => { });   // Phase 3 wires recovery
                _watcher = new WindowWatcher(OnWindow);
                _watcher.Start();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar failed during load.");
            }
        }

        private void OnWindow(Window window)
        {
            if (RevealFix.Apply(window)) _marked.Add(window);
            if (window == Application.Current?.MainWindow) _systemEvents.Attach(window);
        }

        internal static bool ShouldActivate(ApplicationMode mode) => mode == ApplicationMode.Desktop;

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            try
            {
                var version = typeof(ShowTaskbarPlugin).Assembly.GetName().Version.ToString(3);
                _logger.Info($"Show Taskbar {version} started.");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar failed during start-up.");
            }
        }

        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args)
        {
            try
            {
                _watcher?.Stop();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Show Taskbar failed during shutdown.");
            }
        }
    }
}
