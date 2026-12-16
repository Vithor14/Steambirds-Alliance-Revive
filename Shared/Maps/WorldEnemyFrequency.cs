namespace SteambirdsShared;

// How often each enemy of a biome is picked by the open world's spawn sites (world-enemies.json > a region > "frequency").
//
// A spawn site picks one group of the biome, then the units of that group. Every unit has a frequency: 1 is the normal chance (and
// what a unit that is not in the file has), 0.25 is a quarter as often, 3 is three times as often, 0 never. Weak enemies can be made
// common and strong ones rare without touching the groups. The same numbers are used by the server (it picks) and the launcher
// (Server > Open world > Enemies of each biome shows the chance each group has), so the two cannot disagree.
//
// With every frequency at 1 nothing changes: each group has the same chance, and each leader, follower or solo enemy of a group
// the same share of it. The chance of a group is the mean frequency of the units that start it (its leaders, or its solo enemies):
// a group of two leaders, one at 1 and one at 0, is picked half as often as a group of one leader at 1.
public static class WorldEnemyFrequency
{
    public const float Default = 1f;
    public const float Max = 100f;

    // A number from the file: a missing or broken one is the default, and the rest stays between 0 and Max.
    public static float Clean(float value) => float.IsNaN(value) || float.IsInfinity(value) ? Default : Math.Clamp(value, 0f, Max);

    public static float Of(IReadOnlyDictionary<string, float>? map, string unit)
    {
        if (map == null) return Default;
        foreach (KeyValuePair<string, float> pair in map)
            if (pair.Key.Equals(unit, StringComparison.OrdinalIgnoreCase)) return Clean(pair.Value);
        return Default;
    }

    // The units that start a group: the leaders, or the members when it has no leader or is a group of solo enemies.
    public static IReadOnlyList<string> Heads(bool solo, IReadOnlyList<string> leaders, IReadOnlyList<string> members) =>
        solo || leaders.Count == 0 ? members : leaders;

    // The chance weight of a group (see the top): the mean frequency of its heads, leaving out the pieces of a formation (they are
    // not picked, WorldFormationPieces). A group that is only pieces counts them all. 0 when it has no head or every one is 0.
    public static float GroupWeight(bool solo, IReadOnlyList<string> leaders, IReadOnlyList<string> members, ISet<string> pieces,
        Func<string, float> frequencyOf)
    {
        IReadOnlyList<string> heads = Heads(solo, leaders, members);
        List<string> shown = heads.Where(unit => !pieces.Contains(unit)).ToList();
        if (shown.Count == 0) shown = heads.ToList();
        if (shown.Count == 0) return 0f;
        float total = 0f;
        foreach (string unit in shown) total += frequencyOf(unit);
        return total / shown.Count;
    }

    // One of the units, by frequency; roll is a number from 0 up to (not including) 1. Null when every one is 0 (or there are none).
    public static string? Pick(IReadOnlyList<string> units, Func<string, float> frequencyOf, double roll)
    {
        double total = 0;
        foreach (string unit in units) total += frequencyOf(unit);
        if (total <= 0) return null;
        double at = roll * total;
        string? last = null;
        foreach (string unit in units)
        {
            float weight = frequencyOf(unit);
            if (weight <= 0f) continue;
            last = unit;
            if (at < weight) return unit;
            at -= weight;
        }
        return last;
    }
}
