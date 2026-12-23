using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.UI;

// The labels of network.json.
internal static partial class SettingLabels
{
    private static void AddNetwork(Dictionary<string, SettingInfo> labels)
    {
        // ---------------------------------------------------------------- network.json
        labels["serverName"] = new SettingInfo("Server name", "Name shown in the server lists of the launchers.");
        labels["allowOtherPlayers"] = new SettingInfo("Players of other PCs can join",
            "On: players of other PCs (local network, Radmin, Hamachi, internet) can join. Off: only the game of this PC. Changes when the server restarts.");
        labels["showInServerSearch"] = new SettingInfo("Show up in the server search",
            "Answers the \"find servers\" of the launchers on the local network and on VPNs. Off: players type the address in Connect by IP.");
        labels["maxPlayers"] = new SettingInfo("Maximum players", "Players at the same time. Whoever comes when it is full gets \"server full\".");
        labels["nexusCount"] = new SettingInfo("Number of Nexus",
            "How many Nexus the server runs (1 to 8). Each extra one has its own UDP port and its own crowd; the players pick one in the game's options menu (Teleport to other Nexus). Changes when the server restarts.");
        labels["extraNexusPort"] = new SettingInfo("First port of the extra Nexus (UDP)",
            "Nexus 2 uses this UDP port, Nexus 3 the next one, and so on. Forward them in the router too. Changes when the server restarts.");
        labels["maxPlayersPerNexus"] = new SettingInfo("Maximum players per Nexus",
            "Players at the same time in each Nexus (0 = no limit besides the maximum players). Only matters with more than one Nexus.");
        labels["nexusFriendJoinExtra"] = new SettingInfo("Players over the limit for friend joins",
            "How many players over the limit of a Nexus may still come into it by using Join Server on a friend or a flockmate who is in it. -1 = always: the game's own rule (isFriendJoinIsAlwaysAllowed). 0 = the limit is firm for everybody. Only matters with more than one Nexus, and the limit of the whole server (maximum players) still applies to someone who is not online yet.",
            ValueNote: "always (the game's rule)");
        labels["nexusCombat"] = new SettingInfo("Nexus combat",
            "On: players shoot and use every skill in the Nexus (secondary weapon, maneuvers, clouds, turrets and mines), and the other players of that Nexus see it. There is no damage between players. Each player needs Steambirds Quieter 1.33.0 or newer to shoot there. Off: the Nexus is peaceful, as in the original game.");
        labels["chatCommands"] = new SettingInfo("Who can use chat commands",
            "Commands like /xp, /dungeon and /items: host (only the game of this PC), everyone or none. The player commands (/leave, /players, /redeem, /stall, /friends, /addfriend, /events) always work.",
            new[] { "everyone", "host", "none" });
        labels["welcomeMessage"] = new SettingInfo("Welcome message", "Extra chat message for every player who arrives at the Nexus (empty = none).");
        labels["passwordLogin"] = new SettingInfo("Accounts with username and password",
            "On: a new Steam player registers in the game (name, e-mail, password). Accounts that already exist keep logging in through Steam. Off: one account per Steam ID. A game opened without Steam always asks for a username and password, either way (Quieter plugin).");
        labels["httpPort"] = new SettingInfo("Login port (TCP)",
            "Port of the login (the launcher opens the game with OZY_URL=http://<ip>:<port>/ozy). Players of other PCs type it after the IP when it is not 6443. Changes when the server restarts.");
        labels["nexusPort"] = new SettingInfo("Nexus port (UDP)", "Changes when the server restarts.");
        labels["tutorialPort"] = new SettingInfo("Tutorial port (UDP)", "Changes when the server restarts.");
        labels["dungeonPort"] = new SettingInfo("Dungeon port (UDP)", "Changes when the server restarts.");
        labels["worldPort"] = new SettingInfo("Open world port (UDP)", "Changes when the server restarts.");
        labels["combatSimPort"] = new SettingInfo("Combat Sim port (UDP)", "Changes when the server restarts.");
        labels["searchPort"] = new SettingInfo("Server search port (UDP)",
            "Port that answers the server search of the launchers (they search on 6444 unless set otherwise in their Settings tab). Changes when the server restarts.");
    }
}
