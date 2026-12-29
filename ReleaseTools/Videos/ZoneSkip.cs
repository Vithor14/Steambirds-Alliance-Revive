namespace SteambirdsReleaseTools.Videos;

// Which stretches of a video the reading takes, and which it leaves out because their zone is skipped (Zones > Skip).
// Only a zone name read on screen counts, never the look of the ground. The name disappears now and then, so one read at a
// look also counts for the looks up to a minute from it, in the same run of the fight.
internal static class ZoneSkip
{
    private const double Carry = 60;

    // The stretches between two looks of the triage that are wanted by what they show: Read is what the reading takes,
    // LeftOut what it leaves because of the zone. The frame before a fight is read too, so its beginning is not lost.
    public static (List<Span> Read, List<Span> LeftOut) Split(IReadOnlyList<TriageFrame> triage, double duration, VideoConfig config)
    {
        var skipped = Looks(triage, config.SkipPlaces);
        var read = new List<Span>();
        var left = new List<Span>();
        for (int i = 0; i < triage.Count; i++)
        {
            var next = i + 1 < triage.Count ? i + 1 : i;
            if (config.Skips(triage[i].S) && config.Skips(triage[next].S)) continue;
            var wanted = !config.Skips(triage[i].S) && !skipped[i] || !config.Skips(triage[next].S) && !skipped[next];
            (wanted ? read : left).Add(new Span(triage[i].T, i + 1 < triage.Count ? triage[i + 1].T : duration));
        }
        return (read, left);
    }

    // For each look of the triage, whether it shows a fight in a zone that is skipped.
    private static bool[] Looks(IReadOnlyList<TriageFrame> triage, IReadOnlyCollection<string> zones)
    {
        var skipped = new bool[triage.Count];
        if (zones.Count == 0) return skipped;
        for (int i = 0; i < triage.Count; i++)
            if (triage[i].S == "luta") skipped[i] = zones.Contains(NameAt(triage, i));
        return skipped;
    }

    // The zone name that counts at a look: its own, else the last one read before it in the same fight, else the first one
    // after it; "" when none was read close enough.
    private static string NameAt(IReadOnlyList<TriageFrame> triage, int i)
    {
        for (int j = i; j >= 0 && triage[j].S == "luta" && triage[i].T - triage[j].T <= Carry; j--)
            if (Named(triage[j])) return triage[j].Pl;
        for (int j = i + 1; j < triage.Count && triage[j].S == "luta" && triage[j].T - triage[i].T <= Carry; j++)
            if (Named(triage[j])) return triage[j].Pl;
        return "";
    }

    private static bool Named(TriageFrame look) => look.Pl.Length > 0 && look.Pl != "nexus";
}
