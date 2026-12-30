using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// A video of the queue read by one of your AIs, from the file you have of it: a triage of the whole video, then its
// fights, as Gemini does, with the frames cut on this PC. The look for cuts stays Gemini's, which hears what is said. An
// AI that fails or cannot go on rests, and its videos go to the others.
internal sealed partial class Reader
{
    private const int TriageTiles = 4;          // small frames in one picture: telling a fight from a menu needs no more
    private const int TriageWidth = 640;
    private const int TriageMost = 120;         // frames in one request of a service

    // The AIs that stopped reading the queue, until when (MaxValue: until you start it again) and why.
    private readonly Dictionary<string, (DateTime Until, string Why)> _resting = [];

    private bool Resting(string ai) => _resting.TryGetValue(ai, out var rest) && DateTime.Now < rest.Until;

    // The video's own fault (its file is gone or cannot be read): it leaves the queue with the reason, and the AI goes on.
    private sealed class VideoProblem(string message) : Exception(message);

    private static string QueueFolder(string video, string part = "") => WorkFolder("queue-" + video, part);

    // The frames cut for a video of the queue, once it is done with.
    public static void CleanQueueFolder(string video)
    {
        try { if (Directory.Exists(QueueFolder(video))) Directory.Delete(QueueFolder(video), recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }     // it is in the temporary folder
    }

    private async Task<StepResult> StepQueueOther(VideoEntry video, TestAi ai, string key, CancellationToken stop)
    {
        var config = _store.Config;
        if (config.SkipEdited && video.Cuts is { Cuts: true } && !video.Keep) return Leave(video);
        if (_units.All.Count == 0) throw new VideoProblem(_units.Problem.Length > 0 ? Strings.T(_units.Problem) : Strings.T("There are no unit pictures on this PC yet."));
        var file = LocalFileOf(video) ?? throw new VideoProblem(Strings.T("The video file is no longer there."));
        double duration = video.Duration;
        if (duration <= 0)
        {
            duration = (await OfFile(() => Ffmpeg.Probe(file, stop))).Seconds;
            var seconds = (int)Math.Ceiling(duration);
            _store.Update(video.Id, v => v.Duration = seconds);
            video.Duration = seconds;
        }
        // The look for cuts is Gemini's; with no key there is none.
        if (config.SkipEdited && video.Cuts == null && !video.Keep && key.Length > 0)
        {
            var found = await CheckFile(video, file, key, config, stop);
            _store.Update(video.Id, v => v.Cuts = found);
            return found.Cuts ? Leave(video) : StepResult.More;
        }

        var reading = _store.LoadReading(video.Id, false) ?? new Reading
        {
            Video = video.Id, Source = ai.Kind == "claude" ? "claude-code" : ai.Kind, Step = video.Step > 0 ? video.Step : config.Step,
            TriageStep = config.SkipSeconds, Started = DateTime.Now,
        };
        if (reading.Models.Count == 0 && reading.Usage.Requests > 0 && reading.Model.Length > 0) reading.Models.Add(reading.Model);
        reading.Model = ai.Name;
        if (!reading.Models.Contains(ai.Name)) reading.Models.Add(ai.Name);

        var step = Math.Max(1, reading.Step);
        var cut = QueueFolder(video.Id, FramesFolder(ai, step));
        var times = await OfFile(() => CutFrames(file, duration, cut, step, WidthFor(ai), stop));
        if (times.Count == 0) throw new VideoProblem(Strings.T("No frame could be cut from this file."));
        var work = QueueFolder(video.Id, ai.Id);
        Directory.CreateDirectory(work);
        if (!reading.TriageDone)
        {
            await TriageOther(reading, ai, work, cut, times, duration, stop);
            return StepResult.More;
        }

        var pending = Pending(reading, duration, config);
        var frames = times.Where(t => pending.Any(s => t >= s.A - 0.01 && t < s.B - 0.01)).ToList();
        if (frames.Count == 0)
        {
            // What is left of the stretches has no frame (the last second of the video).
            reading.Read = Merge(reading.Read.Concat(pending));
            reading.Finished ??= DateTime.Now;
            Save(reading);
            return StepResult.Read;
        }
        var read = reading.Read.Sum(s => s.B - s.A);
        var all = read + pending.Sum(s => s.B - s.A);
        Progress("read", read / Math.Max(1, all));
        if (ai.Kind == "api") await ReadByService(reading, ai, work, cut, frames, all, span => PlacesAround(reading, video, span), stop);
        else await ReadByAgent(reading, ai, work, cut, frames, all, stop);
        return StepResult.More;
    }

    // What ffmpeg cannot do with this file is the video's fault; without ffmpeg it is not.
    private static async Task<T> OfFile<T>(Func<Task<T>> work)
    {
        try { return await work(); }
        catch (InvalidOperationException ex) when (Ffmpeg.Available) { throw new VideoProblem(ex.Message); }
    }

    // The look for cuts of a video another AI reads: a clip of the start of its file, with its sound, is sent to Gemini, so
    // none of the day's hours of YouTube video goes to it.
    private async Task<CutCheck> CheckFile(VideoEntry video, string file, string key, VideoConfig config, CancellationToken stop)
    {
        var clip = QueueFolder(video.Id, "clip.mp4");
        if (!File.Exists(clip))
        {
            Progress("check", 0);
            await OfFile(async () => { await Ffmpeg.Clip(file, clip, CheckSeconds, stop); return true; });
        }
        config.Model = CheckModel(config);
        if (_lane.Value is { } lane) lane.Model = config.Model;
        var sent = new VideoEntry { Id = video.Id + "-clip", Title = video.Title, Duration = video.Duration, File = clip };
        var hearing = _store.Hearing;
        var found = await CheckCuts(sent, key, config, stop);
        if (_store.Hearing != hearing) Hearing(hearing);       // what a file takes says nothing of a YouTube link
        await Forget(sent.Id, key, stop);
        return found;
    }

    // The triage by your AI: as Gemini's, a frame every few seconds over the whole video, here small and in grids, with
    // the floors of the zones numbered.
    private async Task TriageOther(Reading reading, TestAi ai, string work, string cut, List<double> times, double duration, CancellationToken stop)
    {
        var every = Math.Max(1, reading.TriageStep);
        var all = Enumerable.Range(0, (int)Math.Ceiling(duration / every)).Select(i => (double)i * every).ToList();
        var left = all.Where(t => reading.Triage.All(x => Math.Abs(x.T - t) > 0.01)).ToList();
        if (left.Count == 0) { reading.TriageDone = true; Save(reading); return; }
        Progress("triage", 1 - (double)left.Count / all.Count);

        // The cut frame nearest to each time of the triage.
        string Picture(double t) => FrameFile(cut, times.MinBy(x => Math.Abs(x - t)));
        var tiles = Math.Max(TriageTiles, ai.Tiles);
        var ground = await GroundSheet();
        List<double> batch;
        string text;
        if (ai.Kind == "api")
        {
            var key = ServiceKey(ai);
            var images = TriageImagesOf(ai);
            var parts = new List<AiPart>();
            var floors = ground.Png.Length > 0 && images > 1;
            if (floors)
            {
                parts.Add(new AiPart("Ground sheet: the floor of each open world zone, numbered."));
                parts.Add(new AiPart("", GroundPicture(ai, ground.Png)));
            }
            batch = left.Take(Math.Min(TriageMost, Math.Max(1, images - (floors ? 1 : 0)) * tiles)).ToList();
            foreach (var group in batch.Chunk(tiles))
            {
                parts.Add(new AiPart("A grid of the frames at " + string.Join(", ", group.Select(Prompts.Time)) + ":"));
                parts.Add(new AiPart("", Pictures.Grid(group.Select(t => (Prompts.Time(t), Picture(t))).ToList(), TriageWidth)));
            }
            parts.Add(new AiPart(TriageQuestion(batch, OnOllama(ai))));
            PaceService(ai);
            AiAnswer answer;
            try { answer = await AskService(ai, key, Prompts.TriageSystem, parts, Math.Clamp(batch.Count * 60 + 1000, 4000, 16000), stop, IsData); }
            catch (AiException ex) when (ex.Problem == AiProblem.TooBig && Shrink(ai, parts)) { return; }
            CountService(reading, answer);
            text = answer.Text;
        }
        else
        {
            var program = AgentProgram(ai);
            batch = left.Take(AgentFrames * tiles).ToList();
            var folder = Path.Combine(work, "grids");
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.EnumerateFiles(folder)) File.Delete(old);
            var grids = new List<string>();
            foreach (var group in batch.Chunk(tiles))
            {
                var name = $"g_{(int)group[0]:00000}.jpg";
                File.WriteAllBytes(Path.Combine(folder, name), Pictures.Grid(group.Select(t => (Prompts.Time(t), Picture(t))).ToList(), TriageWidth));
                grids.Add(name);
            }
            var floors = ground.Png.Length > 0;
            if (floors) File.WriteAllBytes(Path.Combine(work, "ground.png"), ground.Png);
            var names = _places.All.Where(p => p.Kind != "event").Select(p => p.Name).Distinct().ToList();
            File.WriteAllText(Path.Combine(work, "request.md"), ClaudePack.TriageRequest(grids, names, floors));
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var already = 1 - (double)left.Count / all.Count;
            var answer = await AgentCli.Run(ai.Kind, program, ai.Model, work, "Read the file request.md in this folder and do exactly what it asks.",
                file => { if (grids.Contains(file, StringComparer.OrdinalIgnoreCase) && seen.Add(file)) Progress("triage", already + (double)seen.Count * tiles / all.Count); },
                AgentLimit, stop);
            File.WriteAllText(Path.Combine(work, "answer.txt"), answer.Text);
            // Claude Code says what it used; Grok does not, so its tokens are estimated from the pictures.
            reading.Usage.InputTokens += answer.Input > 0 ? answer.Input : grids.Count * 1100;
            reading.Usage.OutputTokens += answer.Output > 0 ? answer.Output : answer.Text.Length / 4;
            reading.Usage.Spend += answer.Cost;
            reading.Usage.Requests++;
            text = answer.Text;
        }

        var said = AddTriage(reading, batch, every, text, ground.Keys, onlySaid: true);
        reading.TriageDone = all.All(t => reading.Triage.Any(x => Math.Abs(x.T - t) < 0.01));
        Save(reading);      // its tokens were spent all the same
        if (!said)
            throw new InvalidOperationException(string.Format(Strings.T("{0} answered without the data that was asked: {1}"), ai.Name,
                text.Length > 300 ? text[..300] + "..." : text));
        Progress("triage", (double)reading.Triage.Count / all.Count);
    }

    private static string AgentProgram(TestAi ai) =>
        AgentCli.Find(ai.Kind) ?? throw new AiException(AiProblem.Key, string.Format(Strings.T("{0} is not on this PC."), AgentCli.Name(ai.Kind)));

    // One of yours failed on a video of the queue. The video's own fault drops the video. A limit of the day lets another
    // take it meanwhile, or waits for the time told (the setting). A missing program, key or model stops the AI at once,
    // other failures after the third in a row: until you start the queue again, and its videos go to the others.
    private async Task OtherFailed(Lane lane, LaneJob job, TestAi ai, Exception ex, CancellationToken closing)
    {
        if (ex is VideoProblem or GeminiException)
        {
            _store.Change(lib =>
            {
                lib.Queue.Remove(job.Id);
                if (lib.Videos.FirstOrDefault(v => v.Id == job.Id) is { } video) video.Error = ex.Message;
            });
            return;
        }
        if (ex is AiException { Problem: AiProblem.Busy, Wait: { } wait } && wait > TimeSpan.FromMinutes(15))
        {
            lane.Failures = 0;
            if (_store.Config.SwitchReader) _resting[ai.Id] = (DateTime.Now + wait, ex.Message);
            else await WaitFor(lane, DateTime.Now + wait, ex.Message, closing);
            return;
        }
        if (ex is not AiException { Problem: AiProblem.Key or AiProblem.Request } && ++lane.Failures < 3)
        {
            await WaitFor(lane, DateTime.Now + TimeSpan.FromSeconds(10 * lane.Failures), ex.Message, closing);
            return;
        }
        lane.Failures = 0;
        _resting[ai.Id] = (DateTime.MaxValue, ex.Message);
    }
}
