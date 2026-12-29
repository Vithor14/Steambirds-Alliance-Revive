namespace SteambirdsReleaseTools.Videos;

// One enemy of the truth at one moment, where it shows on the screen: Zone 0 is well inside it (an AI must see it), 1 is at
// the edge or is not something it must name (a wreck, scenery, a unit with no picture). Instance tells one enemy from another
// of the same kind, so that the page can move it smoothly between two moments.
internal sealed record Spot(double X, double Y, string Id, int Zone, int Instance);

internal sealed record FrameScore(double T, List<string> Must, List<string> Ai, List<string> Missed, List<string> Wrong);

internal sealed record UnitScore(string Id, int Shown, int Found, int Wrong);

internal sealed class RunScore
{
    public int Frames { get; set; }             // fight frames with truth
    public int Must { get; set; }               // kinds of enemy well inside the screen, summed over the frames
    public int Found { get; set; }
    public int Doubts { get; set; }             // missed, but offered among the units it could be
    public int Reported { get; set; }           // kinds the AI reported
    public int Wrong { get; set; }              // of them, not there at all
    public int Kinds { get; set; }              // different enemies on screen over the recording
    public int KindsFound { get; set; }
    public double? CountError { get; set; }     // average difference of how many, for the kinds found
    public int Appearances { get; set; }        // times an enemy came onto the screen
    public int AppearancesFound { get; set; }
    public double? Delay { get; set; }          // average seconds from coming onto the screen to first being seen
    public List<FrameScore> List { get; set; } = [];
    public List<UnitScore> Units { get; set; } = [];
}

// An AI's reading of a recording against what the server says was on the screen. Kinds are compared, as the readings give
// them: units that share a picture or a name are one kind, as nobody can tell them apart on screen.
internal static class Score
{
    private const double Margin = 0.08;          // how far past the edge a unit still may be named without being wrong
    private const double Inside = 0.02;          // how far inside the edge it must be to be expected
    private const long Near = 800;               // ms: the truth is written every half second

    public static List<Spot> Spots(TruthSample sample, GameCamera camera, UnitCatalog units, double aspect)
    {
        var zoom = camera.Zoom(sample);
        var spots = new List<Spot>();
        foreach (var unit in sample.Units)
        {
            if (unit.Ally) continue;
            var (x, y) = camera.Project(unit.X - sample.X, unit.Y - sample.Y, zoom, aspect);
            if (x < -Margin || x > 1 + Margin || y < -Margin || y > 1 + Margin) continue;
            var known = units.Get(unit.Unit);
            var expected = known != null && known.Kind != "scenery" && !unit.Wreck && !unit.Unit.EndsWith("DEATH", StringComparison.OrdinalIgnoreCase)
                           && x >= Inside && x <= 1 - Inside && y >= Inside && y <= 1 - Inside;
            spots.Add(new Spot(Math.Round(x, 3), Math.Round(y, 3), unit.Unit, expected ? 0 : 1, unit.Id));
        }
        return spots;
    }

    // late: how long after its frame's time the picture the AI saw was taken (Reading.PictureLate).
    public static RunScore Of(Trial trial, TruthFile truth, GameCamera camera, UnitCatalog units, ViewReading ai, double late)
    {
        var score = new RunScore();
        var aspect = trial.Height > 0 ? (double)trial.Width / trial.Height : 16.0 / 9;
        var same = new Kinds(units);
        var perUnit = new Dictionary<string, (string Id, int Shown, int Found, int Wrong)>(StringComparer.OrdinalIgnoreCase);
        var running = new Dictionary<string, (double From, bool Seen)>(StringComparer.OrdinalIgnoreCase);
        var shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var countErrors = new List<double>();
        var delays = new List<double>();
        var last = double.NegativeInfinity;

        foreach (var frame in ai.Frames.Where(f => !f.Nr && f.S == "luta").OrderBy(f => f.T))
        {
            var sample = truth.Near(trial.Start + (long)Math.Round((frame.T + late + trial.Offset) * 1000), Near);
            if (sample == null || sample.Dead) continue;
            score.Frames++;
            // A gap in the frames compared ends every appearance: who knows what happened in between.
            if (frame.T - last > ai.Step * 1.5) running.Clear();
            last = frame.T;

            var spots = Spots(sample, camera, units, aspect);
            var must = spots.Where(s => s.Zone == 0).GroupBy(s => same.Key(s.Id), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => (Id: g.First().Id, Count: g.Count()), StringComparer.OrdinalIgnoreCase);
            var extra = spots.GroupBy(s => same.Key(s.Id), StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var reported = new List<string>();
            var wrong = new List<string>();

            foreach (var group in frame.G.Where(g => g.I != "?"))
            {
                score.Reported++;
                reported.Add(group.I);
                var match = must.Keys.FirstOrDefault(k => !found.Contains(k) && same.Is(group.I, must[k].Id));
                if (match != null)
                {
                    found.Add(match);
                    var (id, count) = must[match];
                    // Anything from the expected count up to all there is (edges too) is right.
                    var all = extra.GetValueOrDefault(match, count);
                    countErrors.Add(group.P.Count < count ? count - group.P.Count : group.P.Count > all ? group.P.Count - all : 0);
                }
                else if (!spots.Any(s => same.Is(group.I, s.Id)))
                {
                    score.Wrong++;
                    wrong.Add(group.I);
                    var u = perUnit.GetValueOrDefault(same.Key(group.I), (group.I, 0, 0, 0));
                    perUnit[same.Key(group.I)] = (u.Item1, u.Item2, u.Item3, u.Item4 + 1);
                }
            }

            var missed = new List<string>();
            foreach (var (key, (id, _)) in must)
            {
                score.Must++;
                shown.Add(key);
                var was = found.Contains(key);
                if (was) { score.Found++; seen.Add(key); }
                else
                {
                    missed.Add(id);
                    if (frame.G.Any(g => g.Alt != null && g.Alt.Any(a => same.Is(a, id)))) score.Doubts++;
                }
                var u = perUnit.GetValueOrDefault(key, (id, 0, 0, 0));
                perUnit[key] = (id, u.Item2 + 1, u.Item3 + (was ? 1 : 0), u.Item4);

                if (!running.TryGetValue(key, out var appearance))
                {
                    appearance = (frame.T, false);
                    score.Appearances++;
                }
                if (was && !appearance.Seen)
                {
                    appearance.Seen = true;
                    score.AppearancesFound++;
                    delays.Add(frame.T - appearance.From);
                }
                running[key] = appearance;
            }
            foreach (var gone in running.Keys.Where(k => !must.ContainsKey(k)).ToList()) running.Remove(gone);
            score.List.Add(new FrameScore(frame.T, must.Values.Select(m => m.Id).ToList(), reported, missed, wrong));
        }

        score.Kinds = shown.Count;
        score.KindsFound = seen.Count;
        score.CountError = countErrors.Count > 0 ? Math.Round(countErrors.Average(), 2) : null;
        score.Delay = delays.Count > 0 ? Math.Round(delays.Average(), 1) : null;
        score.Units = perUnit.Values.Select(u => new UnitScore(u.Id, u.Shown, u.Found, u.Wrong))
            .OrderByDescending(u => u.Shown - u.Found + u.Wrong).ThenByDescending(u => u.Shown).ToList();
        return score;
    }

    // Where two AIs disagree: the frames where one names a kind the other does not.
    public static List<object> Disagreements(RunScore a, RunScore b, UnitCatalog units)
    {
        var same = new Kinds(units);
        var other = b.List.ToDictionary(f => Math.Round(f.T, 2));
        var result = new List<object>();
        foreach (var mine in a.List)
        {
            if (!other.TryGetValue(Math.Round(mine.T, 2), out var theirs)) continue;
            var onlyA = mine.Ai.Where(i => !theirs.Ai.Any(j => same.Is(i, j))).ToList();
            var onlyB = theirs.Ai.Where(j => !mine.Ai.Any(i => same.Is(i, j))).ToList();
            if (onlyA.Count + onlyB.Count == 0) continue;
            result.Add(new { mine.T, onlyA, onlyB, mine.Must });
        }
        return result;
    }

    // Two units are one kind when they share the picture or the name.
    private sealed class Kinds(UnitCatalog units)
    {
        public string Key(string id) => units.Get(id) is { } u ? u.Art : id;

        public bool Is(string a, string b)
        {
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            var x = units.Get(a);
            var y = units.Get(b);
            return x != null && y != null && (string.Equals(x.Art, y.Art, StringComparison.OrdinalIgnoreCase)
                || x.Name.Length > 0 && string.Equals(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
