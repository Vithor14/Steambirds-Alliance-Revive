using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// Reads the videos of the queue, one request at a time: first a triage of the whole video (a frame every few seconds, to
// tell fights from the Nexus, menus and loading screens), then the fights at full detail, a few minutes of video at a time.
// Everything it has read is saved after each request, so stopping or closing the program loses nothing. Before a video is
// read, its first minutes say whether it is edited from cuts (Reader.Cuts.cs); such a one is left out. What runs side by
// side with what is in Reader.Lanes.cs.
internal sealed partial class Reader : IDisposable
{
    public const double FreeSecondsPerDay = 8 * 3600;   // YouTube video a day on the free plan
    private const int TriageFrames = 40;              // at least: more when more frames of a fight go in one request

    private readonly VideoStore _store;
    private readonly UnitCatalog _units;
    private readonly Places _places;
    private readonly PhotoSheets _sheets;
    private readonly Backgrounds _backgrounds;
    private readonly KeyStore _keys;
    private readonly Gemini _gemini;
    private readonly TrialStore _trials;
    private readonly TestAiStore _ais;
    private readonly Downloader _downloader;
    private readonly Dictionary<string, List<Sheet>> _drawn = [];
    private readonly Dictionary<string, (string Uri, string Name, string Mime, DateTime At)> _uploads = [];
    private readonly Dictionary<string, Queue<(DateTime At, long Tokens)>> _recent = [];   // each model's requests of the last minute
    private readonly CancellationTokenSource _closing = new();
    private int _looked, _leftOut;                                              // of the looks for cuts going on

    public Reader(VideoStore store, UnitCatalog units, Places places, PhotoSheets sheets, Backgrounds backgrounds, KeyStore keys, Gemini gemini, TrialStore trials, TestAiStore ais,
        Downloader downloader)
    {
        _downloader = downloader;
        downloader.Changed += Wake;        // one for the queue started or ended
        _trials = trials;
        _ais = ais;
        _store = store;
        _units = units;
        _places = places;
        _sheets = sheets;
        _backgrounds = backgrounds;
        _keys = keys;
        _gemini = gemini;
    }

    // Something of the queue or of a reading changed.
    public event Action? Changed;
    public event Action<string>? Finished;
    public event Action<string>? LeftOut;          // a video of the queue, left out for its cuts
    public event Action<int, int>? ChecksDone;     // the looks asked for are over: how many, how many left out
    public event Action<string, string, string>? TestDone;   // trial, AI, what went wrong ("" when it read it all)

    public static string ModelId(string model) => model == "lite" ? "gemini-3.5-flash-lite" : "gemini-helium";

    // US$ per million tokens, in and out, of the model's price list.
    public static (double In, double Out) Price(string model) => model == "lite" ? (0.30, 2.50) : (1.50, 7.50);

    // The day the quota counts: it starts at midnight in California.
    public static string QuotaDayNow() => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Pacific).ToString("yyyy-MM-dd");

    public static DateTime QuotaResetLocal()
    {
        var there = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Pacific).Date.AddDays(1);
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(there, DateTimeKind.Unspecified), Pacific).ToLocalTime();
    }

    private static TimeZoneInfo Pacific => TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time");

    public void Dispose()
    {
        _closing.Cancel();
        _nap.Cancel();
        _services.Dispose();
    }

    // A video is done with: read to the end, looked at for cuts, or left out.
    private async Task Finish(string id, StepResult done, bool check, string key, CancellationToken stop)
    {
        _store.Change(lib =>
        {
            lib.Checks.Remove(id);
            if (done != StepResult.Checked) lib.Queue.Remove(id);
        });
        if (!_store.Queue.Contains(id))
        {
            await Forget(id, key, stop);
            CleanQueueFolder(id);
        }
        if (done == StepResult.Read) Finished?.Invoke(id);
        else if (done == StepResult.LeftOut && !check) LeftOut?.Invoke(id);
        if (check) Looked(done == StepResult.LeftOut);
    }

    private void Looked(bool leftOut)
    {
        _looked++;
        if (leftOut) _leftOut++;
        if (_store.Checks.Count > 0) return;
        ChecksDone?.Invoke(_looked, _leftOut);
        _looked = _leftOut = 0;
    }

    private sealed class QuotaReached(DateTime until, string message) : Exception(message)
    {
        public DateTime Until { get; } = until;
    }

    private enum StepResult { More, Read, Checked, LeftOut }

    // One request. More: there is more of this video to read.
    private async Task<StepResult> StepVideo(VideoEntry video, string key, bool checkOnly, string model, CancellationToken stop)
    {
        var config = _store.Config;
        config.Model = model;
        if (video.Duration <= 0) throw new InvalidOperationException(Strings.T("Nobody knows how long this video is: open it once, or add a YouTube search key."));

        // Before anything is spent on reading it: a video edited from cuts is left out.
        if (!checkOnly && config.SkipEdited && video.Cuts is { Cuts: true } && !video.Keep) return Leave(video);
        if (checkOnly || config.SkipEdited && video.Cuts == null && !video.Keep)
        {
            // The video's model only reads it: the look goes to flash-lite while it can.
            if (!checkOnly) config.Model = CheckModel(config);
            if (_lane.Value is { } lane) lane.Model = config.Model;
            var found = await CheckCuts(video, key, config, stop);
            _store.Update(video.Id, v => v.Cuts = found);
            if (config.SkipEdited && found.Cuts && !video.Keep) return Leave(video);
            return checkOnly ? StepResult.Checked : StepResult.More;
        }
        if (_units.All.Count == 0) throw new InvalidOperationException(_units.Problem.Length > 0 ? Strings.T(_units.Problem) : Strings.T("There are no unit pictures on this PC yet."));

        var reading = _store.LoadReading(video.Id, false) ?? new Reading
        {
            Video = video.Id, Source = "gemini", Step = video.Step > 0 ? video.Step : config.Step, TriageStep = config.SkipSeconds, Started = DateTime.Now,
        };
        if (reading.Models.Count == 0 && reading.Usage.Requests > 0 && reading.Model.Length > 0) reading.Models.Add(reading.Model);
        reading.Model = ModelId(config.Model);

        if (!reading.TriageDone)
        {
            await Triage(video, reading, config, key, stop);
            return StepResult.More;
        }

        var pending = Pending(reading, video.Duration, config);
        if (pending.Count == 0)
        {
            reading.Finished ??= DateTime.Now;
            Save(reading);
            return StepResult.Read;
        }

        var span = pending[0];
        await ReadSpan(video, reading, new Span(span.A, Math.Min(span.B, span.A + config.Of(config.Model).Frames * reading.Step)), config, key, stop);
        return StepResult.More;
    }

    // --- triage -------------------------------------------------------------------------------------

    private async Task Triage(VideoEntry video, Reading reading, VideoConfig config, string key, CancellationToken stop)
    {
        var every = reading.TriageStep;
        var from = reading.Triage.Count == 0 ? 0 : reading.Triage.Max(t => t.T) + every;
        var to = Math.Min(video.Duration, from + Math.Max(TriageFrames, config.Of(config.Model).Frames) * every);
        Progress("triage", 0.2 * from / video.Duration);
        CheckLimits(video, to - from, config);

        var input = new JsonArray();
        var frameCount = (int)Math.Ceiling((to - from) / every);
        var ground = await GroundSheet();
        if (ground.Png.Length > 0)
        {
            input.Add(TextPart("Ground sheet: the floor of each open world zone, numbered."));
            input.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(ground.Png), ["mime_type"] = "image/png", ["resolution"] = "medium" });
        }
        input.Add(await VideoPart(video, key, from, to, every, "low", stop));
        var names = _places.All.Where(p => p.Kind != "event").Select(p => p.Name).Distinct().ToList();
        var prompt = Prompts.Triage(from, to, every, names);
        input.Add(TextPart(prompt));
        var expected = new Expected(frameCount * FrameTokens("low") + (ground.Png.Length > 0 ? 560 : 0) + (Prompts.TriageSystem.Length + prompt.Length) / 4, frameCount * 35);
        Pace(expected.Input, config);
        var sent = DateTime.UtcNow;
        var answer = await _gemini.Ask(key, ModelId(config.Model), Prompts.TriageSystem, input, Prompts.TriageSchema(names), Math.Max(8000, frameCount * 100), "low", stop);
        Spend(video, reading, to - from, answer, config, expected, sent);

        var frames = Frames(answer, from, to, every);
        if (frames.Count == 0) throw new InvalidOperationException(Strings.T("Google's triage came back empty."));
        foreach (var (time, frame) in frames)
        {
            var number = frame.TryGetProperty("ground", out var g) && g.TryGetInt32(out var n) ? n : 0;
            reading.Triage.Add(new TriageFrame
            {
                T = time,
                S = Scene(TextOf(frame, "scene")),
                Pl = _places.Match(TextOf(frame, "place")) is { Length: > 0 } place ? place : _places.Match(TextOf(frame, "text")),
                Text = TextOf(frame, "text"),
                G = number >= 1 && number <= ground.Keys.Count ? ground.Keys[number - 1] : "",
            });
        }
        // The frames the answer left out count as the one before.
        for (var t = from; t < to - 0.01; t += every)
            if (reading.Triage.All(x => Math.Abs(x.T - t) > 0.01))
            {
                var before = reading.Triage.LastOrDefault(x => x.T < t);
                reading.Triage.Add(new TriageFrame { T = t, S = before?.S ?? "luta", Pl = before?.Pl ?? "", G = before?.G ?? "" });
            }
        reading.Triage.Sort((a, b) => a.T.CompareTo(b.T));
        reading.TriageDone = to >= video.Duration - 0.5;
        Save(reading);
        Progress("triage", 0.2 * to / video.Duration);
    }

    // The requests a reading still takes: the rest of its triage (before it, everything counts as fight) and what is pending.
    public static int RequestsLeft(Reading? reading, double duration, VideoConfig config, string model)
    {
        var frames = config.Of(model).Frames;
        var step = Math.Max(1, reading?.Step ?? config.Step);
        int Requests(double seconds) => (int)Math.Ceiling(seconds / (frames * step));
        if (reading is { TriageDone: true }) return Pending(reading, duration, config).Sum(s => Requests(s.B - s.A));
        var every = reading?.TriageStep ?? config.SkipSeconds;
        var looked = reading is { Triage.Count: > 0 } ? reading.Triage.Max(t => t.T) + every : 0;
        return (int)Math.Ceiling(Math.Max(0, duration - looked) / (Math.Max(TriageFrames, frames) * every)) + Requests(duration);
    }

    // The stretches still to read: around every frame of the triage that is not skipped, for what it shows or for its
    // zone, plus the ones you forced.
    public static List<Span> Pending(Reading reading, double duration, VideoConfig config)
    {
        var wanted = ZoneSkip.Split(reading.Triage, duration, config).Read;
        wanted.AddRange(reading.Forced);

        var step = Math.Max(1, reading.Step);
        var aligned = Merge(wanted.Select(s => new Span(Math.Floor(s.A / step) * step, Math.Min(duration, Math.Ceiling(s.B / step) * step))));
        foreach (var done in Merge(reading.Read)) aligned = Subtract(aligned, done);
        return aligned.Where(s => s.B - s.A > 0.5).ToList();
    }

    // --- the fights ---------------------------------------------------------------------------------

    private async Task ReadSpan(VideoEntry video, Reading reading, Span span, VideoConfig config, string key, CancellationToken stop)
    {
        var fights = Pending(reading, video.Duration, config).Sum(s => s.B - s.A);
        var read = reading.Read.Sum(s => s.B - s.A);
        Progress("read", 0.2 + 0.8 * read / Math.Max(1, read + fights));
        CheckLimits(video, span.B - span.A, config);

        var here = PlacesAround(reading, video, span);
        var sheets = await Sheets(here);
        var looks = sheets.SelectMany(s => s.Looks).ToDictionary(l => l.No);
        if (looks.Count == 0) throw new InvalidOperationException(Strings.T("No unit of this place has a picture on this PC."));

        var input = new JsonArray();
        foreach (var sheet in sheets)
        {
            input.Add(TextPart("Photo sheet of " + _places.Get(sheet.Place).Name + ":"));
            input.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(sheet.Png), ["mime_type"] = "image/png", ["resolution"] = "high" });
        }
        var loot = await _sheets.OneAtATime(_sheets.Loot, stop);
        if (loot != null)
        {
            input.Add(TextPart("Loot sheet (not enemies, never list them):"));
            input.Add(new JsonObject { ["type"] = "image", ["data"] = Convert.ToBase64String(loot), ["mime_type"] = "image/png", ["resolution"] = "high" });
        }
        input.Add(await VideoPart(video, key, span.A, span.B, reading.Step, config.Quality, stop));
        var names = _places.All.Where(p => p.Kind != "event").Select(p => p.Name).Distinct().ToList();
        var prompt = Prompts.Read(span.A, span.B, reading.Step, names, sheets.Select(s => s.Legend).ToList());
        input.Add(TextPart(prompt));
        var count = (int)Math.Ceiling((span.B - span.A) / reading.Step);
        var expect = new Expected(count * FrameTokens(config.Quality) + (sheets.Count + (loot != null ? 1 : 0)) * 1120 +(Prompts.ReadSystem.Length + prompt.Length) / 4, count * 110);
        Pace(expect.Input, config);
        var sent = DateTime.UtcNow;
        // Room enough for the whole answer: one cut short is thrown away, and its request with it.
        var answer = await _gemini.Ask(key, ModelId(config.Model), Prompts.ReadSystem, input, Prompts.ReadSchema(names), Math.Clamp(count * 400, 24000, 65536), "low", stop);
        Spend(video, reading, span.B - span.A, answer, config, expect, sent);

        if (reading.GameVersion.Length == 0) reading.GameVersion = Version(answer);
        var frames = Frames(answer, span.A, span.B, reading.Step);
        var expected = (int)Math.Ceiling((span.B - span.A) / reading.Step);
        if (frames.Count == 0) throw new InvalidOperationException(Strings.T("Google's reading came back empty."));
        if (frames.Count < expected / 2 || answer.Cut)
            Warn(reading, string.Format(Strings.T("Only {0} of {1} frames came back from {2} to {3}."), frames.Count, expected, Prompts.Time(span.A), Prompts.Time(span.B)));
        if (answer.Usage.VideoInput > expected * 1200L)
            Warn(reading, Strings.T("Google seems to have read the video at more frames than asked: it costs more."));

        var fallback = here.FirstOrDefault() ?? "";
        reading.Frames.RemoveAll(f => f.T >= span.A - 0.01 && f.T < span.B - 0.01);
        foreach (var (time, frame) in frames)
        {
            var place = _places.Match(TextOf(frame, "place"));
            var scene = Scene(TextOf(frame, "scene"));
            var raw = new RawFrame { T = time, S = scene, Pl = place.Length > 0 ? place : null };
            var texts = LinesOf(frame, "texts");
            if (frame.TryGetProperty("units", out var units) && units.ValueKind == JsonValueKind.Array)
                foreach (var unit in units.EnumerateArray())
                {
                    var entry = UnitFrom(_units, unit, looks, place.Length > 0 ? place : fallback);
                    if (entry != null) raw.U.Add(entry);
                }
            if (texts.Count > 0) raw.X = texts;
            reading.Frames.Add(raw);
        }
        reading.Frames.Sort((a, b) => a.T.CompareTo(b.T));
        reading.Read = Merge(reading.Read.Append(span));
        var left = Pending(reading, video.Duration, config);
        if (left.Count == 0) reading.Finished = DateTime.Now;
        Save(reading);
        Progress("read", left.Count == 0 ? 1 : 0.2 + 0.8 * (read + span.B - span.A) / Math.Max(1, read + fights));
    }

    // The places whose pictures go with these frames: what the triage saw around them, else the title's, else every zone.
    private List<string> PlacesAround(Reading reading, VideoEntry video, Span span)
    {
        var margin = reading.TriageStep * 2;
        var near = reading.Triage.Where(t => t.T >= span.A - margin && t.T <= span.B + margin && t.Pl.Length > 0 && t.Pl != "nexus")
            .Select(t => t.Pl).Distinct().ToList();
        if (near.Count == 0)
        {
            var before = reading.Triage.Where(t => t.T <= span.A && t.Pl.Length > 0 && t.Pl != "nexus").Select(t => t.Pl).LastOrDefault();
            if (before != null) near.Add(before);
        }
        if (video.Top is { Length: > 0 } top && top != "nexus" && !near.Contains(top)) near.Add(top);
        // No name anywhere: the zones the ground looked like, most seen first.
        if (near.Count == 0)
        {
            near = reading.Triage.Where(t => t.T >= span.A - margin && t.T <= span.B + margin && t.G.Length > 0)
                .GroupBy(t => t.G).OrderByDescending(g => g.Count()).Take(2).Select(g => g.Key).ToList();
            if (near.Count > 0)
                Warn(reading, string.Format(Strings.T("No zone name was on screen: the photos of {0} went along, by the look of the ground."),
                    string.Join(", ", near.Select(k => _places.Get(k).Name))));
        }
        if (near.Count == 0)
        {
            near = _places.All.Where(p => p.Kind == "zone").Select(p => p.Key).ToList();
            Warn(reading, Strings.T("No place was found: the photos of every zone went along."));
        }
        return near;
    }

    private (byte[] Png, List<string> Keys)? _ground;

    // The numbered floor of the open world zones, drawn once; empty when the pictures are not there.
    private async Task<(byte[] Png, List<string> Keys)> GroundSheet()
    {
        if (_ground is { } drawn) return drawn;
        var zones = _places.All.Where(p => p.Kind == "zone").Select(p => (Place: p, File: _backgrounds.FileOf(p))).Where(z => z.File != null).ToList();
        _ground = zones.Count == 0 ? ([], [])
            : (await _sheets.OneAtATime(() => _sheets.Ground(zones.Select(z => (z.Place.Name, z.File!)).ToList())), zones.Select(z => z.Place.Key).ToList());
        return _ground.Value;
    }

    // The version of the game as the screen showed it (six digits, a dot, the build), "" when none was read.
    private static string Version(GeminiAnswer answer)
    {
        using var doc = Parse(answer);
        var read = doc.RootElement.ValueKind == JsonValueKind.Object ? TextOf(doc.RootElement, "version") : "";
        return System.Text.RegularExpressions.Regex.Match(read, @"\b\d{6}\.\d{3,4}\b").Value;
    }

    private async Task<List<Sheet>> Sheets(List<string> places)
    {
        var key = string.Join(",", places);
        if (!_drawn.TryGetValue(key, out var sheets)) _drawn[key] = sheets = await _sheets.OneAtATime(() => _sheets.For(places));
        return sheets;
    }

    // One unit of the answer: the name read wins, then the photo number. Units that share a photo stay in doubt.
    internal static RawUnit? UnitFrom(UnitCatalog units, JsonElement unit, Dictionary<int, Look> looks, string place)
    {
        var photo = unit.TryGetProperty("photo", out var p) && p.TryGetInt32(out var n) ? n : 0;
        var name = TextOf(unit, "name").Trim();
        var sure = unit.TryGetProperty("sure", out var s) && s.TryGetDouble(out var c) ? (int)Math.Clamp(Math.Round(c), 0, 100) : 50;
        var seen = looks.TryGetValue(photo, out var look) ? look.Units : [];
        var others = new List<string>();
        if (unit.TryGetProperty("or_photo", out var or) && or.ValueKind == JsonValueKind.Array)
            foreach (var item in or.EnumerateArray())
                if (item.TryGetInt32(out var other) && other != photo && looks.TryGetValue(other, out var alternative)) others.AddRange(alternative.Units);

        var places = new[] { place };
        var entry = new RawUnit { C = sure };
        var named = name.Length > 0 ? units.Named(name, places) : [];
        if (named.Count > 0)
        {
            entry.I = named.FirstOrDefault(u => seen.Contains(u.Id, StringComparer.OrdinalIgnoreCase))?.Id ?? named[0].Id;
            entry.H = "nome";
            entry.C = Math.Max(sure, 95);
            // The name and the photo point at different units: the name is the first guess, and you are asked.
            var looked = seen.Concat(others).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (looked.Count > 0 && !looked.Any(id => named.Any(u => u.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) || units.Get(id)?.Label == named[0].Label))
            {
                entry.Clash = true;
                entry.Alt = looked.Prepend(entry.I).Take(4).ToList();
            }
        }
        else
        {
            var candidates = seen.Concat(others).Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(id => seen.Contains(id, StringComparer.OrdinalIgnoreCase))
                .ThenByDescending(id => units.Get(id)?.Places.Contains(place) == true)
                .ToList();
            entry.I = candidates.Count > 0 ? candidates[0] : "?";
            if (candidates.Count > 1) entry.Alt = candidates.Take(4).ToList();
            if (name.Length > 0) entry.Name = name;
        }

        if (unit.TryGetProperty("at", out var at) && at.ValueKind == JsonValueKind.Array)
            foreach (var point in at.EnumerateArray())
                if (point.TryGetProperty("x", out var x) && x.TryGetDouble(out var px) && point.TryGetProperty("y", out var y) && y.TryGetDouble(out var py))
                    entry.P.Add([Math.Round(Math.Clamp(px / 1000, 0, 1), 3), Math.Round(Math.Clamp(py / 1000, 0, 1), 3)]);
        if (entry.P.Count == 0) entry.P.Add([0.5, 0.15]);
        return entry;
    }

    // --- shared pieces ------------------------------------------------------------------------------

    private async Task<JsonNode> VideoPart(VideoEntry video, string key, double from, double to, double every, string resolution,
        CancellationToken stop, params string[] layers)
    {
        var part = new JsonObject { ["type"] = "video" };
        if (video.File != null)
        {
            using var one = await Alone("upload:" + video.Id, stop);
            if (!_uploads.TryGetValue(video.Id, out var sent) || DateTime.Now - sent.At > TimeSpan.FromHours(40))
            {
                Progress("upload", _lane.Value?.Fraction ?? 0);
                if (!File.Exists(video.File)) throw new InvalidOperationException(string.Format(Strings.T("The video file is gone: {0}"), video.File));
                var file = await _gemini.Upload(key, video.File, stop);
                _uploads[video.Id] = sent = (file.Uri, file.Name, file.Mime, DateTime.Now);
            }
            part["uri"] = sent.Uri;
            part["mime_type"] = sent.Mime;
        }
        else part["uri"] = "https://www.youtube.com/watch?v=" + video.Id;

        part["resolution"] = resolution;
        part["processing"] = new JsonObject
        {
            ["type"] = "static",
            ["start_offset"] = (int)Math.Round(from) + "s",
            ["end_offset"] = (int)Math.Round(to) + "s",
            ["fps"] = Math.Round(1.0 / every, 4),       // seconds between frames: below 1 for a close look
            // Without a list the sound goes too, and is billed: a reading needs the frames alone.
            ["content_layers"] = new JsonArray((layers.Length > 0 ? layers : ["frames"]).Select(l => (JsonNode)JsonValue.Create(l)!).ToArray()),
        };
        return part;
    }

    private async Task Forget(string id, string key, CancellationToken stop)
    {
        // A lane reading this video too keeps its upload (Google drops it in two days).
        if (_lanes.Values.Count(l => l.Job != null && l.Video == id) > 1 || !_uploads.Remove(id, out var sent)) return;
        try { await _gemini.Delete(key, sent.Name, stop); }
        catch (GeminiException) { }
    }

    private static JsonObject TextPart(string text) => new() { ["type"] = "text", ["text"] = text };

    private void CheckLimits(VideoEntry video, double seconds, VideoConfig config)
    {
        var day = _store.Quota(QuotaDayNow());
        if (config.Plan == "free" && video.File == null && day.VideoSeconds + seconds > FreeSecondsPerDay)
            throw new QuotaReached(QuotaResetLocal(), Strings.T("Today's 8 hours of video of the free plan are used up."));
        if (!HasRoom(config.Model, config))
            throw new QuotaReached(QuotaResetLocal(), string.Format(Strings.T("Today's {0} requests of {1} on your free plan are used up."), config.Of(config.Model).Rpd, ModelId(config.Model)));
        if (config.Plan == "paid" && day.Spend >= config.DailySpend)
            throw new QuotaReached(QuotaResetLocal(), string.Format(Strings.T("Today's limit of US$ {0} was reached."), config.DailySpend.ToString("0.##")));
    }

    // Whether the free plan has a request of this model left today.
    private bool HasRoom(string model, VideoConfig config) =>
        !ModelLimits.Models.Contains(model) || config.Plan != "free" || config.Of(model).Rpd <= 0
        || _store.Quota(QuotaDayNow()).Asked(model) < config.Of(model).Rpd;

    // Google said the day is over before our count did (the key may be used elsewhere too). False when no limit is told.
    private bool UsedUp(string model, VideoConfig config)
    {
        var limit = config.Of(model).Rpd;
        if (config.Plan != "free" || limit <= 0) return false;
        _store.AddQuota(QuotaDayNow(), day => day.ByModel[model] = Math.Max(limit, day.Asked(model)));
        return true;
    }

    private Queue<(DateTime At, long Tokens)> Recent(string model) =>
        _recent.TryGetValue(model, out var recent) ? recent : _recent[model] = new();

    // What a request is expected to take: Google's figures for a frame (70 tokens at low or medium quality, 280 at high) and
    // a photo sheet, and about 4 letters of text a token.
    private sealed record Expected(long Input, long Output);

    private static int FrameTokens(string quality) => quality == "high" ? 280 : 70;

    // Waits its turn when your account's limits a minute would be passed.
    private void Pace(long coming, VideoConfig config)
    {
        if (config.Plan != "free") return;
        var now = DateTime.UtcNow;
        var limits = config.Of(config.Model);
        var recent = Recent(config.Model);
        while (recent.Count > 0 && now - recent.Peek().At >= TimeSpan.FromSeconds(60)) recent.Dequeue();
        var tokens = recent.Sum(r => r.Tokens);
        var count = recent.Count;
        DateTime? until = null;
        // the oldest requests leave the minute one by one until this one fits (alone, it goes anyway)
        foreach (var (at, sent) in recent)
        {
            var full = limits.Rpm > 0 && count >= limits.Rpm;
            var heavy = limits.Tpm > 0 && tokens + coming > limits.Tpm;
            if (!full && !heavy) break;
            until = at.AddSeconds(61);
            count--;
            tokens -= sent;
        }
        if (until is { } wait) throw new QuotaReached(wait.ToLocalTime(), Strings.T("Keeping within the limits a minute of your account."));
    }

    // reading is null for a look for cuts: it is counted in the day, not in a reading nor in the estimates of one.
    private void Spend(VideoEntry video, Reading? reading, double seconds, GeminiAnswer answer, VideoConfig config, Expected expected, DateTime sent)
    {
        var recent = Recent(config.Model);
        recent.Enqueue((sent, answer.Usage.Input));
        var minute = recent.Where(r => sent - r.At < TimeSpan.FromSeconds(60)).Sum(r => r.Tokens);
        if (reading != null && answer.Usage.Input > 0)
            _store.Change(lib =>
            {
                lib.Measured.In += answer.Usage.Input;
                lib.Measured.PredictedIn += expected.Input;
                lib.Measured.Out += answer.Usage.Output;
                lib.Measured.PredictedOut += expected.Output;
            });
        var (priceIn, priceOut) = Price(config.Model);
        var spend = config.Plan == "free" ? 0 : (answer.Usage.Input * priceIn + answer.Usage.Output * priceOut) / 1_000_000;
        if (reading != null)
        {
            if (!reading.Models.Contains(ModelId(config.Model))) reading.Models.Add(ModelId(config.Model));
            reading.Usage.VideoSeconds += seconds;
            reading.Usage.InputTokens += answer.Usage.Input;
            reading.Usage.OutputTokens += answer.Usage.Output;
            reading.Usage.Spend += spend;
            reading.Usage.Requests++;
        }
        _store.AddQuota(QuotaDayNow(), day =>
        {
            if (video.File == null) day.VideoSeconds += seconds;
            day.InputTokens += answer.Usage.Input;
            day.OutputTokens += answer.Usage.Output;
            day.Spend += spend;
            day.Requests++;
            day.ByModel[config.Model] = day.Asked(config.Model) + 1;
            day.PeakMinute = Math.Max(day.PeakMinute, minute);
        });
    }

    // The frames of an answer put on the grid of their times. Times counted from the start of the cut are fixed.
    private static List<(double Time, JsonElement Frame)> Frames(GeminiAnswer answer, double from, double to, int every)
    {
        var result = new Dictionary<double, JsonElement>();
        using var doc = Parse(answer);
        if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array)
            return [];
        var timed = frames.EnumerateArray().Select(f => (Time: Prompts.Seconds(TextOf(f, "time")), Frame: f)).Where(f => f.Time >= 0).ToList();
        if (timed.Count > 0 && timed.Min(f => f.Time) < from - every / 2.0) timed = timed.Select(f => (f.Time + from, f.Frame)).ToList();
        foreach (var (time, frame) in timed)
        {
            var t = from + Math.Round((time - from) / every) * every;
            if (t < from - 0.01 || t >= to - 0.01) continue;
            result.TryAdd(t, frame.Clone());
        }
        return result.OrderBy(r => r.Key).Select(r => (r.Key, r.Value)).ToList();
    }

    private static JsonDocument Parse(GeminiAnswer answer)
    {
        try { return JsonDocument.Parse(answer.Text.Length > 0 ? answer.Text : "{}"); }
        catch (JsonException)
        {
            throw new InvalidOperationException(answer.Cut
                ? Strings.T("Google's answer was cut at the size limit.")
                : Strings.T("Google's answer was not the data that was asked."));
        }
    }

    private void Save(Reading reading)
    {
        // A test's reading lives in the test's folder and nobody corrects it.
        if (reading.Store.Length > 0) { _trials.SaveRun(reading.Store, reading); return; }
        // Corrections made while this request was out are kept: they are only ever added to the file.
        var current = _store.LoadReading(reading.Video, false);
        if (current != null)
        {
            reading.Edits = current.Edits;
            reading.NextEdit = current.NextEdit;
            reading.Numbers = current.Numbers;
            reading.Checked = current.Checked;
            reading.Forced = current.Forced;
        }
        _store.SaveReading(reading, false);
    }

    private static void Warn(Reading reading, string text)
    {
        if (!reading.Warnings.Contains(text)) reading.Warnings.Add(text);
    }

    private static List<Span> Merge(IEnumerable<Span> spans)
    {
        var result = new List<Span>();
        foreach (var span in spans.OrderBy(s => s.A))
            if (result.Count > 0 && span.A <= result[^1].B + 0.01) result[^1].B = Math.Max(result[^1].B, span.B);
            else result.Add(new Span(span.A, span.B));
        return result;
    }

    private static List<Span> Subtract(List<Span> spans, Span take)
    {
        var result = new List<Span>();
        foreach (var span in spans)
        {
            if (take.B <= span.A || take.A >= span.B) { result.Add(span); continue; }
            if (take.A > span.A) result.Add(new Span(span.A, take.A));
            if (take.B < span.B) result.Add(new Span(take.B, span.B));
        }
        return result;
    }

    internal static string Scene(string name) => name switch
    {
        "nexus" => "nexus",
        "menu" => "menu",
        "loading" => "carregando",
        "other" => "fora",
        _ => "luta",
    };

    internal static string TextOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    internal static List<string> LinesOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).Take(6).ToList()
            : [];
}
