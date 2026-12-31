using System.Text.Json;
using SteambirdsLauncher.Core;
using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// A test read by an AI that is not Gemini: Claude Code or Grok Build run by the program, or a service with the chat
// completions API. The frames are cut once for all of them, in the temporary folder and away from the truth, and read in
// batches; what was read is saved after each one, like a Gemini reading. An agent gets a folder of its own with only the
// frames of its batch.
internal sealed partial class Reader
{
    public const int AgentFrames = 40;          // frames one run of Claude Code or Grok reads
    private const int FrameWidth = 960;
    // A model on this PC (Ollama) takes a picture of 960 for as many tokens as a larger one, so its frames are cut larger:
    // the same cost and more to see. Its photo sheets are made no larger than it needs, so a request fits its context.
    private const int LocalFrameWidth = 1280;
    private const int LocalSheetPixels = 1_500_000;
    // And it takes the photos of no more places than these. A small model now and then answers with the whole photo sheet:
    // a screen never holds more kinds of enemy than this.
    private const int LocalPlaces = 2;
    private const int LocalKinds = 7;
    private const int TriageSamples = 12;       // frames looked at to tell the places, for a service
    private static readonly TimeSpan AgentLimit = TimeSpan.FromMinutes(30);

    private readonly OpenAiCompatible _services = new();
    private readonly Dictionary<string, (Dictionary<int, List<string>> Numbers, List<string> Places)> _packSheets = [];
    private readonly Dictionary<string, Queue<DateTime>> _asked = [];   // each service's requests of the last minute
    private readonly Dictionary<string, int> _fewer = [];              // pictures a request, after one was too big

    private static bool OnOllama(TestAi ai) => ai.Preset == "ollama";
    private static int WidthFor(TestAi ai) => OnOllama(ai) ? LocalFrameWidth : FrameWidth;
    // The name of the folder the frames are cut in: one for each step and size.
    private static string FramesFolder(TestAi ai, int step) => "frames-" + step + (OnOllama(ai) ? "-" + LocalFrameWidth : "");

    // The folder an AI reads in, for one test: in the temporary folder, so nothing around it is loaded with it.
    public static string WorkFolder(string trial, string ai) => Path.Combine(Path.GetTempPath(), AppInfo.TempFolder, trial, ai);

    public static string KeyOf(TestAi ai) => AiPreset.Find(ai.Preset)?.Key ?? "";

    private static string AddressOf(TestAi ai) => AiPreset.Find(ai.Preset)?.Address(ai.Url) ?? throw new InvalidOperationException(Strings.T("This AI is no longer in the list."));

    // The requests (runs, for Claude Code and Grok) a reading still takes: what the row of a test says.
    public static int BatchesLeft(Reading? reading, double duration, VideoConfig config, TestAi ai)
    {
        var step = Math.Max(1, reading?.Step ?? config.Step);
        var all = (int)Math.Ceiling(duration / step);
        // What was asked and came back without an answer is not asked again.
        var left = all - (int)Math.Round((reading?.Read.Sum(s => s.B - s.A) ?? 0) / step);
        if (left <= 0) return 0;
        var size = ai.Kind == "api" ? Math.Max(1, ai.Images - 1) * Math.Max(1, ai.Tiles) : AgentFrames;
        var batches = (int)Math.Ceiling(left / (double)size);
        if (ai.Kind == "api" && reading is not { TriageDone: true })
            batches += (int)Math.Ceiling(Math.Min(TriageSamples, all) / (double)(OnOllama(ai) ? Math.Max(size, 3 * Math.Max(1, ai.Tiles)) : size));
        return batches;
    }

    private async Task<StepResult> StepOther(string job, VideoEntry video, TestAi ai, CancellationToken stop)
    {
        var (id, _) = Job(job);
        var trial = _trials.Load(id) ?? throw new InvalidOperationException(Strings.T("This test is no longer there."));
        var config = _store.Config;
        var reading = _trials.LoadRun(id, ai.Id) ?? new Reading
        {
            Video = video.Id, Source = ai.Kind == "claude" ? "claude-code" : ai.Kind, Model = ai.Model, Step = config.Step, TriageStep = config.SkipSeconds, Started = DateTime.Now,
        };
        reading.Store = _trials.RunPath(id, ai.Id);

        var work = WorkFolder(id, ai.Id);
        Directory.CreateDirectory(work);
        var cut = WorkFolder(id, FramesFolder(ai, Math.Max(1, reading.Step)));
        var times = await CutFrames(trial.File, trial.Duration, cut, Math.Max(1, reading.Step), WidthFor(ai), stop);
        var pending = times.Where(t => !reading.Read.Any(s => t >= s.A - 0.01 && t < s.B - 0.01)).ToList();
        if (pending.Count == 0)
        {
            reading.Finished ??= DateTime.Now;
            Save(reading);
            return StepResult.Read;
        }
        if (ai.Kind != "api") await ReadByAgent(reading, ai, work, cut, pending, trial.Duration, stop);
        else if (!reading.TriageDone) await TriageByService(reading, ai, ServiceKey(ai), cut, times, stop);
        // A model on this PC takes the photos of a place or two, so they are the ones around the frames, not the test's.
        else await ReadByService(reading, ai, work, cut, pending, trial.Duration, span => OnOllama(ai) ? PlacesAround(reading, video, span) : PlacesOfTest(reading, video, span), stop);
        return StepResult.More;
    }

    // The seconds of the frames, cut again only when the folder is not the one of this recording.
    private async Task<List<double>> CutFrames(string source, double duration, string folder, int step, int width, CancellationToken stop)
    {
        using var one = await Alone("frames:" + folder, stop);      // two AIs of a test read the same frames
        var mark = folder + ".txt";
        var made = $"{source}|{duration}|{step}";                   // the size is in the folder's name
        if (!File.Exists(mark) || TextFiles.ReadShared(mark) != made || !Directory.Exists(folder) || !Directory.EnumerateFiles(folder, "t_*.jpg").Any())
        {
            Progress("frames", 0);
            if (File.Exists(mark)) File.Delete(mark);
            var shown = 0;
            await Ffmpeg.Frames(source, folder, step, width, stop, at =>
            {
                // Told a few times a second: the page is only told when the percent moves.
                var percent = (int)Math.Clamp(100 * at / Math.Max(1, duration), 0, 100);
                if (percent != shown) Progress("frames", (shown = percent) / 100.0);
            });
            File.WriteAllText(mark, made);
        }
        return Directory.EnumerateFiles(folder, "t_*.jpg")
            .Select(f => double.TryParse(Path.GetFileNameWithoutExtension(f)[2..], out var s) ? s : -1)
            .Where(s => s >= 0 && s < duration).Order().ToList();
    }

    private static string FrameFile(string folder, double t) => Path.Combine(folder, $"t_{(int)t:00000}.jpg");

    // What an answer said about the frames of a batch goes into the reading; a frame it left out is not asked again.
    private void Keep(Reading reading, IReadOnlyList<double> batch, List<(RawFrame Frame, string Place)> answered, double all)
    {
        reading.Frames.RemoveAll(f => batch.Any(t => Math.Abs(f.T - t) < 0.01));
        reading.Frames.AddRange(answered.Select(a => a.Frame));
        reading.Frames.Sort((a, b) => a.T.CompareTo(b.T));
        reading.Read = Merge(reading.Read.Concat(batch.Select(t => new Span(t, t + reading.Step))));     // a batch may jump over what was skipped
        if (answered.Count < batch.Count)
            Warn(reading, string.Format(Strings.T("Only {0} of {1} frames came back from {2} to {3}."), answered.Count, batch.Count,
                Prompts.Time(batch[0]), Prompts.Time(batch[^1])));
        Save(reading);
        Progress("read", all <= 0 ? 0 : reading.Read.Sum(s => s.B - s.A) / all);
    }

    // The frame of a batch a time of the answer stands for.
    private static Func<double, double?> OnBatch(IReadOnlyList<double> batch, int step) => seconds =>
    {
        var nearest = batch.MinBy(t => Math.Abs(t - seconds));
        return Math.Abs(nearest - seconds) <= step / 2.0 + 0.01 ? nearest : null;
    };

    // --- Claude Code and Grok Build ---------------------------------------------------------------------

    private async Task ReadByAgent(Reading reading, TestAi ai, string work, string cut, List<double> pending, double duration,
        CancellationToken stop)
    {
        var program = AgentProgram(ai);
        var batch = pending.Take(AgentFrames).ToList();
        if (!_packSheets.TryGetValue(work, out var written) || !File.Exists(Path.Combine(work, "sheets", "index.md")))
        {
            // Every place's sheet is drawn: a few seconds, away from the window so it does not stop answering.
            Progress("sheets", 0);
            var pack = new ClaudePack(_trials, _sheets, _places, _units);
            _packSheets[work] = written = await _sheets.OneAtATime(() => pack.WriteSheets(Path.Combine(work, "sheets")), stop);
        }
        var (numbers, places) = written;
        var folder = Path.Combine(work, "frames");
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder)) File.Delete(old);
        foreach (var t in batch) File.Copy(FrameFile(cut, t), FrameFile(folder, t));
        var names = batch.Select(t => Path.GetFileName(FrameFile(folder, t))).ToList();
        File.WriteAllText(Path.Combine(work, "request.md"), ClaudePack.Request(batch.Count, reading.Step, places, names, reading.Store.Length == 0));

        var already = reading.Read.Sum(s => s.B - s.A);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Progress("read", already / Math.Max(1, duration));
        var answer = await AgentCli.Run(ai.Kind, program, ai.Model, work, "Read the file request.md in this folder and do exactly what it asks.",
            file => { if (names.Contains(file, StringComparer.OrdinalIgnoreCase) && seen.Add(file)) Progress("read", (already + seen.Count * reading.Step) / Math.Max(1, duration)); },
            AgentLimit, stop);
        File.WriteAllText(Path.Combine(work, "answer.txt"), answer.Text);

        using var doc = Answers.Json(answer.Text);
        var looks = numbers.ToDictionary(n => n.Key, n => new Look(n.Key, n.Value));
        var answered = doc == null ? [] : Answers.Frames(doc.RootElement, OnBatch(batch, reading.Step), _places, _units, looks, "");
        if (answered.Count == 0)
            throw new InvalidOperationException(string.Format(Strings.T("{0} answered without the data that was asked: {1}"), AgentCli.Name(ai.Kind),
                answer.Text.Length > 300 ? answer.Text[..300] + "..." : answer.Text));
        if (reading.GameVersion.Length == 0 && doc != null) reading.GameVersion = Reader.TextOf(doc.RootElement, "version");

        // Claude Code says what it used; Grok does not, so its tokens are estimated from the pictures.
        reading.Usage.InputTokens += answer.Input > 0 ? answer.Input : batch.Count * 700;
        reading.Usage.OutputTokens += answer.Output > 0 ? answer.Output : answer.Text.Length / 4;
        reading.Usage.Spend += answer.Cost;
        reading.Usage.Requests++;
        Keep(reading, batch, answered, duration);
    }

    // --- services with the chat completions API ---------------------------------------------------------

    private string ServiceKey(TestAi ai)
    {
        var key = KeyOf(ai).Length > 0 ? _keys.Get(KeyOf(ai)) : "";
        if (key.Length == 0 && KeyOf(ai) is { Length: > 0 } and not "other")
            throw new AiException(AiProblem.Key, string.Format(Strings.T("There is no {0} key yet: type it in Settings."), AiPreset.Find(ai.Preset)?.Name));
        return key;
    }

    // "all": the seconds to read, for the progress; "placesOf": where the frames from here on are.
    private async Task ReadByService(Reading reading, TestAi ai, string work, string cut, List<double> pending, double all,
        Func<Span, List<string>> placesOf, CancellationToken stop)
    {
        var key = ServiceKey(ai);
        var reach = Math.Min(pending.Count, Math.Max(1, ImagesOf(ai)) * Math.Max(1, ai.Tiles)) - 1;
        var here = placesOf(new Span(pending[0], pending[reach] + reading.Step));
        if (OnOllama(ai) && here.Count > LocalPlaces)
        {
            here = here.Take(LocalPlaces).ToList();
            Warn(reading, string.Format(Strings.T("Only the photos of {0} went along: a model on this PC takes no more."), string.Join(", ", here.Select(k => _places.Get(k).Name))));
        }
        var sheets = await Sheets(here);
        var looks = sheets.SelectMany(s => s.Looks).ToDictionary(l => l.No);
        if (looks.Count == 0) throw new InvalidOperationException(Strings.T("No unit of this place has a picture on this PC."));

        // The sheets go whole when they take at most a third of the pictures a request may carry, else as one column.
        var images = ImagesOf(ai);
        var pictures = sheets.Count <= Math.Max(1, images / 3) ? sheets.Select(s => Pictures.Jpeg(s.Png)).ToList() : [Pictures.Column(sheets.Select(s => s.Png).ToList())];
        if (OnOllama(ai)) pictures = pictures.Select(p => Pictures.Fit(p, LocalSheetPixels / pictures.Count)).ToList();
        // The loot sheet is left out for a model on this PC (a small one copies what it is shown) and where the pictures of a
        // request are too few to give one up.
        var loot = OnOllama(ai) || images - pictures.Count < 2 ? null : await _sheets.OneAtATime(_sheets.Loot, stop);
        var room = Math.Max(1, images - pictures.Count - (loot != null ? 1 : 0));
        var batch = pending.Take(room * Math.Max(1, ai.Tiles)).ToList();

        var parts = new List<AiPart>();
        if (pictures.Count == sheets.Count)
            for (var i = 0; i < sheets.Count; i++)
            {
                parts.Add(new AiPart("Photo sheet of " + _places.Get(sheets[i].Place).Name + ":"));
                parts.Add(new AiPart("", pictures[i]));
            }
        else
        {
            parts.Add(new AiPart("Photo sheets of the places, one under the other:"));
            parts.Add(new AiPart("", pictures[0]));
        }
        if (loot != null)
        {
            parts.Add(new AiPart("Loot sheet (not enemies, never list them):"));
            parts.Add(new AiPart("", Pictures.Jpeg(loot)));
        }
        var legend = "Legend of the photo sheets (number: name, size on screen, who it flies with):\n" + string.Join("\n", sheets.Select(s => s.Legend));
        // On this PC the legend goes with the sheets: what stays the same from one request to the next is not worked out again.
        if (OnOllama(ai)) parts.Add(new AiPart(legend));
        foreach (var group in batch.Chunk(Math.Max(1, ai.Tiles)))
        {
            if (ai.Tiles > 1)
            {
                parts.Add(new AiPart("A grid of the frames at " + string.Join(", ", group.Select(Prompts.Time)) + " (left to right, top to bottom; each labelled with its time):"));
                parts.Add(new AiPart("", Pictures.Grid(group.Select(t => (Prompts.Time(t), FrameFile(cut, t))).ToList())));
            }
            else
            {
                parts.Add(new AiPart($"The frame at {Prompts.Time(group[0])}:"));
                parts.Add(new AiPart("", File.ReadAllBytes(FrameFile(cut, group[0]))));
            }
        }
        var names = _places.All.Where(p => p.Kind != "event").Select(p => p.Name).Distinct().ToList();
        var question = ServiceQuestion(batch, reading.Step, ai.Tiles, names, OnOllama(ai));
        parts.Add(new AiPart(OnOllama(ai) ? question : legend + "\n\n" + question));

        PaceService(ai);
        AiAnswer answer;
        try
        {
            answer = await AskService(ai, key, Prompts.ReadSystem, parts, Math.Clamp(batch.Count * 250 + 1000, 4000, 16000), stop, Believable);
        }
        // Too big for the service: the same frames are asked again, fewer at a time.
        catch (AiException ex) when (ex.Problem == AiProblem.TooBig && Shrink(ai, parts)) { return; }
        CountService(reading, answer);
        File.WriteAllText(Path.Combine(work, "answer.txt"), answer.Text);

        using var doc = Answers.Json(answer.Text);
        // One frame asked: the answer is about it, whatever time it gives it.
        Func<double, double?> at = batch.Count == 1 ? _ => batch[0] : OnBatch(batch, reading.Step);
        var answered = doc == null ? [] : Answers.Frames(doc.RootElement, at, _places, _units, looks, here.FirstOrDefault() ?? "");
        // An answer cut before its end has nothing to take: fewer frames make a shorter one.
        if (answered.Count == 0 && answer.Cut && Shrink(ai, parts)) { Save(reading); return; }
        // A model on this PC that ran in circles was asked twice already: the frames stay with no unit and the reading goes on.
        if (answered.Count == 0 && answer.Cut && OnOllama(ai)) { Keep(reading, batch, answered, all); return; }
        if (answered.Count == 0)
        {
            Save(reading);      // its tokens were spent all the same
            throw new InvalidOperationException(string.Format(Strings.T("{0} answered without the data that was asked: {1}"), ai.Name,
                answer.Cut ? Strings.T("the answer was cut at the size limit") : answer.Text.Length > 300 ? answer.Text[..300] + "..." : answer.Text));
        }
        if (reading.GameVersion.Length == 0 && doc != null) reading.GameVersion = Reader.TextOf(doc.RootElement, "version");
        if (OnOllama(ai) && Tidy(answered))
            Warn(reading, string.Format(Strings.T("{0} listed more kinds of enemy than a screen holds: those frames were left without any."), ai.Name));
        Keep(reading, batch, answered, all);
    }

    // Whether a model on this PC may be taken at its word: data, and no frame with more kinds of enemy than a screen holds.
    private static bool Believable(string answer)
    {
        using var doc = Answers.Json(answer);
        if (doc == null || !doc.RootElement.TryGetProperty("frames", out var frames) || frames.ValueKind != JsonValueKind.Array) return false;
        return frames.EnumerateArray().All(f => f.ValueKind != JsonValueKind.Object || !f.TryGetProperty("units", out var units)
            || units.ValueKind != JsonValueKind.Array || units.EnumerateArray().Select(u => u.ValueKind == JsonValueKind.Object
                && u.TryGetProperty("photo", out var photo) ? photo.ToString() : u.ToString()).Distinct().Count() <= LocalKinds);
    }

    private static bool IsData(string answer)
    {
        using var doc = Answers.Json(answer);
        return doc != null;
    }

    // What a small model gets wrong on its own: one kind given several times is made one; a frame that still holds more
    // kinds than a screen does is left without any (true is returned).
    private static bool Tidy(List<(RawFrame Frame, string Place)> answered)
    {
        var dropped = false;
        foreach (var (frame, _) in answered)
        {
            var kinds = frame.U.GroupBy(u => u.I == "?" ? "?" + u.Name : u.I, StringComparer.OrdinalIgnoreCase).Select(same =>
            {
                var one = same.First();
                one.P = same.SelectMany(u => u.P).DistinctBy(p => ((int)(p[0] * 50), (int)(p[1] * 50))).ToList();
                return one;
            }).ToList();
            if (kinds.Count > LocalKinds) { kinds.Clear(); dropped = true; }
            frame.U = kinds;
        }
        return dropped;
    }

    // The words of Prompts.Read, with the shape of the answer written out: the services do not all take a schema. A model on
    // this PC ("local") is shown no unit as an example: a small one copies it, position and all.
    private static string ServiceQuestion(List<double> batch, int step, int tiles, List<string> places, bool local)
    {
        const string example = "{\"photo\":3,\"name\":\"\",\"at\":[{\"x\":500,\"y\":300}],\"sure\":80,\"or_photo\":[]}";
        var units = local
            ? "- units: [] when you see no enemy. Else one entry for each kind of enemy you see, shaped {\"photo\":N,\"name\":\"\",\"at\":[{\"x\":X,\"y\":Y}],\"sure\":S,\"or_photo\":[]}, with photo"
            : "- units: one entry for each kind of enemy in the frame, with photo";
        return "The frames above are from one video, taken every " + step + " seconds. The times of this question: " + string.Join(", ", batch.Select(Prompts.Time)) + ".\n" +
            "Answer with only a JSON object like this one, one entry for every frame, in order:\n" +
            "{\"version\":\"\",\"frames\":[{\"time\":\"" + Prompts.Time(batch[0]) + "\",\"scene\":\"fight\",\"place\":\"none\",\"texts\":[],\"units\":[" + (local ? "" : example) + "]}]}\n" +
            "- version: the game's version number when it is written on screen, else \"\".\n" +
            "- scene: fight (the game seen from above, with or without a panel over it), nexus (the hub town), menu, loading or other.\n" +
            "- place: only when its name is written on screen, one of: " + string.Join("; ", places) + ". Else \"none\".\n" +
            "- texts: lines written on screen that name a place, an enemy or a boss, or that a character says." + (local ? " Three at most, none from the chat log." : "") + "\n" +
            units + " (its number on the sheets, 0 if none looks like it), name (the " +
            "name written by it, else \"\"), at (the centre of each enemy of that kind, x 0 to 1000 from the left and y 0 to 1000 from the " +
            "top" + (tiles > 1 ? " of its own frame in the grid, not of the whole picture" : "") + "), sure (0 to 100), or_photo (other numbers it could be).";
    }

    // The places a test's frames show, from the frames looked at first. None named: the zones the ground looked like; none
    // of those either: every zone.
    private List<string> PlacesOfTest(Reading reading, VideoEntry video, Span span)
    {
        var named = reading.Triage.Where(t => t.Pl.Length > 0 && t.Pl != "nexus").GroupBy(t => t.Pl).OrderByDescending(g => g.Count()).Take(3).Select(g => g.Key).ToList();
        return named.Count > 0 ? named : PlacesAround(reading, video, span);
    }

    // A few frames spread over the recording, with the floor of every zone numbered: which places it was in.
    private async Task TriageByService(Reading reading, TestAi ai, string key, string cut, List<double> times, CancellationToken stop)
    {
        var count = Math.Min(TriageSamples, times.Count);
        var sample = Enumerable.Range(0, count).Select(i => times[(int)((i + 0.5) * times.Count / count)]).ToList();
        var left = sample.Where(t => reading.Triage.All(x => Math.Abs(x.T - t) > 0.01)).ToList();
        if (left.Count == 0) { reading.TriageDone = true; Save(reading); return; }
        Progress("triage", (double)(sample.Count - left.Count) / sample.Count);

        var ground = await GroundSheet();
        var parts = new List<AiPart>();
        var images = TriageImagesOf(ai);
        if (ground.Png.Length > 0 && images > 1)
        {
            parts.Add(new AiPart("Ground sheet: the floor of each open world zone, numbered."));
            parts.Add(new AiPart("", GroundPicture(ai, ground.Png)));
        }
        var room = Math.Max(1, images - parts.Count / 2);
        var batch = left.Take(room * Math.Max(1, ai.Tiles)).ToList();
        foreach (var group in batch.Chunk(Math.Max(1, ai.Tiles)))
        {
            parts.Add(new AiPart(ai.Tiles > 1 ? "A grid of the frames at " + string.Join(", ", group.Select(Prompts.Time)) + ":" : $"The frame at {Prompts.Time(group[0])}:"));
            parts.Add(new AiPart("", ai.Tiles > 1 ? Pictures.Grid(group.Select(t => (Prompts.Time(t), FrameFile(cut, t))).ToList()) : File.ReadAllBytes(FrameFile(cut, group[0]))));
        }
        parts.Add(new AiPart(TriageQuestion(batch, OnOllama(ai))));

        PaceService(ai);
        AiAnswer answer;
        try { answer = await AskService(ai, key, Prompts.TriageSystem, parts, 4000, stop, IsData); }
        catch (AiException ex) when (ex.Problem == AiProblem.TooBig && Shrink(ai, parts)) { return; }
        CountService(reading, answer);
        AddTriage(reading, batch, reading.Step, answer.Text, ground.Keys);
        reading.TriageStep = Math.Max(1, (int)Math.Ceiling((double)(times[^1] + reading.Step) / count));
        reading.TriageDone = sample.All(t => reading.Triage.Any(x => Math.Abs(x.T - t) < 0.01));
        Save(reading);
        Progress("triage", (double)reading.Triage.Count / sample.Count);
    }

    // "each": the example has an entry for every frame. A small model answers as many entries as the example has.
    private string TriageQuestion(IReadOnlyList<double> batch, bool each)
    {
        var names = _places.All.Where(p => p.Kind != "event").Select(p => p.Name).Distinct().ToList();
        var entries = (each ? batch : batch.Take(1)).Select(t => "{\"time\":\"" + Prompts.Time(t) + "\",\"scene\":\"fight\",\"place\":\"none\",\"ground\":0}");
        return "For each frame above answer, as only this JSON object: {\"frames\":[" + string.Join(",", entries) + "]}\n- scene: fight, nexus, menu, loading or other.\n" +
            "- place: the zone or dungeon only when its name is written on screen, one of: " + string.Join("; ", names) + ". Else \"none\".\n" +
            "- ground: for a fight in the open world with no place name on screen, the number on the ground sheet of the zone whose floor looks " +
            "most like it; 0 when you cannot tell.";
    }

    // What an answer said about a batch of a triage goes into the reading; a frame it left out counts as fight. False when
    // the answer had nothing of it.
    private bool AddTriage(Reading reading, IReadOnlyList<double> batch, int step, string answer, IReadOnlyList<string> ground, bool onlySaid = false)
    {
        using var doc = Answers.Json(answer);
        var said = new Dictionary<double, JsonElement>();
        if (doc != null && doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("frames", out var frames) && frames.ValueKind == JsonValueKind.Array)
            foreach (var frame in frames.EnumerateArray())
                if (OnBatch(batch, step)(Prompts.Seconds(Reader.TextOf(frame, "time"))) is { } t) said[t] = frame.Clone();
        if (onlySaid && said.Count == 0) return false;
        foreach (var t in batch)
        {
            said.TryGetValue(t, out var frame);
            var number = frame.ValueKind == JsonValueKind.Object && frame.TryGetProperty("ground", out var g) && g.TryGetInt32(out var n) ? n : 0;
            reading.Triage.Add(new TriageFrame
            {
                T = t, S = Scene(TextOf(frame, "scene")), Pl = _places.Match(TextOf(frame, "place")),
                G = number >= 1 && number <= ground.Count ? ground[number - 1] : "",
            });
        }
        reading.Triage.Sort((a, b) => a.T.CompareTo(b.T));
        return said.Count > 0;
    }

    private static byte[] GroundPicture(TestAi ai, byte[] sheet) => OnOllama(ai) ? Pictures.Fit(Pictures.Jpeg(sheet), LocalSheetPixels) : Pictures.Jpeg(sheet);

    // Ollama is asked by its own API, which takes how big the context is. "usable": see AskOllama.
    private Task<AiAnswer> AskService(TestAi ai, string key, string system, IReadOnlyList<AiPart> parts, int maxTokens, CancellationToken stop,
        Func<string, bool> usable) =>
        OnOllama(ai) ? _services.AskOllama(AddressOf(ai), ai.Model, system, parts, maxTokens, stop, usable)
            : _services.Ask(AddressOf(ai), key, ai.Model, system, parts, maxTokens, stop);

    private int ImagesOf(TestAi ai) => _fewer.TryGetValue(ai.Id, out var images) ? Math.Min(images, ai.Images) : ai.Images;

    // A triage request carries more on this PC than a reading one: it has no unit to mix up and its answer is short.
    private int TriageImagesOf(TestAi ai) => OnOllama(ai) && !_fewer.ContainsKey(ai.Id) ? Math.Max(ai.Images, 4) : ImagesOf(ai);

    // Half the pictures of the request that was too big, down to a sheet and one of frames; false when it cannot be less.
    private bool Shrink(TestAi ai, IReadOnlyList<AiPart> parts)
    {
        var sent = parts.Count(p => p.Picture != null);
        if (sent <= 2) return false;
        _fewer[ai.Id] = Math.Max(2, (sent + 1) / 2);
        return true;
    }

    // Waits its turn when the service's requests a minute would be passed.
    private void PaceService(TestAi ai)
    {
        if (ai.Rpm <= 0) return;
        if (!_asked.TryGetValue(ai.Id, out var recent)) _asked[ai.Id] = recent = new();
        var now = DateTime.UtcNow;
        while (recent.Count > 0 && now - recent.Peek() >= TimeSpan.FromSeconds(60)) recent.Dequeue();
        if (recent.Count >= ai.Rpm) throw new QuotaReached(recent.Peek().AddSeconds(61).ToLocalTime(), string.Format(Strings.T("Keeping within {0} requests a minute."), ai.Rpm));
        recent.Enqueue(now);
    }

    private static void CountService(Reading reading, AiAnswer answer)
    {
        reading.Usage.InputTokens += answer.Input;
        reading.Usage.OutputTokens += answer.Output;
        reading.Usage.Requests++;
        if (answer.Note.Length > 0) Warn(reading, answer.Note);
    }
}
