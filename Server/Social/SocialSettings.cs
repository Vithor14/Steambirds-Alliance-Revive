using System.Text.Json;
using System.Text.Json.Serialization;

// Host settings of the social features (social.json, next to world.json and dungeons.json): friends, flocks (guilds) and the
// teleports to other players. A flat file (the launcher's settings page edits top-level keys). It is created with the defaults the
// first time the server starts and read again when it changes. Where a number is 0 or -1 the value of the game's own config
// ("guilds" file of the configBinary) is used, so a host who touches nothing gets the original rules.
public sealed class SocialSettings
{
    public string Note { get; set; } = "";

    // ---------------------------------------------------------------- friends

    // false: the friend list stays empty and "/friend" does nothing.
    public bool FriendsEnabled { get; set; } = true;

    // Most friends one player can have (blocked and muted players do not count).
    public int MaxFriends { get; set; } = 100;

    // ---------------------------------------------------------------- flocks

    // false: no flocks on this server (the Flock Hall answers with an error).
    public bool FlocksEnabled { get; set; } = true;

    // true (the game's own rule): creating a flock takes one founder token from the plane's cargo. The client only shows
    // the "create" page to a player who carries one; give it with /item create_flock_token or in the starting items.
    // false: nothing is taken (the client still needs the token in the cargo to open the page).
    public bool RequireFounderToken { get; set; } = true;

    // Most members of one flock. 0 = the game's value (60).
    public int MaxMembers { get; set; }

    // Most flocks one player can be in. 0 = the game's value (3).
    public int MaxFlocksPerPlayer { get; set; }

    // A player who joined at least RejoinAfterJoins flocks has to wait RejoinSeconds between two joins. -1 = the game's
    // values (5 joins, 86400 s); RejoinSeconds 0 turns the limit off.
    public int RejoinSeconds { get; set; } = -1;
    public int RejoinAfterJoins { get; set; } = -1;

    // A member muted by this many other members is banned from the flock. -1 = the game's value (5); 0 = never.
    public int AutoBanMutes { get; set; } = -1;

    // Seconds without playing before a member shows as inactive in the roster. -1 = the game's value (604800 = 7 days).
    public int InactiveSeconds { get; set; } = -1;

    // The game's "guilds" rules that only its server applied (FlockBonus.cs). Percent of plane XP a kill gives extra for each mate of one of
    // the player's flocks within nearbyMateRadius units, up to nearbyMateXpCap percent. -1 = the game's value (10 and 20); 0 = no bonus.
    // The cap is the project's (50; -1 = no cap): the game only declares the 10 and the 20.
    public int NearbyMateXpBonus { get; set; } = -1;
    public float NearbyMateRadius { get; set; } = -1f;
    public int NearbyMateXpCap { get; set; } = 50;

    // The other reading of the same game numbers: each mate of one of the killer's flocks within mateKillXpRadius units (-1 = nearbyMateRadius)
    // also gets this percent of the plane XP the killer was given (0 = off, the default).
    public int MateKillXpShare { get; set; }
    public float MateKillXpRadius { get; set; } = -1f;

    // The Sergeant's "zombie-flock" talk when a pilot arrives in the Nexus with an inactive default flock (older than a day): "off" (the
    // default), "onePilot" (the flock has one active pilot at most: health 0.1) or "game" (the game's own number, health 0.3 = three active
    // pilots at most).
    public string ZombieFlockMode { get; set; } = "off";

    // ---------------------------------------------------------------- safe trade

    // false: "Trade" in the player menu and /trade answer that trading is off on this server.
    public bool TradeEnabled { get; set; } = true;

    // true: the trade fee of the game's own "trade" config is charged (gold or iron, a percentage of the value of what is traded;
    // the original server's formula is not in the client, so this is a reconstruction). false: trading is free.
    public bool TradeTaxes { get; set; } = true;

    // true (the game's rule, a reconstruction of it): a trade request in the open world costs a trade token; a pilot starts with
    // tradeTokensAtStart tokens (the most they can hold) and gets one more every tradeTokenSeconds. -1 = the game's values (2 and 60).
    public bool TradeTokens { get; set; } = true;
    public int TradeTokensAtStart { get; set; } = -1;
    public int TradeTokenSeconds { get; set; } = -1;

    // ---------------------------------------------------------------- chat

    // true (the game's rule): the server drops the lines of a player who chats faster than the game's own chat limit (the "quick_chat"
    // config: 2 lines at once, then one a second). chatRateFactor is how much faster than the client's the server refills the buckets
    // (the game's server uses 1.1; the project's default is 2, so a laggy burst of an honest client is never refused); a value of 0 or less
    // uses 2.
    public bool ChatRateLimit { get; set; } = true;
    public float ChatRateFactor { get; set; } = 2f;
    // true: a player whose lines are being dropped is told so (once every 15 seconds), so a flooder knows why nobody hears them.
    public bool ChatRateWarn { get; set; } = true;

    // ---------------------------------------------------------------- sale stalls

    // false: ServerOpenStall (RequestOpenStall) is refused and /stall answers that stalls are off.
    public bool StallsEnabled { get; set; } = true;

    // Radius (units) of a stall: pilots this close to a vendor's stall trade with them without the vendor accepting, and two stalls
    // cannot be closer than twice this. The game's own value is 5 (its "trading" config).
    public float StallRadius { get; set; } = 5f;

    // true: a pilot inside the radius who asks the vendor to trade (player menu > Trade) gets the trade window at once.
    // false: the stall is only a sign, the vendor still answers each request.
    public bool StallAutoTrade { get; set; } = true;

    // ---------------------------------------------------------------- teleport

    // The game's own teleport to a player on the same server (radar, friend list or /tp NAME) in the open world. false: the
    // client's map info turns it off there.
    public bool ToPlayersInWorld { get; set; } = true;

    // "Join Server" in the friend list and in the flock roster: go to the server where a friend or flockmate is (Nexus and
    // the open world; dungeons and the tutorial are private). false: the server answers "not joinable".
    public bool JoinPlayerServers { get; set; } = true;

    // ---------------------------------------------------------------- squads (Squads.cs)

    // "full" (squads and their power levels), "grouping" (squads only) or "off" (no squads: nobody is on the radar outside the Rebel City).
    // A file with none of these keys keeps "grouping" (the old rule: one squad per room, no power levels), see Shared\Network\SocialFileKeys.cs;
    // the default file of a new install says "full".
    public string SquadMode { get; set; } = "grouping";

    // "original" (the game's grouping: distance, flocks, one squad for a dungeon run) or "room" (everybody of a room, the rule before 0.20.0, which
    // a file with none of these keys keeps). The default file of a new install says "original".
    public string SquadGrouping { get; set; } = "room";
    // Units between two pilots of a squad (-1 = the game's 30).
    public float SquadAroundDistance { get; set; } = -1f;
    public bool SquadFlocksStayTogether { get; set; } = true;
    // Seconds between two looks at the squads (-1 = the game's 5).
    public float SquadCheckSeconds { get; set; } = -1f;
    public bool SquadLeaderByXp { get; set; } = true;
    // Seconds before a leader is picked again after the squad changed (-1 = the game's 60).
    public float SquadLeaderPickSeconds { get; set; } = -1f;

    // Power levels (SquadPower.cs), used only while SquadMode is "full".
    public bool SquadPowerDamage { get; set; } = true;
    public bool SquadPowerArmor { get; set; } = true;
    public bool SquadPowerCapByTier { get; set; } = true;
    public bool SquadPowerNerfByTier { get; set; } = true;
    // Tiers added to the tier of the place for the cap of the lift and for the nerf (-1 = the game's 2 and 0).
    public int SquadPowerBuffTierBump { get; set; }
    public int SquadPowerNerfTierBump { get; set; }
    // Units within which the strongest pilot counts (-1 = the game's 1000).
    public float SquadPowerMaxDistance { get; set; } = -1f;
    public bool SquadPowerSolo { get; set; }

    // After joining a server through a friend, the plane is born close to that friend instead of at the spawn point.
    public bool SpawnNearTarget { get; set; } = true;

    // How far from the friend (units) the plane is born when SpawnNearTarget is on.
    public float ArrivalDistance { get; set; } = 14f;

    [JsonExtensionData]
    public Dictionary<string, JsonElement>? UnknownKeys { get; set; }
}

public static class SocialSettingsFile
{
    public const string FileName = "social.json";

    private static readonly JsonSerializerOptions ReadOptions = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        NumberHandling = JsonNumberHandling.AllowReadingFromString
    };

    private static readonly object gate = new object();
    private static SocialSettings current = new SocialSettings();
    private static DateTime readAt = DateTime.MinValue;
    private static DateTime nextCheck = DateTime.MinValue;
    private static Action<string, string> log = (_, _) => { };

    public static string FilePath => Path.Combine(Directory.GetCurrentDirectory(), FileName);

    // Current settings; the file is checked again at most once per second.
    public static SocialSettings Current
    {
        get
        {
            lock (gate)
            {
                if (DateTime.UtcNow >= nextCheck)
                {
                    nextCheck = DateTime.UtcNow.AddSeconds(1);
                    ReloadIfChanged(false);
                }
                return current;
            }
        }
    }

    public static void Start(Action<string, string> logger)
    {
        lock (gate)
        {
            log = logger;
            if (!File.Exists(FilePath))
            {
                try
                {
                    File.WriteAllText(FilePath, DefaultFileText);
                    log("SOCIAL", FilePath + " created with the default values");
                }
                catch (Exception e)
                {
                    log("SOCIAL", "could not create " + FilePath + ": " + e.Message);
                }
            }
            SteambirdsShared.SocialFileKeys.Apply(FilePath, log);      // the keys an older social.json lacks (Shared\Network\SocialFileKeys.cs)
            ReloadIfChanged(true);
        }
    }

    private static void ReloadIfChanged(bool atStart)
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            DateTime modified = File.GetLastWriteTimeUtc(FilePath);
            if (modified == readAt) return;
            readAt = modified;

            SocialSettings? read = JsonSerializer.Deserialize<SocialSettings>(File.ReadAllText(FilePath), ReadOptions);
            if (read == null) return;
            Fix(read);
            current = read;
            log("SOCIAL", (atStart ? "" : "read again: ") + FilePath + ": friends " + (read.FriendsEnabled ? "on" : "OFF") + ", flocks " +
                (read.FlocksEnabled ? "on" : "OFF") + ", teleport to players in the world " + (read.ToPlayersInWorld ? "on" : "OFF") +
                ", join player servers " + (read.JoinPlayerServers ? "on" : "OFF"));
            if (read.UnknownKeys != null && read.UnknownKeys.Count > 0)
                log("SOCIAL", "key(s) this version does not use in " + FileName + ": " + string.Join(", ", read.UnknownKeys.Keys));
        }
        catch (Exception e)
        {
            log("SOCIAL", "error in " + FilePath + " (" + e.Message + "): keeping the previous configuration");
        }
    }

    private static void Fix(SocialSettings s)
    {
        s.MaxFriends = Math.Clamp(s.MaxFriends, 1, 1000);
        s.MaxMembers = Math.Clamp(s.MaxMembers, 0, 500);
        s.MaxFlocksPerPlayer = Math.Clamp(s.MaxFlocksPerPlayer, 0, 50);
        s.ArrivalDistance = Math.Clamp(s.ArrivalDistance, 4f, 60f);
        s.StallRadius = Math.Clamp(s.StallRadius, 2f, 30f);
        s.NearbyMateXpBonus = Math.Clamp(s.NearbyMateXpBonus, -1, 1000);
        s.NearbyMateRadius = s.NearbyMateRadius <= 0f ? -1f : Math.Clamp(s.NearbyMateRadius, 1f, 500f);
        s.NearbyMateXpCap = s.NearbyMateXpCap < 0 ? -1 : Math.Min(s.NearbyMateXpCap, 1000);
        s.MateKillXpShare = Math.Clamp(s.MateKillXpShare, 0, 1000);
        s.MateKillXpRadius = s.MateKillXpRadius <= 0f ? -1f : Math.Clamp(s.MateKillXpRadius, 1f, 500f);
        s.ZombieFlockMode = FlockBonus.NormalizeZombieMode(s.ZombieFlockMode);
        s.TradeTokensAtStart = Math.Clamp(s.TradeTokensAtStart, -1, 100);
        s.TradeTokenSeconds = Math.Clamp(s.TradeTokenSeconds, -1, 86400);
        s.ChatRateFactor = s.ChatRateFactor <= 0f ? 2f : Math.Clamp(s.ChatRateFactor, 0.1f, 100f);
        string squadMode = (s.SquadMode ?? "grouping").Trim().ToLowerInvariant();
        s.SquadMode = squadMode == "full" || squadMode == "off" ? squadMode : "grouping";
        s.SquadGrouping = (s.SquadGrouping ?? "room").Trim().ToLowerInvariant() == "original" ? "original" : "room";
        s.SquadAroundDistance = s.SquadAroundDistance <= 0f ? -1f : Math.Clamp(s.SquadAroundDistance, 2f, 2000f);
        s.SquadCheckSeconds = s.SquadCheckSeconds <= 0f ? -1f : Math.Clamp(s.SquadCheckSeconds, 1f, 120f);
        s.SquadLeaderPickSeconds = s.SquadLeaderPickSeconds < 0f ? -1f : Math.Clamp(s.SquadLeaderPickSeconds, 0f, 3600f);
        s.SquadPowerBuffTierBump = Math.Clamp(s.SquadPowerBuffTierBump, -1, 11);
        s.SquadPowerNerfTierBump = Math.Clamp(s.SquadPowerNerfTierBump, -1, 11);
        s.SquadPowerMaxDistance = s.SquadPowerMaxDistance <= 0f ? -1f : Math.Clamp(s.SquadPowerMaxDistance, 10f, 20000f);
    }

    private static string DefaultFileText => SteambirdsShared.DefaultFiles.Text("social.json");
}
