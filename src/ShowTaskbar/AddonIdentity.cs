namespace ShowTaskbar
{
    // Plain class so tests can read the identity without loading Playnite.SDK.dll.
    public static class AddonIdentity
    {
        public const string PluginGuid = "24925b41-a2c6-449b-b026-4e7f636d155c";
        public const string ManifestId = "ShowTaskbar_" + PluginGuid;
    }
}
