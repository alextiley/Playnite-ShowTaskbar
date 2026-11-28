using NUnit.Framework;
using Playnite.SDK;

namespace ShowTaskbar.Tests
{
    [TestFixture]
    public class ModeGateTests
    {
        [Test]
        public void Desktop_mode_activates()
        {
            Assert.That(ShowTaskbarPlugin.ShouldActivate(ApplicationMode.Desktop), Is.True);
        }

        [Test]
        public void Fullscreen_mode_does_not_activate()
        {
            Assert.That(ShowTaskbarPlugin.ShouldActivate(ApplicationMode.Fullscreen), Is.False);
        }
    }
}
