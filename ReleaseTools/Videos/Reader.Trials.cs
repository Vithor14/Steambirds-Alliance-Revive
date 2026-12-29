namespace SteambirdsReleaseTools.Videos;

// The tests against the ground truth: a recording read by one AI, into the test's own folder. Each AI reads in its own
// lane, next to the others, even with the queue paused, and they leave the videos' own readings alone.
internal sealed partial class Reader
{
    public void Test(string trial, string ai)
    {
        Unhalt();
        _store.Change(lib =>
        {
            var job = trial + "/" + ai;
            if (!lib.Tests.Contains(job)) lib.Tests.Add(job);
            lib.Testing = true;
        });
        Wake();
    }

    // After a pause: the tests asked for go on (the queue of videos stays as it was).
    public void ResumeTests()
    {
        Unhalt();
        _store.Change(lib => lib.Testing = lib.Tests.Count > 0);
        Retry();
    }

    // Takes a test's jobs out (of one AI, or of them all).
    public void CancelTests(string trial, string ai = "") =>
        Cancel(job => ai.Length > 0 ? job == trial + "/" + ai : job.StartsWith(trial + "/", StringComparison.Ordinal));

    // An AI taken from the list: its jobs go.
    public void CancelAi(string ai) => Cancel(job => job.EndsWith("/" + ai, StringComparison.Ordinal));

    // A Gemini request being read is left to finish (its tokens are spent anyway); the others are stopped.
    private void Cancel(Func<string, bool> which)
    {
        foreach (var lane in _lanes.Values)
            if (lane.Job is { Kind: "test" } running && which(running.Id)) lane.Stop?.Cancel();
        _store.Change(lib =>
        {
            lib.Tests.RemoveAll(job => which(job));
            if (lib.Tests.Count == 0) lib.Testing = false;
        });
        Wake();
    }

    private static (string Trial, string Ai) Job(string job) => (job[..job.IndexOf('/')], job[(job.IndexOf('/') + 1)..]);

    // The video the steps below see: the recording, under an id of its own so that its upload is kept between two AIs.
    private VideoEntry? TestVideo(string job)
    {
        var trial = _trials.Load(Job(job).Trial);
        return trial == null ? null : new VideoEntry
        {
            Id = "trial-" + trial.Id, Title = trial.Title, File = trial.File, Duration = (int)Math.Ceiling(trial.Duration),
        };
    }

    private async Task<StepResult> StepTest(string job, VideoEntry video, string key, CancellationToken stop)
    {
        var (id, ai) = Job(job);
        var trial = _trials.Load(id) ?? throw new InvalidOperationException(Strings.T("This test is no longer there."));
        var config = _store.Config;
        config.Model = ai;
        config.SkipPlaces = [];   // a test reads the whole recording

        // A recording goes as a small copy: two frames a second, at most 1280 wide, without sound.
        // "send-2": the copies made before had their pictures a quarter of a second late, and are made again.
        var proxy = Path.Combine(_trials.Folder(id), "send-2.mp4");
        using (await Alone("proxy:" + id, stop))
            if (!File.Exists(proxy))
            {
                Progress("prepare", 0);
                await Ffmpeg.Proxy(trial.File, proxy, stop);
            }
        video.File = proxy;

        var reading = _trials.LoadRun(id, ai) ?? new Reading
        {
            Video = video.Id, Source = "gemini", Step = config.Step, TriageStep = config.SkipSeconds, Started = DateTime.Now,
        };
        reading.Store = _trials.RunPath(id, ai);
        reading.Model = ModelId(ai);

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

    // A test's job is over: read to the end, or it failed.
    private async Task FinishTest(string job, string video, string key, string problem, CancellationToken stop)
    {
        var (id, ai) = Job(job);
        _store.Change(lib =>
        {
            lib.Tests.Remove(job);
            if (lib.Tests.Count == 0) lib.Testing = false;
        });
        _trials.Update(id, t => { if (problem.Length > 0) t.Errors[ai] = problem; else t.Errors.Remove(ai); });
        // The upload is kept for the other AI of the same test.
        if (!_store.Tests.Any(j => j.StartsWith(id + "/", StringComparison.Ordinal))) await Forget(video, key, stop);
        TestDone?.Invoke(id, ai, problem);
    }
}
