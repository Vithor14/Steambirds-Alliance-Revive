namespace SteambirdsShared;

// The social.json of an older server lacks the keys added in 0.20.0 (flock mate XP bonus, zombie flock talk, trade tokens, chat limit).
// The server reads a missing key as its default, but the launcher's Server > Social > Settings page only shows the keys a file has, so
// each key is written into the host's file with its comment and its default value (NetworkFileKeys.AddMissing). Compiled into the
// server (at startup) and the launcher (when the Social page is built), so the new switches show up before the new server has run once.
// This lives next to NetworkFileKeys because that folder is already compiled into both projects.
public static class SocialFileKeys
{
    public const string Snippet =
@"{
  ""inactiveSeconds"": -1,

  // A kill gives 10% more plane XP for each mate of one of the pilot's flocks within 20 units (the game's own numbers; -1 = those,
  // 0 = no bonus), up to nearbyMateXpCap percent (-1 = no cap). The game only declares the 10 and the 20: that the bonus counts for each
  // mate, and the cap of 50, are the project's.
  ""nearbyMateXpBonus"": -1,
  ""nearbyMateRadius"": -1,
  ""nearbyMateXpCap"": 50,

  // The other reading of the same numbers: a pilot also gets this percent (0 = off) of the plane XP a mate of one of their flocks was given
  // for a kill, while they are within mateKillXpRadius units of that mate (-1 = nearbyMateRadius).
  ""mateKillXpShare"": 0,
  ""mateKillXpRadius"": -1,

  // The Sergeant's ""your flock is getting dusty"" talk, when a pilot arrives in Rebel City with a flock that is inactive and older than a
  // day (at most once a day on the pilot's side): ""off"" = never; ""onePilot"" = the flock has one active pilot at most (health 0.1);
  // ""game"" = the game's own number (health 0.3, that is 3 active pilots at most).
  ""zombieFlockMode"": ""off"",

  ""tradeTaxes"": true,

  // Trade tokens (a reconstruction of the game's tradeOverworldStartingTokens / tradeOverworldGainTokenTime): in the open world a trade
  // request costs a token; a pilot starts with 2 (the most they can hold) and gets one more every 60 seconds. -1 = those numbers.
  // false = no limit. The Nexus, the dungeons and sale stalls are never limited.
  ""tradeTokens"": true,
  ""tradeTokensAtStart"": -1,
  ""tradeTokenSeconds"": -1,

  // Chat speed limit (the game's own: the ""quick_chat"" config). true = the server drops the lines of a player who types faster than
  // the game's client allows (2 lines at once, then one a second). chatRateFactor 2 = the server refills the limit twice as fast as the
  // client (1.1 = the game's own server, 10% more lenient than the client). chatRateWarn true = the player whose lines are dropped is told.
  ""chatRateLimit"": true,
  ""chatRateFactor"": 2,
  ""chatRateWarn"": true
}";

    public static void Apply(string path, Action<string, string>? log)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        NetworkFileKeys.AddMissing(path, Snippet, log, "SOCIAL");
    }
}
