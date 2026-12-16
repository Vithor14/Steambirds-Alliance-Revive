namespace SteambirdsShared;

// How full the open world is around each player (world.json > enemies > density).
//
// The spacing of the spawn sites and the count of enemies each player keeps are both multiplied by this one number, so the
// launcher and the server cannot disagree. 1 keeps the spacing the host typed and gives each player that per-player count.
// 2 (the default) places twice as many sites (the spacing is divided by the square root of the density, and the count of sites
// grows with the area) and lets each player keep twice as many enemies alive nearby. Before this, one cap was shared by every
// player in the world.
//
// Players close together share one count (a group of players is one owner: Server\World\WorldServer.Sites.cs), and a whole map
// region has a limit of its own (enemies.maxAlivePerRegion), so three players side by side no longer make three times the enemies.
public static class WorldEnemyDensity
{
    public const float Default = 2f;
    public const float Min = 0.5f;
    public const float Max = 4f;

    // Most enemies one player (or one group of players close together) keeps after the density is applied, and most the whole world
    // holds at once.
    public const int PerPlayerMax = 600;
    public const int WorldMax = 1500;

    // The most "maxAlive" can be before the density is applied.
    public const int MaxAliveLimit = 300;

    // The most enemies from spawn sites one map region keeps at once, whoever is in it (enemies.maxAlivePerRegion). 0 = no limit.
    public const int RegionDefault = 400;
    public const int RegionMax = 3000;

    // Room above the spawn sites' count for what the units make themselves (summons, missiles, formation pieces, bosses of an
    // event): the instance limit is the sites' limit plus this, so a full world does not refuse a Zookeeper's fence or a boss's minions.
    public const int SummonHeadroom = 300;

    // 0 or a negative value is a missing key: the default. Anything else stays inside the slider.
    public static float Clamp(float density)
    {
        if (density <= 0f) return Default;
        return Math.Clamp(density, Min, Max);
    }

    // Tiles between spawn sites once the density is applied. Smaller = more sites. Density 1 returns the spacing as given
    // (already inside the host's 1.5 to 30). The floor of 1 tile lets a high density pack sites closer than that minimum.
    public static float SpacingTiles(float siteSpacingTiles, float density)
    {
        float spacing = Math.Clamp(siteSpacingTiles, 1.5f, 30f);
        return Math.Clamp(spacing / MathF.Sqrt(Clamp(density)), 1f, 30f);
    }

    // Enemies from spawn sites one player keeps alive. maxAlive is the count before density (the old shared cap).
    public static int PerPlayer(int maxAlive, float density)
    {
        int baseCap = Math.Clamp(maxAlive, 1, MaxAliveLimit);
        int count = (int)Math.Round(baseCap * Clamp(density), MidpointRounding.AwayFromZero);
        return Math.Clamp(count, 1, PerPlayerMax);
    }

    // The world stops spawning at this many, so several players cannot fill the server with every one's full count. "players" is the
    // number of groups of players (players close together count once).
    public static int WorldCap(int maxAlive, float density, int players)
    {
        int per = PerPlayer(maxAlive, density);
        int n = Math.Max(1, players);
        return Math.Clamp(per * n, per, WorldMax);
    }
}
