using BepInEx.Logging;
using HarmonyLib;
using SteambirdsShared;

// 1.43.0: the game says it has the plugin when it joins a server (Shared\Classes\PluginHello.cs). A server with the
// experimental planes in use turns away a game that does not, because such a game breaks when another player flies one.
internal static class PluginAnnounce
{
    internal static void Apply(Harmony harmony, ManualLogSource log)
    {
        var pack = AccessTools.Method(typeof(GeneratedDispatcher), "Pack_ServerSetSessionTicket");
        if (pack == null)
        {
            log.LogWarning("Plugin announcement: Pack_ServerSetSessionTicket not found; a server with the experimental planes will refuse this game.");
            return;
        }
        harmony.Patch(pack, prefix: new HarmonyMethod(typeof(PluginAnnounce), nameof(Announce)));
    }

    private static void Announce(ref string clientVersion)
    {
        clientVersion = PluginHello.Add(clientVersion, QuieterPlugin.Version);
    }
}
