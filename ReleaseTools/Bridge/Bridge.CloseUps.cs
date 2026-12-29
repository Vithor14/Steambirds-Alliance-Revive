using System.Text.Json;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The close look at one unit and its package for Claude Code (Videos\CloseLook.cs, ClosePack.cs).
internal sealed partial class Bridge
{
    private CloseStore _closeUps = null!;
    private Dossiers _dossiers = null!;
    private ClosePack _closePack = null!;

    private void StartCloseUps()
    {
        _closeUps = new CloseStore(_paths.Data);
        _dossiers = new Dossiers(_paths, _units, _barks, _places);
        _closePack = new ClosePack(_paths, _dossiers, _closeUps, _places);
        _reader.UseCloseUps(_closeUps, _dossiers);
        _reader.CloseUpDone += unit => Event("closeUpDone", new { unit, name = _units.Get(unit)?.Label ?? unit });
    }

    private async Task<object?> CloseUps(string command, JsonElement args)
    {
        var unit = Text(args, "unit");
        switch (command)
        {
            case "closePlan": return ClosePlan(unit);
            case "closeStart": return CloseStart(args);
            case "closeCancel": _reader.CancelCloseUp(unit); return QueueData();
            case "closeDelete":
                _reader.CancelCloseUp(unit);
                if (CloseStore.IsId(unit)) _closeUps.Delete(unit);
                return QueueData();
            case "closeRestore":
                if (!CloseStore.IsId(unit) || !_closeUps.Restore(unit)) throw new InvalidOperationException(Strings.T("It cannot be brought back any more."));
                return QueueData();
            case "closeReport": return CloseReport(unit);
            case "packInfo": return PackInfo(unit);
            case "packMake":
                await _closePack.Make(unit, Sightings(unit).Select(s => (s.Video, Stretches(s.Video, s.Seen, s.Step))).ToList(), _videos.Find,
                    id => _videos.ViewReading(id).Reading?.GameVersion ?? "");
                return new { folder = _closePack.Folder(unit), message = _closePack.Message(unit) };
            default: throw new InvalidOperationException("Unknown command: " + command);
        }
    }

    // The videos that show a unit, with their readings' stretches, the ones by its name first and then the longest.
    private List<(VideoEntry Video, Seen Seen, int Step, bool Checked)> Sightings(string unit)
    {
        var found = new List<(VideoEntry Video, Seen Seen, int Step, bool Checked)>();
        foreach (var video in _videos.Videos.Where(v => v.Off == null))
        {
            var summary = SummaryOf(video, false) ?? SummaryOf(video, true);
            if (summary == null) continue;
            foreach (var (id, where) in summary.Seen)
                if (id.Equals(unit, StringComparison.OrdinalIgnoreCase)) found.Add((video, where, summary.Step, summary.Checked));
        }
        return found.OrderByDescending(f => f.Seen.Named > 0).ThenByDescending(f => f.Seen.Runs.Sum(r => r.B - r.A)).ToList();
    }

    // The runs of a unit in a video joined across short gaps, with a little before and after them.
    private static List<CloseStretch> Stretches(VideoEntry video, Seen seen, int step)
    {
        var joined = new List<CloseStretch>();
        foreach (var run in seen.Runs.OrderBy(r => r.A))
            if (joined.Count > 0 && run.A - joined[^1].B <= step * 2 + 0.5) joined[^1].B = Math.Max(joined[^1].B, run.B);
            else joined.Add(new CloseStretch { Video = video.Id, A = run.A, B = run.B });
        var length = video.Duration > 0 ? video.Duration : joined.Count > 0 ? joined[^1].B + step : 0;
        foreach (var s in joined)
        {
            s.A = Math.Max(0, Math.Floor(s.A - 3));
            s.B = Math.Min(length, Math.Ceiling(s.B + 2));
        }
        return joined;
    }

    private object ClosePlan(string unit)
    {
        var u = _units.Get(unit) ?? throw new InvalidOperationException(Strings.T("This unit is not in the game data of this PC."));
        var stretches = new List<object>();
        double chosen = 0;
        var ticked = 0;
        // The best ones come ticked: up to about three minutes.
        // Your own recordings last and unticked: they show the project's units, not how the original game moved them.
        foreach (var (video, seen, step, check) in Sightings(unit).OrderBy(s => s.Video is { File: not null, Original: false } ? 1 : 0))
        foreach (var s in Stretches(video, seen, step).OrderByDescending(s => s.B - s.A))
        {
            var on = ticked < 3 && chosen < 180 && video is not { File: not null, Original: false };
            if (on) { ticked++; chosen += s.B - s.A; }
            stretches.Add(new { video = video.Id, a = s.A, b = s.B, on, named = seen.Named > 0, check });
        }
        var videos = _videos.Videos.Where(v => v.Off == null).Select(v => new { v.Id, v.Title, v.Duration, file = v.File != null, own = v is { File: not null, Original: false } }).ToList();
        var config = _videos.Config;
        var day = _videos.Quota(Reader.QuotaDayNow());
        return new
        {
            unit = u.Id, name = u.Label, stretches, videos,
            fps = CloseLook.DefaultFps, maxPart = CloseLook.MaxPart, model = config.Model, plan = config.Plan,
            models = ModelLimits.Models.Select(m => new { id = m, rpd = config.Of(m).Rpd, used = day.Asked(m), price = Reader.Price(m).In }),
            hasKey = _keys.Has("gemini"),
            job = JobState(_closeUps.Load(unit)),
        };
    }

    private object CloseStart(JsonElement args)
    {
        var unit = Text(args, "unit");
        if (_units.Get(unit) == null) throw new InvalidOperationException(Strings.T("This unit is not in the game data of this PC."));
        if (!_keys.Has("gemini")) throw new InvalidOperationException(Strings.T("There is no Gemini key yet: type it in Settings."));
        var videos = _videos.Videos.ToDictionary(v => v.Id);
        var stretches = new List<CloseStretch>();
        foreach (var item in args.GetProperty("stretches").EnumerateArray())
        {
            var id = Text(item, "video");
            if (!videos.TryGetValue(id, out var video) || video.Off != null) throw new InvalidOperationException(Strings.T("This video is not on the list."));
            var end = video.Duration > 0 ? video.Duration : double.MaxValue;
            var (a, b) = (Math.Max(0, Math.Floor(Num(item, "a"))), Math.Min(end, Math.Ceiling(Num(item, "b"))));
            if (b - a < 1) throw new InvalidOperationException(Strings.T("A stretch ends before it starts."));
            stretches.Add(new CloseStretch { Video = id, A = a, B = b });
        }
        if (stretches.Count == 0) throw new InvalidOperationException(Strings.T("No stretch is ticked."));
        if (stretches.Sum(s => s.B - s.A) > 1800) throw new InvalidOperationException(Strings.T("That is more than 30 minutes of video: a close look is for a few stretches."));

        var model = Text(args, "model");
        var look = new CloseLook
        {
            Unit = _units.Get(unit)!.Id,
            Model = ModelLimits.Models.Contains(model) ? model : _videos.Config.Model,
            Fps = (int)Math.Clamp(Num(args, "fps") is > 0 and var fps ? fps : CloseLook.DefaultFps, 2, 4),
            Language = Strings.All.Count > 0 ? "Brazilian Portuguese" : "English",
            Parts = CloseLook.Split(stretches.OrderBy(s => s.Video).ThenBy(s => s.A)),
            Asked = DateTime.Now,
        };
        if (_closeUps.Load(look.Unit)?.Shown is { Results.Count: > 0 } before)
        {
            before.Earlier = null;
            look.Earlier = before;
        }
        _reader.LookClose(look);
        return QueueData();
    }

    // The run asked last; "readable" also counts the report kept from the run before.
    private object? JobState(CloseLook? look) => look == null ? null : State(look, _videos.CloseUps.Contains(look.Unit));

    private static object State(CloseLook look, bool queued) => new
    {
        unit = look.Unit, parts = look.Parts.Count, done = look.Results.Count, finished = look.Finished, error = look.Error,
        queued, asked = look.Asked, model = look.Model, fps = look.Fps, readable = look.Shown.Results.Count > 0,
        tokens = look.Usage.InputTokens + look.Usage.OutputTokens, requests = look.Usage.Requests,
    };

    private object CloseReport(string unit)
    {
        var look = _closeUps.Load(unit) ?? throw new InvalidOperationException(Strings.T("There is no close look of this unit yet."));
        var shown = look.Shown;
        var videos = shown.Parts.Select(p => p.Video).Distinct().Select(_videos.Find).OfType<VideoEntry>()
            .ToDictionary(v => v.Id, v => new { v.Title, file = v.File != null });
        // While a newer run has watched nothing, the report is the one before it, and the newer run is told beside it.
        return new { job = State(shown, shown == look && _videos.CloseUps.Contains(unit)), newer = shown == look ? null : JobState(look), results = shown.Results, videos };
    }

    private object PackInfo(string unit)
    {
        var d = _dossiers.Of(unit);
        var sightings = Sightings(unit);
        var look = _closeUps.Load(unit);
        var ai = d.Brains.OrderByDescending(b => b.MadeBy is "hand" or "assisted").FirstOrDefault();
        return new
        {
            unit = d.Unit.Id, name = d.Unit.Label, health = d.Unit.Health, speed = d.Unit.MaxSpeed, guns = d.Guns.Count, lines = d.Lines.Count,
            summons = d.Summons.Select(s => s.Label).Distinct().Take(6).ToList(),
            videos = sightings.Select(s => s.Video.Id).Distinct().Count(),
            moments = sightings.Sum(s => s.Seen.Runs.Count),
            report = JobState(look),
            original = d.Originals.FirstOrDefault()?.Name,
            ai = ai == null ? null : new { name = ai.Name, madeBy = ai.MadeBy },
            folder = _closePack.Folder(d.Unit.Id),
            made = File.Exists(_closePack.RequestFile(d.Unit.Id)),
        };
    }
}
