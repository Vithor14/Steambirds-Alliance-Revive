namespace SteambirdsReleaseTools.Videos;

internal sealed record CompareUnit(string I, int Reference, int Ai, int Hit);

// The AI's reading against a reference made by hand, at the frames both have: how many of the reference's units the AI
// found (recall), how many of the AI's are in the reference (precision), and the same for each unit. The AI's reading is
// built without your corrections: what is measured is its own answer.
internal sealed class Comparison
{
    public int Frames { get; set; }
    public int Reference { get; set; }              // species seen per frame, summed
    public int Ai { get; set; }
    public int Hits { get; set; }
    public int Scenes { get; set; }                 // frames where both agree on the kind of scene
    public int SceneFrames { get; set; }
    public List<CompareUnit> Units { get; set; } = [];

    public static Comparison Of(ViewReading ai, ViewReading reference)
    {
        var result = new Comparison();
        var units = new Dictionary<string, (int Ref, int Ai, int Hit)>(StringComparer.OrdinalIgnoreCase);
        var byTime = ai.Frames.Where(f => !f.Nr).ToList();
        foreach (var truth in reference.Frames.Where(f => !f.Nr))
        {
            var mine = byTime.FirstOrDefault(f => Math.Abs(f.T - truth.T) <= ai.Step / 2.0);
            if (mine == null) continue;
            result.SceneFrames++;
            if (mine.S == truth.S) result.Scenes++;
            if (truth.S != "luta") continue;
            result.Frames++;
            var expected = truth.G.Select(g => g.I).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var found = mine.G.Select(g => g.I).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var id in expected.Union(found, StringComparer.OrdinalIgnoreCase))
            {
                var (r, a, h) = units.GetValueOrDefault(id);
                var inRef = expected.Contains(id);
                var inAi = found.Contains(id);
                units[id] = (r + (inRef ? 1 : 0), a + (inAi ? 1 : 0), h + (inRef && inAi ? 1 : 0));
                result.Reference += inRef ? 1 : 0;
                result.Ai += inAi ? 1 : 0;
                result.Hits += inRef && inAi ? 1 : 0;
            }
        }
        result.Units = units.Select(u => new CompareUnit(u.Key, u.Value.Ref, u.Value.Ai, u.Value.Hit))
            .OrderByDescending(u => u.Reference).ThenByDescending(u => u.Ai).ToList();
        return result;
    }
}
