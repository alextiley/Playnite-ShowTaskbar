using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;

namespace ShowTaskbar.Tests
{
    [TestFixture]
    public class ManifestTests
    {
        private IReadOnlyDictionary<string, string> _manifest;

        [OneTimeSetUp]
        public void LoadManifest()
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "extension.yaml");
            _manifest = ManifestReader.ReadTopLevel(path);
        }

        [Test]
        public void Version_matches_assembly_version()
        {
            var assemblyVersion = typeof(AddonIdentity).Assembly.GetName().Version.ToString(3);

            Assert.That(_manifest["Version"], Is.EqualTo(assemblyVersion));
        }

        [Test]
        public void Id_matches_plugin_guid()
        {
            Assert.That(_manifest["Id"], Is.EqualTo(AddonIdentity.ManifestId));

            var guid = Guid.Parse(AddonIdentity.PluginGuid);
            Assert.That(AddonIdentity.PluginGuid, Is.EqualTo(guid.ToString().ToLowerInvariant()));
        }

        [Test]
        public void Module_and_type_are_correct()
        {
            Assert.That(_manifest["Module"], Is.EqualTo("ShowTaskbar.dll"));
            Assert.That(_manifest["Type"], Is.EqualTo("GenericPlugin"));
        }
    }
}
