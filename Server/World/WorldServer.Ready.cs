using SteambirdsAi;

// world.json enemies.readyOnly: the open world only spawns finished units. A unit is finished when the AI it would run in that
// biome is one made for units and marked ready (AiCredits); with only a generic AI, when a formation it is born with is ready
// (AiLibrary.IsFinishedUnit). What it filters: the groups of the spawn sites, the units a biome keeps (bosses included), the
// guards of Meowza, event bosses and the quest pointer. What it leaves alone: the units a tutorial mission asks for, a boss the
// host asks for (launcher, /eventboss, /enemy), formation pieces and summons (part of the unit that brings them). Boss arenas
// are part of the map, so the arena of an unfinished boss stays, empty.
public static partial class WorldServer
{
    private static bool ReadyOnly => WorldSettingsFile.Current.Enemies.ReadyOnly;

    private static bool IsBossOfRegion(string regionName, string unit)
    {
        WorldData.Region? region = WorldData.Regions.FirstOrDefault(r => r.Name.Equals(regionName, StringComparison.OrdinalIgnoreCase));
        return region != null && SteambirdsShared.WorldBiomeMinimum.BuiltInCount(regionName, unit) == 0 &&
               WorldEnemyPools.BossChoicesFor(region).Any(b => b.Name.Equals(unit, StringComparison.OrdinalIgnoreCase));
    }

    // Whether a unit of a biome may spawn. Always true when readyOnly is off. asBoss null = a boss of that biome is one.
    internal static bool Finished(string regionName, string unit, bool? asBoss = null)
    {
        if (!ReadyOnly) return true;
        string ai = asBoss ?? IsBossOfRegion(regionName, unit) ? BossAi(regionName, unit, true) : WorldAiOf(regionName, unit);
        return Enemies.IsFinishedUnit(ai, FormationsOfBiomeUnit(regionName, unit));
    }

    // Every formation the unit can be born with in the biome: its forms there, else the one bound to it (none when the host
    // picked an AI instead).
    private static List<FormationFile> FormationsOfBiomeUnit(string regionName, string unit)
    {
        var found = new List<FormationFile>();
        IReadOnlyList<string> forms = WorldEnemyLists.FormsOf(regionName, unit);
        if (forms.Count > 0)
        {
            foreach (string form in forms)
                if (!FormationLibrary.IsNoFormation(form) && Formations.Library.Get(form) is FormationFile file) found.Add(file);
            return found;
        }
        string choice = Formations.Library.BiomeChoice("", WorldEnemyLists.HostAi(regionName, unit));
        if (!FormationLibrary.IsNoFormation(choice) && Formations.For(unit) is FormationFile own) found.Add(own);
        return found;
    }

    // The groups of a biome without the unfinished units; a group left with nobody is dropped.
    private static List<WorldEnemyPools.Family> FinishedGroups(List<WorldEnemyPools.Family> pool, WorldSettings.EnemySettings settings,
        string regionName)
    {
        var result = new List<WorldEnemyPools.Family>();
        foreach (WorldEnemyPools.Family family in pool)
        {
            List<string> leaders = family.Leaders.Where(u => Finished(regionName, u, false)).ToList();
            List<string> members = family.Members.Where(u => Finished(regionName, u, false)).ToList();
            // A piece of a leader that was left out would come loose, without the formation it belongs to.
            if (leaders.Count < family.Leaders.Count)
            {
                HashSet<string> pieces = PiecesOf(family, settings, regionName);
                members.RemoveAll(u => pieces.Contains(u) && family.Counts?.ContainsKey(u) != true);
            }
            if (leaders.Count == 0 && members.Count == 0) continue;
            var kept = new WorldEnemyPools.Family { Name = family.Name, Solo = family.Solo, Counts = family.Counts };
            kept.Leaders.AddRange(leaders);
            kept.Members.AddRange(members);
            result.Add(kept);
        }
        return result;
    }

    private static bool IsGuard(Session s, string regionName, string unit) =>
        s.GuardsLeft.TryGetValue(KeepKey(regionName, unit), out int left) && left > 0;

    // Says in the log what readyOnly leaves out of this world, once when it is built.
    private static void LogUnfinished(Session s, WorldSettings settings, Action<string, string> log)
    {
        if (!settings.Enemies.ReadyOnly) return;
        var spawning = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var left = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (WorldData.Region region in WorldData.Regions.Where(r => r.SortOrder >= 0))
        {
            if (!s.Sites.Any(site => site.Region == region)) continue;
            foreach (WorldEnemyPools.Family family in WorldEnemyPools.For(region))
                foreach (string unit in family.Leaders.Concat(family.Members))
                    (Finished(region.Name, unit, false) ? spawning : left).Add(unit);
            foreach ((string unit, int _) in WorldEnemyLists.Minimums(region.Name))
                (Finished(region.Name, unit) ? spawning : left).Add(unit);
        }
        left.ExceptWith(spawning);
        log("WORLD", "[world] enemies.readyOnly: " + spawning.Count + " finished unit(s) spawn, " + left.Count + " left out" +
            (left.Count > 0 ? ": " + string.Join(", ", left.OrderBy(u => u, StringComparer.OrdinalIgnoreCase)) : ""));
    }
}
