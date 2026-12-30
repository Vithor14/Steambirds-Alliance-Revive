namespace SteambirdsReleaseTools.Videos;

// Which AI reads which video of the queue. Each video is read by one: two never share it, so what one says about it agrees
// with itself. You may choose it on the video; else the program does. Gemini opens YouTube links. Your other AIs, switched
// on in the queue, read videos from files: they go first for the ones there is a file of, and one with nothing to read
// waits for the next video to be downloaded for it (a setting), which no one else takes meanwhile. A model
// that runs out for the day gives its videos to another, or keeps them until tomorrow (a setting); one that fails or cannot
// go on gives them up. A video begun is finished by the same AI while it can.
internal sealed partial class Reader
{
    // The look for cuts: the light model while it has requests left, as it is cheap and tells as well.
    private string CheckModel(VideoConfig config) => HasRoom("lite", config) ? "lite" : "helium";

    // The AIs you switched on for the queue, run by the program: not Gemini (it has its own lanes) nor one you paste into.
    private List<TestAi> OtherReaders() => _ais.All().Where(a => a.Queue && a.Kind is "claude" or "grok" or "api").ToList();

    // The queue's next jobs, at most one for each lane: the videos already begun go on with their AI, and each free AI
    // takes the next one it can read.
    private IEnumerable<LaneJob> Queued(VideoConfig config, IReadOnlySet<string> taken)
    {
        var today = _store.Quota(QuotaDayNow());
        int Left(string model) => config.Plan != "free" || config.Of(model).Rpd <= 0 ? int.MaxValue : config.Of(model).Rpd - today.Asked(model);
        var first = config.Model;
        // The models that read the queue: yours, and the other one too when two videos go at once or when yours has no
        // request left today.
        string[] readers = config.TwoReaders || config.SwitchReader && Left(first) <= 0
            ? [first, ModelLimits.Models.First(m => m != first)] : [first];
        var others = OtherReaders().Where(a => !Resting(a.Id)).ToList();
        var checkBlocked = _halted && _keys.Get("gemini").Length > 0;   // Gemini has the look for cuts, and it is out for now

        // Gemini opens the link or takes the file; the others need the file, which can be downloaded for them.
        var downloads = config.AutoDownload && others.Count > 0 && _downloader.Possible;
        bool CanRead(string ai, VideoEntry video) => IsGemini(ai) || LocalFileOf(video) != null;
        bool CanFetch(VideoEntry video) => downloads && LocalFileOf(video) == null && Downloader.Downloadable(video)
            && !_downloader.Declined(video.Id) && Checkable(video) && !(config.SkipEdited && video.Cuts is { Cuts: true } && !video.Keep);
        bool OthersCan(VideoEntry video) => others.Any(a => CanRead(a.Id, video));
        bool OthersCould(VideoEntry video) => OthersCan(video) || CanFetch(video);
        bool Fits(VideoEntry video, string model) => RequestsLeft(SoFar(video, config), video.Duration, config, model) <= Left(model);
        // A video already begun stays with its AI. A model that ran out lets it go to another, when the settings say so and
        // there is one; one Google has halted lets it go to whoever can read it. One of yours that is off, resting or left
        // without the file lets it go.
        bool Keeps(string ai, VideoEntry video) => IsGemini(ai)
            ? !(_halted && OthersCould(video))
              && (Left(ai) > 0 || !config.SwitchReader || ModelLimits.Models.All(m => m == ai || Left(m) <= 0) && !OthersCould(video))
            : others.Any(a => a.Id == ai) && CanRead(ai, video);
        // The AI a video is tied to: the one you chose, else the one that began it while it can go on; "" when free.
        string Holder(VideoEntry video)
        {
            if (video.ReadBy.Length == 0) return "";
            var chosen = video.Ai.Length > 0 && (IsGemini(video.Ai) || _ais.Find(video.Ai) != null) ? video.Ai : "";
            if (chosen.Length > 0) return chosen;
            return Keeps(video.ReadBy, video) ? video.ReadBy : "";
        }

        // A video without a look for cuts waits while Gemini, which does it, is out.
        bool Checkable(VideoEntry video) => !checkBlocked || !config.SkipEdited || video.Cuts != null || video.Keep;

        var reading = _lanes.Values.Where(l => l.Job is { Kind: "read" or "check" }).Select(l => l.Job!.Id).ToHashSet();
        var busy = new HashSet<string>(taken);
        var waiting = new List<VideoEntry>();
        var wanted = new List<string>();      // for your AIs to be downloaded, the first first
        foreach (var id in _store.Queue)
        {
            var video = _store.Find(id);
            // One taken off the list goes to any: its step drops it.
            var held = video == null ? first : Holder(video);
            if (held.Length > 0)
            {
                // One of yours that is off, resting, without its file or waiting for the look for cuts keeps the video waiting.
                if (video != null && !IsGemini(held) && !(others.Any(a => a.Id == held) && CanRead(held, video) && Checkable(video)))
                {
                    if (others.Any(a => a.Id == held) && CanFetch(video)) wanted.Add(id);
                    continue;
                }
                var lane = IsGemini(held) ? held : LaneOf(held);
                busy.Add(lane);
                yield return new LaneJob(lane, "read", id, held);
            }
            else if (!reading.Contains(id)) waiting.Add(video!);
        }
        // The one being downloaded waits for your AIs, unless you gave it to Gemini.
        var fetching = downloads ? _downloader.Fetching : null;
        if (fetching != null) waiting.RemoveAll(v => v.Id == fetching && LocalFileOf(v) == null && !IsGemini(v.Ai));

        // Your AIs first, for the videos with a file.
        foreach (var ai in others)
        {
            var lane = LaneOf(ai.Id);
            if (busy.Contains(lane)) continue;
            var next = waiting.FirstOrDefault(v => (v.Ai == ai.Id || v.Ai.Length == 0) && CanRead(ai.Id, v) && Checkable(v));
            if (next == null) continue;
            busy.Add(lane);
            waiting.Remove(next);
            yield return new LaneJob(lane, "read", next.Id, ai.Id);
        }

        // Then Gemini, with the videos only it can read ahead of those another of yours could. What it takes now is not
        // downloaded for yours.
        var gemini = !_halted && _keys.Get("gemini").Length > 0;
        foreach (var model in readers.Union(waiting.Select(v => v.Ai).Where(IsGemini)).ToList())
        {
            if (busy.Contains(model)) continue;
            // One you gave it is taken even when it has no request left: it waits for tomorrow with it. One of your
            // choice must have a request left, and among two, one that can read it to the end goes before one that cannot.
            bool Takes(VideoEntry v) => v.Ai.Length > 0 ? v.Ai == model
                : readers.Contains(model) && Left(model) > 0 && (readers.Length == 1 || Fits(v, model) || !readers.Any(m => Fits(v, m)));
            var next = waiting.Where(Takes).OrderBy(v => v.Ai.Length == 0 && OthersCan(v) ? 1 : 0).FirstOrDefault();
            if (next == null) continue;
            if (gemini) waiting.Remove(next);
            yield return new LaneJob(model, "read", next.Id, model);
        }
        // With no request left today anywhere, yours waits for tomorrow with the next video only it can read.
        if (!busy.Contains(first) && readers.All(m => Left(m) <= 0) && waiting.FirstOrDefault(v => v.Ai.Length == 0 && !OthersCould(v)) is { } left)
            yield return new LaneJob(first, "read", left.Id, first);

        // A download for one of yours with nothing to read, one at a time; while it runs or waits out a pause, so does the queue.
        if (!downloads) yield break;
        foreach (var ai in others.Where(a => !busy.Contains(LaneOf(a.Id))))
            if (waiting.FirstOrDefault(v => (v.Ai == ai.Id || v.Ai.Length == 0) && CanFetch(v)) is { } next) wanted.Add(next.Id);
        _awaiting = fetching != null && _store.Queue.Contains(fetching)
            || wanted.Count > 0 && (_downloader.Want(wanted[0]) || _downloader.Fetching != null || _downloader.State.Until != null);
    }

    // The file of a video that another AI can read: your download of it, or your own recording; null when there is none.
    public static string? LocalFileOf(VideoEntry video) => new[] { video.Copy, video.File }.FirstOrDefault(f => f != null && File.Exists(f));

    // What was read of a video, or the empty reading it will start with.
    private Reading SoFar(VideoEntry video, VideoConfig config) =>
        (_store.HasReading(video.Id, false) ? _store.LoadReading(video.Id, false) : null)
        ?? new Reading { Step = video.Step > 0 ? video.Step : config.Step, TriageStep = config.SkipSeconds };
}
