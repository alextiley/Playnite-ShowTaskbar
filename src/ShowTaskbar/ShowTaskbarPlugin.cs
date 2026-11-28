using System;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Plugins;

namespace ShowTaskbar
{
    public class ShowTaskbarPlugin : GenericPlugin
    {
        private static readonly ILogger _logger = LogManager.GetLogger();

        public override Guid Id { get; } = new Guid(AddonIdentity.PluginGuid);

        public ShowTaskbarPlugin(IPlayniteAPI api) : base(api) { }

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
    }
}
