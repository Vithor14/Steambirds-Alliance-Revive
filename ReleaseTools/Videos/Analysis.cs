namespace SteambirdsReleaseTools.Videos;

// What the analysis screen shows of one reading: the AI's frames with your corrections on top, one entry per species in
// each frame, the scenes, when each species is on screen, and the questions left for you. This is the only place that works
// it out; the page only draws it.

internal sealed record ViewGroup(string I, List<double[]> P, string H, int C, List<string>? Alt, bool D, bool Near, int You, int Rd);

internal sealed class ViewFrame
{
    public double T { get; set; }
    public string S { get; set; } = "luta";
    public string Pl { get; set; } = "";
    public List<string>? X { get; set; }
    public List<List<string>>? Who { get; set; }    // for each line of X, the units that may say it (the game's dialog lines)
    public bool Nr { get; set; }                    // a fight moment the AI has not read (yet)
    public bool Off { get; set; }                   // a fight moment left out because its zone is skipped (ZoneSkip.cs)
    public List<ViewGroup> G { get; set; } = [];
    public int N { get; set; }
}

internal sealed class ViewScene
{
    public string S { get; set; } = "";
    public string Pl { get; set; } = "";
    public double A { get; set; }
    public double B { get; set; }
    public string X { get; set; } = "";
    public bool Off { get; set; }
}

internal sealed class ViewRun
{
    public double A { get; set; }
    public double B { get; set; }
    public int N { get; set; }
}

internal sealed class ViewSpecies
{
    public string I { get; set; } = "";
    public bool Known { get; set; } = true;
    public int No { get; set; }
    public int Col { get; set; }
    public string Lab { get; set; } = "";
    public string Suf { get; set; } = "";
    public bool Mono { get; set; }
    public List<double> T { get; set; } = [];
    public List<double> Dt { get; set; } = [];      // frames where it is a doubt
    public List<ViewRun> Run { get; set; } = [];
    public int Max { get; set; }
    public double Best { get; set; }                // the second where it is seen best
    public List<string>? Alt { get; set; }
    public int Doubt { get; set; }
    public bool Clash { get; set; }                 // a doubt because the name read and the photo disagree
    public int Named { get; set; }
}

internal sealed class ViewNeed
{
    public string I { get; set; } = "";
    public List<string>? Alt { get; set; }
    public List<string> Ids { get; set; } = [];
    public List<int> Counts { get; set; } = [];
    public double First { get; set; }
    public bool Clash { get; set; }
}

internal sealed class ViewReading
{
    public string Source { get; set; } = "gemini";
    public string Model { get; set; } = "";
    public int Step { get; set; } = 5;
    public double Duration { get; set; }
    public bool Complete { get; set; }
    public bool Checked { get; set; }
    public string Top { get; set; } = "";
    public double Fight { get; set; }
    public double Skip { get; set; }
    public double Unread { get; set; }              // seconds of fight still to read
    public List<ViewFrame> Frames { get; set; } = [];
    public List<double> Looks { get; set; } = [];   // the frames the triage looked at
    public List<ViewScene> Scenes { get; set; } = [];
    public List<ViewSpecies> Species { get; set; } = [];
    public List<string> Ok { get; set; } = [];
    public List<ViewNeed> Need { get; set; } = [];
    public List<string> Warnings { get; set; } = [];
    public ReadingUsage Usage { get; set; } = new();
    public string GameVersion { get; set; } = "";
    public double Late { get; set; }                // Reading.PictureLate: what to add to a frame's time to show its picture
}

internal static class Analysis
{
    private const string Unknown = "?";
    private static readonly StringComparer Ids = StringComparer.OrdinalIgnoreCase;

    // Builds the view. It gives new species a number and a colour that then stay: the caller saves the reading when
    // numbersChanged is true.
    // With the settings, what the zones skipped leave unread shows as skipped, not as still to read.
    public static ViewReading Build(Reading reading, VideoEntry video, UnitCatalog units, Barks barks, out bool numbersChanged, VideoConfig? config = null)
    {
        var step = Math.Max(1, reading.Step);
        var duration = video.Duration > 0 ? video.Duration : reading.Frames.Count > 0 ? reading.Frames.Max(f => f.T) + step : 0;
        var view = new ViewReading
        {
            Source = reading.Source, Model = reading.Models.Count > 1 ? string.Join(" + ", reading.Models) : reading.Model, Step = step, Duration = duration,
            Complete = reading.Complete, Checked = reading.Checked != null, Warnings = reading.Warnings, Usage = reading.Usage,
            Looks = reading.Triage.Select(t => t.T).ToList(), GameVersion = reading.GameVersion, Late = reading.PictureLate,
        };

        var left = config is { SkipPlaces.Count: > 0 } ? ZoneSkip.Split(reading.Triage.OrderBy(t => t.T).ToList(), duration, config).LeftOut : [];
        var raw = Grid(reading, step, duration, view, left);
        Apply(reading, raw, step);
        FillPlaces(raw, video.Top ?? "", reading.Triage);
        Hear(raw, barks, units);

        // A name (or a line said) that agreed with the photo somewhere in the video settles a clash of the same unit elsewhere.
        var agreed = raw.SelectMany(r => r.Units).Where(u => u.H is "nome" or "fala" && !u.Clash).Select(u => u.I).ToHashSet(Ids);
        // one entry per species in a frame; the rows of one species (name read, or only its look) are kept inside
        var species = new Dictionary<string, ViewSpecies>(Ids);
        var places = new Dictionary<string, double>(StringComparer.Ordinal);
        ViewScene? last = null;
        for (int i = 0; i < raw.Count; i++)
        {
            var (frame, list) = raw[i];
            var end = i + 1 < raw.Count ? raw[i + 1].Frame.T : duration;
            var x = frame.X is { Count: > 0 } ? frame.X[0] : "";
            if (last != null && last.S == frame.S && last.Off == frame.Off && (frame.S != "luta" || last.Pl == frame.Pl))
            {
                last.B = end;
                if (last.X.Length == 0) last.X = x;
            }
            else view.Scenes.Add(last = new ViewScene { S = frame.S, Pl = frame.Pl, A = frame.T, B = end, X = x, Off = frame.Off });

            if (frame.S == "luta")
            {
                if (frame.Off) view.Skip += end - frame.T;
                else view.Fight += end - frame.T;
                if (frame.Pl.Length > 0) places[frame.Pl] = places.GetValueOrDefault(frame.Pl) + end - frame.T;
                if (frame.Nr) view.Unread += end - frame.T;
            }
            else view.Skip += end - frame.T;

            foreach (var group in Group(list, units))
            {
                var named = group.Named || NeighbourNamed(raw, i, group.I);
                var alt = group.Alt;
                var certainty = group.C;
                var near = false;
                var clash = group.H == "nome" && group.Clash && !agreed.Contains(group.I);
                if (group.H == "nome") { if (!clash) alt = null; }
                else if (group.H == "fala") alt = null;
                else if (alt != null && named) { alt = null; near = true; certainty = Math.Max(certainty, 85); }
                var doubt = alt != null || certainty < 62 || group.I == Unknown;
                frame.G.Add(new ViewGroup(group.I, group.P, group.H, certainty, alt, doubt, near, group.You, group.Rd));
                frame.N += group.P.Count;

                if (!species.TryGetValue(group.I, out var s)) species[group.I] = s = new ViewSpecies { I = group.I, Known = units.Get(group.I) != null };
                s.T.Add(frame.T);
                s.Max = Math.Max(s.Max, group.P.Count);
                if (group.H == "nome" && !clash) s.Named++;
                if (doubt) { s.Doubt++; s.Dt.Add(frame.T); if (alt != null) s.Alt = alt; }
                if (clash) s.Clash = true;
                var run = s.Run.Count > 0 ? s.Run[^1] : null;
                if (run != null && Math.Abs(run.B - frame.T) < 0.01) { run.B = end; run.N = Math.Max(run.N, group.P.Count); }
                else s.Run.Add(new ViewRun { A = frame.T, B = end, N = group.P.Count });
            }
            view.Frames.Add(frame);
        }

        Best(view, species);
        numbersChanged = Numbers(reading, view, species.Values.ToList(), units);
        view.Top = places.Count > 0 ? places.OrderByDescending(p => p.Value).First().Key : video.Top ?? "";
        view.Ok = Confirmed(reading).ToList();
        view.Need = Questions(view);
        return view;
    }

    // --- the grid of frames -----------------------------------------------------------------------------

    // One frame every step of the video: what the AI read there, else what the triage saw.
    private static List<(ViewFrame Frame, List<RawUnit> Units)> Grid(Reading reading, int step, double duration, ViewReading view, List<Span> left)
    {
        var read = new Dictionary<int, RawFrame>();
        foreach (var frame in reading.Frames) read[(int)Math.Round(frame.T / step)] = frame;
        var triage = reading.Triage.OrderBy(t => t.T).ToList();
        var forced = reading.Forced.Concat(reading.Edits.Where(e => e.Op == "scene").Select(e => new Span(e.A, e.B))).ToList();

        var grid = new List<(ViewFrame, List<RawUnit>)>();
        var at = -1;
        for (int k = 0; k * step < duration - 0.01; k++)
        {
            double t = k * step;
            while (at + 1 < triage.Count && triage[at + 1].T <= t + 0.01) at++;
            var seen = triage.Count > 0 ? triage[Math.Max(0, at)] : null;
            var frame = new ViewFrame { T = t };
            var list = new List<RawUnit>();
            if (read.TryGetValue(k, out var detail))
            {
                frame.S = detail.S;
                frame.Pl = detail.Pl ?? seen?.Pl ?? "";
                frame.X = detail.X is { Count: > 0 } ? detail.X : null;
                list = detail.U.Select(u => new RawUnit { I = u.I, H = u.H, C = u.C, P = [.. u.P], Alt = u.Alt == null ? null : [.. u.Alt], Name = u.Name, Clash = u.Clash }).ToList();
            }
            else if (seen != null)
            {
                frame.S = seen.S;
                frame.Pl = seen.Pl;
                if (seen.Text.Length > 0 && Math.Abs(seen.T - t) < 0.01) frame.X = [seen.Text];
                frame.Nr = seen.S == "luta";
            }
            else
            {
                frame.S = grid.Count > 0 ? grid[^1].Item1.S : "luta";
                frame.Nr = true;
            }
            if (forced.Any(span => t >= span.A - 0.01 && t < span.B - 0.01))
            {
                if (frame.S != "luta") frame.Nr = !read.ContainsKey(k) || frame.Nr;
                frame.S = "luta";
            }
            else if (frame.Nr && frame.S == "luta" && left.Any(span => t >= span.A - 0.01 && t < span.B - 0.01))
            {
                frame.Nr = false;
                frame.Off = true;
            }
            grid.Add((frame, list));
        }
        return grid;
    }

    private static void Apply(Reading reading, List<(ViewFrame Frame, List<RawUnit> Units)> raw, int step)
    {
        foreach (var edit in reading.Edits)
        {
            switch (edit.Op)
            {
                case "swap":
                    var times = edit.Times?.Select(t => (int)Math.Round(t / step)).ToHashSet();
                    foreach (var (frame, list) in raw)
                    {
                        if (times != null && !times.Contains((int)Math.Round(frame.T / step))) continue;
                        foreach (var unit in list.Where(u => Ids.Equals(u.I, edit.I)))
                        {
                            unit.I = edit.To;
                            unit.Alt = null;
                            unit.C = 100;
                            unit.H = "voce";
                        }
                    }
                    break;
                case "remove":
                    foreach (var (frame, list) in raw.Where(r => Math.Abs(r.Frame.T - edit.T) < 0.01))
                        list.RemoveAll(u => Ids.Equals(u.I, edit.I));
                    break;
                case "add":
                    foreach (var (frame, list) in raw.Where(r => Math.Abs(r.Frame.T - edit.T) < 0.01))
                        list.Add(new RawUnit { I = edit.I, H = "voce", C = 100, P = [edit.P ?? [0.5, 0.3]] });
                    break;
                case "swapOne":
                case "removeOne":
                    foreach (var (frame, list) in raw.Where(r => Math.Abs(r.Frame.T - edit.T) < 0.01))
                        if (edit.P is { } point && TakePlane(list, edit.I, point) && edit.Op == "swapOne")
                            list.Add(new RawUnit { I = edit.To, H = "voce", C = 100, P = [point] });
                    break;
            }
        }
    }

    // Takes one plane of a unit off a frame: the one at that point.
    private static bool TakePlane(List<RawUnit> list, string unit, double[] point)
    {
        foreach (var entry in list.Where(u => Ids.Equals(u.I, unit)))
        {
            var at = entry.P.FindIndex(p => Math.Abs(p[0] - point[0]) < 1e-4 && Math.Abs(p[1] - point[1]) < 1e-4);
            if (at < 0) continue;
            entry.P.RemoveAt(at);
            if (entry.P.Count == 0) list.Remove(entry);     // the loop ends here: nothing of the list is read after
            return true;
        }
        return false;
    }

    // A line of the game read on screen tells who was there: it confirms a unit known only by its look, and settles a
    // look-alike doubt when only one of the candidates says it. It never adds a unit: who speaks may be off the screen.
    private static void Hear(List<(ViewFrame Frame, List<RawUnit> Units)> raw, Barks barks, UnitCatalog units)
    {
        foreach (var (frame, list) in raw)
        {
            if (frame.X == null) continue;
            var who = frame.X.Select(barks.Speakers).ToList();
            if (who.All(w => w.Count == 0)) continue;
            string Label(string id) => units.Get(id)?.Label ?? id;
            var speakers = who.SelectMany(w => w).ToHashSet(Ids);
            var names = speakers.Select(Label).ToHashSet(Ids);
            foreach (var entry in list.Where(e => e.H != "voce" && (e.H != "nome" || e.Clash)))
            {
                var alike = entry.Alt?.Where(speakers.Contains).ToList();
                var said = speakers.Contains(entry.I) || names.Contains(Label(entry.I)) ? entry.I
                    : alike?.Select(Label).Distinct(Ids).Count() == 1 ? alike[0] : null;
                if (said == null) continue;
                entry.I = said;
                entry.H = "fala";
                entry.C = Math.Max(entry.C, 90);
                entry.Alt = null;
                entry.Clash = false;
            }
            // each line is shown with those of its speakers that are in the frame, else with all of them (one per name)
            var here = list.Select(e => Label(e.I)).ToHashSet(Ids);
            frame.Who = who.Select(w => (w.Any(id => here.Contains(Label(id))) ? w.Where(id => here.Contains(Label(id))) : w)
                .DistinctBy(Label, Ids).ToList()).ToList();
        }
    }

    // A fight frame with no place takes it from the fight around it (up to a menu, the Nexus or a loading screen), else the
    // title's, else the zone the ground looked like in the closest frame of the triage.
    private static void FillPlaces(List<(ViewFrame Frame, List<RawUnit> Units)> raw, string top, List<TriageFrame> triage)
    {
        foreach (var (frame, _) in raw)
            if (frame.S != "luta" && frame.Pl == "nexus") frame.Pl = "";
        for (int i = 0; i < raw.Count; i++)
        {
            var frame = raw[i].Frame;
            if (frame.S != "luta" || (frame.Pl.Length > 0 && frame.Pl != "nexus")) continue;
            var found = "";
            for (int j = i - 1; j >= 0 && raw[j].Frame.S == "luta" && found.Length == 0; j--) found = raw[j].Frame.Pl;
            for (int j = i + 1; j < raw.Count && raw[j].Frame.S == "luta" && found.Length == 0; j++) found = raw[j].Frame.Pl == "nexus" ? "" : raw[j].Frame.Pl;
            frame.Pl = found.Length > 0 ? found : top.Length > 0 ? top : triage.Where(t => t.G.Length > 0).MinBy(t => Math.Abs(t.T - frame.T))?.G ?? "";
        }
    }

    private sealed class Grouping
    {
        public string I = "", H = "foto";
        public List<double[]> P = [];
        public List<string>? Alt;
        public int C, You, Rd;
        public bool Named, Clash;
    }

    private static IEnumerable<Grouping> Group(List<RawUnit> list, UnitCatalog units)
    {
        var groups = new List<Grouping>();
        foreach (var entry in list)
        {
            var group = groups.FirstOrDefault(g => Ids.Equals(g.I, entry.I));
            if (group == null) groups.Add(group = new Grouping { I = entry.I });
            group.P.AddRange(entry.P);
            if (entry.H == "voce") { group.You += entry.P.Count; continue; }
            if (entry.H == "nome") { group.H = "nome"; group.Named = true; group.Rd += entry.P.Count; }
            else if (entry.H == "fala" && group.H != "nome") group.H = "fala";
            group.C = Math.Max(group.C, entry.C);
            group.Clash |= entry.Clash;
            if (entry.Alt == null) continue;
            var name = units.Get(entry.I)?.Label;
            var other = entry.Alt.Where(a => Ids.Equals(a, entry.I) || units.Get(a)?.Label != name).Distinct(Ids).ToList();
            if (other.Count > 1) group.Alt = other;
        }
        foreach (var group in groups.Where(g => g.C == 0)) group.C = 100;
        return groups;
    }

    // The name read in a frame right before or after settles the same unit here.
    private static bool NeighbourNamed(List<(ViewFrame Frame, List<RawUnit> Units)> raw, int i, string unit)
    {
        foreach (var k in new[] { i - 1, i + 1, i - 2, i + 2 })
            if (k >= 0 && k < raw.Count && raw[k].Units.Any(u => u.H is "nome" or "fala" && Ids.Equals(u.I, unit))) return true;
        return false;
    }

    private static void Best(ViewReading view, Dictionary<string, ViewSpecies> species)
    {
        var score = new Dictionary<string, double>(Ids);
        foreach (var frame in view.Frames)
            foreach (var g in frame.G)
            {
                var value = (g.H is "nome" or "fala" && !g.D ? 100 : 0) + g.C + g.P.Count * 3;
                if (!score.TryGetValue(g.I, out var old) || value > old) { score[g.I] = value; species[g.I].Best = frame.T; }
            }
    }

    // The colour goes to the six seen most (bosses first) and the number follows the first appearance; both stay after
    // corrections. Units with the same name get the part of their ids that differs.
    private static bool Numbers(Reading reading, ViewReading view, List<ViewSpecies> species, UnitCatalog units)
    {
        var changed = false;
        var fresh = reading.Numbers.Count == 0;
        var ranked = species.OrderByDescending(s => units.Get(s.I)?.Kind == "boss").ThenByDescending(s => s.T.Count).ToList();
        for (int i = 0; i < ranked.Count; i++)
            ranked[i].Col = reading.Numbers.TryGetValue(ranked[i].I, out var old) ? old.Col : fresh && i < 6 ? i + 1 : 0;

        view.Species = species.OrderBy(s => s.T[0]).ToList();
        for (int i = 0; i < view.Species.Count; i++)
        {
            var s = view.Species[i];
            if (reading.Numbers.TryGetValue(s.I, out var kept)) s.No = kept.No;
            else
            {
                s.No = fresh ? i + 1 : 1 + reading.Numbers.Values.Select(n => n.No).DefaultIfEmpty(0).Max();
                reading.Numbers[s.I] = new SpeciesLook { No = s.No, Col = s.Col };
                changed = true;
            }
            var unit = units.Get(s.I);
            s.Lab = unit?.Label ?? (s.I == Unknown ? "" : s.I);
            s.Mono = unit != null && unit.Name.Length == 0 || unit == null && s.I != Unknown;
        }

        foreach (var same in view.Species.Where(s => units.Get(s.I)?.Name.Length > 0).GroupBy(s => s.Lab).Where(g => g.Count() > 1))
        {
            var list = same.ToList();
            var ids = list.Select(s => s.I).ToList();
            var k = 0;
            while (k < ids[0].Length && ids.All(x => k < x.Length && x[k] == ids[0][k])) k++;
            var underscore = k > 0 ? ids[0].LastIndexOf('_', Math.Max(0, k - 1)) : -1;
            if (underscore > 0 && ids.All(x => x.Length > k)) k = underscore + 1;
            var digits = ids.Select(x => System.Text.RegularExpressions.Regex.Match(x[Math.Min(k, x.Length)..], @"(\d+)\D*$").Groups[1].Value).ToList();
            for (int i = 0; i < list.Count; i++)
                list[i].Suf = digits[i].Length > 0 && digits.Count(d => d == digits[i]) == 1 ? digits[i] : ids[i][Math.Min(k, ids[i].Length)..];
        }
        return changed;
    }

    public static HashSet<string> Confirmed(Reading reading)
    {
        var ok = new HashSet<string>(Ids);
        foreach (var edit in reading.Edits.Where(e => e.Op == "ok")) ok.UnionWith(edit.Units ?? [edit.I]);
        return ok;
    }

    // One question for each pair of photos the AI could not tell apart, or each species it was not sure of.
    private static List<ViewNeed> Questions(ViewReading view)
    {
        var ok = view.Ok.ToHashSet(Ids);
        var by = new Dictionary<string, ViewNeed>(StringComparer.Ordinal);
        var list = new List<ViewNeed>();
        foreach (var s in view.Species.Where(s => s.Doubt > 0 && !ok.Contains(s.I)))
        {
            var key = s.Alt is { Count: > 1 } ? string.Join(",", s.Alt.OrderBy(a => a, Ids)).ToLowerInvariant() : s.I.ToLowerInvariant();
            if (!by.TryGetValue(key, out var need)) { by[key] = need = new ViewNeed { I = s.I, Alt = s.Alt, First = s.Dt[0] }; list.Add(need); }
            need.Clash |= s.Clash;
            need.Ids.Add(s.I);
            need.Counts.Add(s.Dt.Count);
            need.First = Math.Min(need.First, s.Dt[0]);
        }
        return list;
    }
}
