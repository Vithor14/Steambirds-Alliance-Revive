namespace SteambirdsShared;

// How plane upgrades stack, matching the client (MultiplicativeStatMod.Times and AdditiveStatMod.Times) and how several
// upgrades share one stat's cap (GameStatModifiers.ResolveUpgradesForStat walks them in order and stops at the cap).
// Compiled into the server (it applies the test loadout) and the launcher (the level selectors show the same numbers).
public static class UpgradeStack
{
    public const string GodUpgradeId = "upgrade_god";
    public const string MathMultiply = "multiply";
    public const string MathAdd = "add";
    public const string MathPostAdd = "postadd";

    public sealed class Stat
    {
        public string Id = "";
        public string Name = "";
        public string Math = MathAdd;
        public float Amount;
    }

    public sealed class Upgrade
    {
        public string Id = "";
        public string Name = "";
        public List<Stat> Stats = new List<Stat>();
    }

    // upgrade_god first, then by id, so the god bonus keeps the cap when everything is asked for at once.
    public static List<Upgrade> GodFirst(IEnumerable<Upgrade> upgrades)
    {
        return upgrades
            .OrderBy(u => string.Equals(u.Id, GodUpgradeId, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(u => u.Id, StringComparer.Ordinal)
            .ToList();
    }

    // The client's combined multiplier minus 1 (0.01 is +1%). A multiplier above 1 stacks in a straight line
    // (x1.01 fifty times is +50%). A multiplier of 1 or less compounds (x0.97 fifty times is 0.97 to the 50th).
    public static double MultiplyFraction(float amount, int level)
    {
        if (level <= 0) return 0;
        if (amount > 1f) return (amount - 1d) * level;
        if (amount > 0f) return Math.Pow(amount, level) - 1d;
        return 0;
    }

    // Flat bonuses (Add and PostAdd) stack by adding the amount once per level.
    public static double FlatTotal(float amount, int level) => level <= 0 ? 0 : amount * level;

    // The most levels that still fit every stat this upgrade changes, using whatever room `cap` reports.
    public static int OwnCap(Upgrade upgrade, Func<string, int> cap)
    {
        int count = int.MaxValue;
        bool any = false;
        foreach (Stat stat in upgrade.Stats)
        {
            if (stat.Id.Length == 0) continue;
            any = true;
            count = Math.Min(count, Math.Max(0, cap(stat.Id)));
        }
        if (!any) return 1;
        return count == int.MaxValue ? 0 : count;
    }

    // How high this upgrade can go while the other levels stay where they are.
    public static int Room(Upgrade upgrade, IReadOnlyList<Upgrade> all, IReadOnlyDictionary<string, int> levels, Func<string, int> cap)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Upgrade other in all)
        {
            if (string.Equals(other.Id, upgrade.Id, StringComparison.OrdinalIgnoreCase)) continue;
            if (!levels.TryGetValue(other.Id, out int level) || level <= 0) continue;
            foreach (Stat stat in other.Stats)
            {
                if (stat.Id.Length == 0) continue;
                used[stat.Id] = (used.TryGetValue(stat.Id, out int n) ? n : 0) + level;
            }
        }
        return OwnCap(upgrade, id => Math.Max(0, cap(id) - (used.TryGetValue(id, out int n) ? n : 0)));
    }

    // `requested` is the level asked for each id (missing counts as 0). Earlier upgrades in `ordered` keep their levels;
    // a later one gets what is left of every stat it changes.
    public static Dictionary<string, int> Resolve(IReadOnlyList<Upgrade> ordered, IReadOnlyDictionary<string, int> requested, Func<string, int> cap)
    {
        var used = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Upgrade upgrade in ordered)
        {
            int asked = requested.TryGetValue(upgrade.Id, out int want) ? Math.Max(0, want) : 0;
            int room = OwnCap(upgrade, id => Math.Max(0, cap(id) - (used.TryGetValue(id, out int n) ? n : 0)));
            int take = Math.Min(asked, room);
            if (take <= 0) continue;
            result[upgrade.Id] = take;
            foreach (Stat stat in upgrade.Stats)
            {
                if (stat.Id.Length == 0) continue;
                used[stat.Id] = (used.TryGetValue(stat.Id, out int n) ? n : 0) + take;
            }
        }
        return result;
    }

    // What the test loadout used before each upgrade had its own level: god items ask for upgrade_god at the cap,
    // and max upgrades ask for every upgrade at the cap. Resolve then lets upgrade_god keep a stat they share.
    public static Dictionary<string, int> LegacyRequest(IReadOnlyList<Upgrade> ordered, bool godItems, bool maxUpgrades, Func<string, int> cap)
    {
        var requested = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!godItems && !maxUpgrades) return requested;
        foreach (Upgrade upgrade in ordered)
        {
            bool god = string.Equals(upgrade.Id, GodUpgradeId, StringComparison.OrdinalIgnoreCase);
            if (god)
            {
                if (!godItems) continue;
            }
            else if (!maxUpgrades)
            {
                continue;
            }
            int count = OwnCap(upgrade, cap);
            if (count > 0) requested[upgrade.Id] = count;
        }
        return requested;
    }

    public static Dictionary<string, int> LegacyLevels(IReadOnlyList<Upgrade> ordered, bool godItems, bool maxUpgrades, Func<string, int> cap) =>
        Resolve(ordered, LegacyRequest(ordered, godItems, maxUpgrades, cap), cap);
}
