// How Steambirds Quieter says it is in a game: the client version of ServerSetSessionTicket ends with a marker and the
// plugin's version (QuieterPlugin\PluginAnnounce.cs). A server with the experimental planes in use turns away a game without
// it (Server\Network\PluginGate.cs). Compiled into the server and the plugin, so both agree. C# 7.3 (the plugin is net46).
namespace SteambirdsShared
{
    public static class PluginHello
    {
        public const string Marker = " revive-plugin/";

        // The first plugin that announces itself: older ones fly the experimental planes too, but cannot say so.
        public const string NeededForPrototypes = "1.43.0";

        public static string Add(string clientVersion, string pluginVersion)
        {
            return clientVersion + Marker + pluginVersion;
        }

        // True when the game announced a Steambirds Quieter of at least this version.
        public static bool IsAtLeast(string clientVersion, string needed)
        {
            if (clientVersion == null) return false;
            int at = clientVersion.LastIndexOf(Marker, System.StringComparison.Ordinal);
            return at >= 0 && System.Version.TryParse(clientVersion.Substring(at + Marker.Length).Trim(), out var have)
                && System.Version.TryParse(needed, out var want) && have >= want;
        }
    }
}
