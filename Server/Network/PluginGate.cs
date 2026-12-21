using System.Text.Json;
using SteambirdsShared;

// The experimental (pre-release) planes need Steambirds Quieter in every player's game: a game without it breaks when another
// player flies one (PlayerScript.ApplyEntOptions throws on a class the client does not know). While this server has them in
// use - given to new accounts (progression.json "startingUnlocks"), or unlocked or owned by a saved account - a game whose
// plugin does not announce itself (Shared\Classes\PluginHello.cs) is turned away at the door.
public static class PluginGate
{
    // "DC12:" is the only disconnect reason of this client that shows a text of our own. Its dialog starts with the game's
    // line about maintenance, so the text begins by saying what it really is.
    private const string Reason = "DC12:This is not maintenance. This server uses the experimental planes, so your game needs " +
        "the Steambirds Quieter plugin " + PluginHello.NeededForPrototypes + " or newer: update the revive launcher and start " +
        "the game with its PLAY button.";

    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly object gate = new object();
    private static DateTime checkedAt = DateTime.MinValue;
    private static bool inUse;

    // True when this game must not come in; "reason" is then the disconnect message the player reads.
    public static bool Refuses(string clientVersion, out string reason)
    {
        reason = Reason;
        return !PluginHello.IsAtLeast(clientVersion, PluginHello.NeededForPrototypes) && PrototypesInUse();
    }

    // Looked up again at most every 10 s: the host can give a plane while the server runs (Edit account, progression.json).
    private static bool PrototypesInUse()
    {
        lock (gate)
        {
            if (DateTime.UtcNow - checkedAt < TimeSpan.FromSeconds(10)) return inUse;
            checkedAt = DateTime.UtcNow;
            return inUse = Look();
        }
    }

    private static bool Look()
    {
        HashSet<string> classes = ProgressionData.PreReleaseClasses;
        if (classes.Count == 0) return false;
        var items = new HashSet<string>(classes.Select(ProgressionData.UnlockItemOf), StringComparer.OrdinalIgnoreCase);
        bool Is(string value) => items.Contains(value) || classes.Contains(value);

        if (ProgressionSettingsFile.Current.StartingUnlocks.Any(Is)) return true;
        if (!Directory.Exists(Accounts.AccountsFolder)) return false;
        foreach (string folder in Directory.GetDirectories(Accounts.AccountsFolder))
        {
            string file = Path.Combine(folder, Accounts.AccountFileName);
            if (!File.Exists(file)) continue;
            try
            {
                Accounts.AccountData? data = JsonSerializer.Deserialize<Accounts.AccountData>(File.ReadAllText(file), Options);
                if (data == null) continue;
                if ((data.Pilot?.Unlocks?.Any(Is) ?? false) || (data.Planes?.Any(p => classes.Contains(p.Class)) ?? false)) return true;
            }
            catch (Exception)
            {
                // An account that cannot be read is reported when its player logs in.
            }
        }
        return false;
    }
}
