using SteambirdsReleaseTools.Ai;

namespace SteambirdsReleaseTools.Videos;

// What one lane is doing. Kind: "read" (the queue), "check" (a look for cuts), "close" (a close look) or "test". Id is
// the video, the unit or "<trial>/<ai>". Lane: the Gemini model, "local" (the models on this PC) or an AI. Ai: the one
// reading. Until: it waits for a limit.
internal sealed record RunningJob(string Kind, string Id, string Lane, string Ai, string Phase, double Fraction, string Message, DateTime? Until);

// An AI of yours that stopped reading the queue, and why. Until: when it goes on; null: when you start the queue again.
internal sealed record RestingAi(string Ai, string Name, string Why, DateTime? Until);

// What the program is reading, for the screens. Jobs are what runs now, one for each AI reading at the same time, the
// queue's video first. Checks and Tests are how many are asked for. Halted: Google refused or cannot be reached (Problem
// says), so nothing goes to Gemini until asked again.
internal sealed record QueueState(
    bool Running, IReadOnlyList<RunningJob> Jobs, string Problem, bool Halted,
    double TodaySeconds, double TodaySpend, double LimitSeconds, int TodayRequests,
    long TodayInput, long TodayOutput, long PeakMinute, int Checks, bool Checking,
    int Tests, bool Testing, IReadOnlyDictionary<string, int> TodayByModel,
    List<string> CloseUps, bool ClosingUp, IReadOnlyList<RestingAi> Resting);

// The queue, the looks for cuts, the close looks and the tests run side by side: one job at a time for each AI, so one that
// is slow or waits for its limit does not hold the others. Each Gemini model has a lane of its own (its limits are its
// own), the models on this PC share one (they share the graphics card) and every other AI has its own. All of it runs on
// the window's thread, taking turns where it waits.
internal sealed partial class Reader
{
    private sealed record LaneJob(string Lane, string Kind, string Id, string Ai);

    private sealed class Lane
    {
        public LaneJob? Job, Last;          // Job is null when the lane is free
        public Task Work = Task.CompletedTask;
        public string Video = "", Phase = "", Message = "", Model = "";     // Model: the one its request goes to
        public double Fraction;
        public DateTime? Until;
        public CancellationTokenSource? Stop;
        public int Minutes, Failures;       // refusals in a row, which end in a longer wait or a halt
    }

    private readonly Dictionary<string, Lane> _lanes = [];
    private readonly AsyncLocal<Lane?> _lane = new();              // the lane a step runs in
    private readonly Dictionary<string, SemaphoreSlim> _gates = [];
    private CancellationTokenSource _nap = new();
    private Task? _loop;
    private string _problem = "";
    private bool _halted;
    private int _retries;                   // raised when what waits for a limit should ask again
    private bool _awaiting;                 // the queue waits for a download of one of your AIs' videos

    public QueueState State
    {
        get
        {
            var day = _store.Quota(QuotaDayNow());
            var jobs = _lanes.Values.Where(l => l.Job != null).OrderBy(l => l.Job!.Kind switch { "read" => 0, "check" => 1, "close" => 2, _ => 3 })
                .Select(l => new RunningJob(l.Job!.Kind, l.Job.Id, l.Job.Lane, l.Job.Ai, l.Phase, l.Fraction, l.Message, l.Until)).ToList();
            var resting = _resting.Where(r => Resting(r.Key))
                .Select(r => new RestingAi(r.Key, _ais.Find(r.Key)?.Name ?? r.Key, r.Value.Why, r.Value.Until == DateTime.MaxValue ? null : r.Value.Until)).ToList();
            return new QueueState(_store.Running, jobs, _problem, _halted,
                day.VideoSeconds, day.Spend, FreeSecondsPerDay, day.Requests, day.InputTokens, day.OutputTokens, day.PeakMinute,
                _store.Checks.Count, _store.Checking, _store.Tests.Count, _store.Testing, day.ByModel,
                _store.CloseUps, _store.ClosingUp, resting);
        }
    }

    public void Start()
    {
        Unhalt();
        _store.Change(lib => { lib.Running = true; lib.Checking = true; lib.Testing = true; lib.ClosingUp = true; });
        _downloader.Restart();
        Retry();
    }

    // Looks for cuts in the videos asked for. A paused queue stays paused.
    public void Check(List<string> ids)
    {
        Unhalt();
        _store.Change(lib =>
        {
            lib.Checks.AddRange(ids.Where(id => !lib.Checks.Contains(id)));
            lib.Checking = true;
        });
        Wake();
    }

    public void CancelChecks()
    {
        _store.Change(lib => { lib.Checks.Clear(); lib.Checking = false; });
        _looked = _leftOut = 0;
        Wake();
    }

    // The requests being read are left to finish (their tokens are spent anyway); nothing new is sent after them.
    public void Pause()
    {
        _store.Change(lib => { lib.Running = false; lib.Checking = false; lib.Testing = false; lib.ClosingUp = false; });
        _downloader.StopAutomatic();
        Nudge();
        Changed?.Invoke();
    }

    // After the settings or a key changed: what waits for a limit asks again, and an AI that had stopped is tried again.
    public void Retry()
    {
        _retries++;
        _resting.Clear();
        Wake();
    }

    // Looks at the lists again: after they changed, or to go on after the program opened.
    public void Wake()
    {
        _downloader.Tidy(Busy());
        Nudge();
        if ((_store.Running || _store.Checking || _store.Testing || _store.ClosingUp) && (_loop == null || _loop.IsCompleted)) _loop = Run(_closing.Token);
        Changed?.Invoke();
    }

    // Ends the naps, so what changed is seen now.
    private void Nudge()
    {
        _nap.Cancel();
        _nap = new CancellationTokenSource();
    }

    private HashSet<string> Busy() => _lanes.Values.Where(l => l.Job != null).Select(l => l.Job!.Id).ToHashSet();

    // Gives each free lane the first job asked of its AI, until nothing is left to do.
    private async Task Run(CancellationToken closing)
    {
        await Task.Yield();
        while (!closing.IsCancellationRequested)
        {
            _downloader.Tidy(Busy());
            _awaiting = false;
            foreach (var job in Asked().ToList())
            {
                if (_halted && IsGemini(job.Lane)) continue;
                if (!_lanes.TryGetValue(job.Lane, out var lane)) _lanes[job.Lane] = lane = new Lane();
                if (lane.Job != null || _lanes.Values.Any(l => l.Job is { } busy && Same(busy, job))) continue;
                // A video stays with the model that begins it (Reader.Queue.cs).
                if (job.Kind == "read" && _store.Find(job.Id) is { } video && video.ReadBy != job.Ai) _store.Update(job.Id, v => v.ReadBy = job.Ai);
                lane.Job = job;
                lane.Work = Turn(lane, job, closing);
            }
            Changed?.Invoke();
            var working = _lanes.Values.Where(l => l.Job != null).Select(l => l.Work).ToList();
            if (working.Count == 0 && !_awaiting) break;
            using var changed = CancellationTokenSource.CreateLinkedTokenSource(_nap.Token, closing);
            await Task.WhenAny(working.Append(Task.Delay(Timeout.InfiniteTimeSpan, changed.Token)));
            changed.Cancel();
        }
        // Nothing left: they switch off, so what comes later waits for "Start" (and, when paid, for the cost). The queue
        // too when what is left of it has no AI that can read it now: the screens say why.
        if (!closing.IsCancellationRequested)
            _store.Change(lib =>
            {
                if (lib.Checks.Count == 0) lib.Checking = false;
                if (lib.Tests.All(test => _halted && IsGemini(LaneOf(Job(test).Ai)))) lib.Testing = false;    // none, or none that can run
                lib.Running = false;
                if (lib.CloseUps.Count == 0) lib.ClosingUp = false;
            });
        Changed?.Invoke();
    }

    // Everything asked for, what goes first first: the looks for cuts (they are short), the close looks, the tests and the
    // queue. All but the queue run with it paused. Each names the lane it goes to.
    private IEnumerable<LaneJob> Asked()
    {
        var config = _store.Config;
        var taken = _lanes.Where(l => l.Value.Job != null).Select(l => l.Key).ToHashSet();
        LaneJob Take(string lane, string kind, string id, string ai)
        {
            taken.Add(lane);
            return new LaneJob(lane, kind, id, ai);
        }
        if (_store.Checking)
        {
            var model = CheckModel(config);
            foreach (var id in _store.Checks) yield return Take(model, "check", id, model);
        }
        if (_store.ClosingUp)
            foreach (var unit in _store.CloseUps)
            {
                var model = _closeUps.Load(unit)?.Model ?? config.Model;
                yield return Take(model, "close", unit, model);
            }
        if (_store.Testing)
            foreach (var test in _store.Tests) yield return Take(LaneOf(Job(test).Ai), "test", test, Job(test).Ai);
        if (_store.Running)
            foreach (var job in Queued(config, taken)) yield return job;
    }

    // The models on this PC go one at a time, whatever they are: the graphics card holds one well.
    private string LaneOf(string ai) =>
        _ais.Find(ai) is { Kind: "api" } other && AiPreset.Find(other.Preset)?.Local == true ? "local" : ai;

    private static bool IsGemini(string lane) => ModelLimits.Models.Contains(lane);

    // A video is never read by two lanes at once, nor a close look or a test done twice.
    private static bool Same(LaneJob a, LaneJob b) =>
        a.Id == b.Id && (a.Kind == b.Kind || a.Kind is "read" or "check" && b.Kind is "read" or "check");

    // One request (a run, for Claude Code and Grok) of a job, with what follows it: the job done, a wait or its failure.
    private async Task Turn(Lane lane, LaneJob job, CancellationToken closing)
    {
        _lane.Value = lane;
        // The next request of the same job keeps the video and the progress on the screen.
        if (lane.Last != job) (lane.Video, lane.Phase, lane.Fraction) = ("", "", 0);
        (lane.Last, lane.Message, lane.Until) = (job, "", null);
        try
        {
            await Task.Yield();     // never over before the loop waits for it
            await Step(lane, job, closing);
        }
        catch (OperationCanceledException) { }      // the window closes
        catch (Exception ex)
        {
            // What was not foreseen (a list that cannot be saved): everything stops, or it would be tried over and over.
            _problem = ex.Message;
            Pause();
        }
        finally { lane.Job = null; }     // the loop tells the screens, once what comes next has started
    }

    private async Task Step(Lane lane, LaneJob job, CancellationToken closing)
    {
        var (kind, id) = (job.Kind, job.Id);
        var look = kind == "close" ? _closeUps.Load(id) : null;
        if (kind == "close" && look?.Next == null) { _store.Change(lib => lib.CloseUps.Remove(id)); return; }
        var video = look != null ? CloseVideo(look) : kind == "test" ? TestVideo(id) : _store.Find(id);
        if (video == null)
        {
            if (kind == "close") FinishCloseUp(id, Strings.T("A video of this close look is no longer on the list."));
            else _store.Change(lib => { lib.Queue.Remove(id); lib.Checks.Remove(id); lib.Tests.Remove(id); });
            return;
        }
        (lane.Video, lane.Model) = (video.Id, job.Lane);

        // A test or a video of the queue read by an AI that is not Gemini needs no Gemini key (but for the look for cuts),
        // and can be stopped while it is read.
        var other = kind is "test" or "read" && _ais.Find(job.Ai) is { Kind: not "gemini" } found ? found : null;
        var key = _keys.Get("gemini");
        if (key.Length == 0 && other == null) { Halt(Strings.T("There is no Gemini key yet: type it in Settings.")); return; }
        if (kind == "test" && other == null && !IsGemini(Job(id).Ai))
        {
            await FinishTest(id, video.Id, key, Strings.T("This AI is no longer in the list."), closing);
            return;
        }
        if (kind == "read" && other == null && !IsGemini(job.Ai)) return;       // gone meanwhile: the next look leaves it out
        lane.Stop?.Dispose();
        lane.Stop = CancellationTokenSource.CreateLinkedTokenSource(closing);

        try
        {
            var done = look != null ? await StepCloseUp(look, video, key, closing)
                : kind == "test" ? other == null ? await StepTest(id, video, key, closing) : await StepOther(id, video, other, lane.Stop.Token)
                : other == null ? await StepVideo(video, key, kind == "check", job.Lane, closing)
                : await StepQueueOther(video, other, key, lane.Stop.Token);
            lane.Minutes = lane.Failures = 0;
            if (other == null && !_halted) _problem = "";
            if (done != StepResult.More)
            {
                if (kind == "close") { if (_store.CloseUps.Contains(id)) FinishCloseUp(id, ""); }
                else if (kind == "test") await FinishTest(id, video.Id, key, "", closing);
                else await Finish(id, done, kind == "check", key, closing);
            }
            Changed?.Invoke();
            await Nap(other == null && _store.Config.Plan == "free" ? TimeSpan.FromSeconds(4) : TimeSpan.FromMilliseconds(400), closing);
        }
        catch (QuotaReached limit)
        {
            await WaitFor(lane, limit.Until, limit.Message, closing);
        }
        catch (GeminiException ex) when (ex.Problem == GeminiProblem.Key)
        {
            Halt(string.Format(Strings.T("Google refused the key: {0}"), ex.Message));
        }
        catch (GeminiException ex) when (ex.Problem == GeminiProblem.Day)
        {
            // The model is marked as used up: its videos go to the other, or wait for the day to start again.
            if (!UsedUp(lane.Model, _store.Config))
                await WaitFor(lane, QuotaResetLocal(), Strings.T("Google says today's quota is used up."), closing);
        }
        catch (GeminiException ex) when (ex.Problem == GeminiProblem.Minute)
        {
            // Requests in a row refused like this mean the limit of the day, not of the minute.
            if (++lane.Minutes > 6) { lane.Minutes = 0; if (!UsedUp(lane.Model, _store.Config)) await WaitFor(lane, QuotaResetLocal(), ex.Message, closing); }
            else await WaitFor(lane, DateTime.Now + (ex.Wait ?? TimeSpan.FromSeconds(30 * lane.Minutes)), Strings.T("Google asked to slow down."), closing);
        }
        catch (GeminiException ex) when (ex.Problem is GeminiProblem.Server or GeminiProblem.Network)
        {
            if (++lane.Failures > 4) { Halt(ex.Message); lane.Failures = 0; }
            else await WaitFor(lane, DateTime.Now + TimeSpan.FromSeconds(20 * lane.Failures), ex.Message, closing);
        }
        // A service or an agent asked to slow down, or could not be reached: wait and try again, a few times. A wait too
        // long (a daily limit) ends the test, which can go on later.
        catch (AiException ex) when (ex.Problem == AiProblem.Busy && ex.Wait <= TimeSpan.FromMinutes(15) && ++lane.Minutes <= 6)
        {
            await WaitFor(lane, DateTime.Now + (ex.Wait ?? TimeSpan.FromMinutes(1)), ex.Message, closing);
        }
        catch (AiException ex) when (ex.Problem is AiProblem.Server or AiProblem.Network && ++lane.Failures <= 4)
        {
            await WaitFor(lane, DateTime.Now + TimeSpan.FromSeconds(20 * lane.Failures), ex.Message, closing);
        }
        // Stopped by you (the job is off its list already), or the window closing.
        catch (OperationCanceledException) { }
        // An AI of yours that cannot go on gives its videos up (Reader.QueueOther.cs).
        catch (Exception ex) when (kind == "read" && other != null)
        {
            await OtherFailed(lane, job, other, ex, closing);
        }
        catch (Exception ex)
        {
            lane.Minutes = lane.Failures = 0;
            if (kind == "close") FinishCloseUp(id, ex.Message);
            else if (kind == "test") await FinishTest(id, video.Id, key, ex.Message, closing);
            else
            {
                _store.Change(lib =>
                {
                    if (kind == "check") lib.Checks.Remove(id); else lib.Queue.Remove(id);
                    if (lib.Videos.FirstOrDefault(v => v.Id == id) is { } failed) failed.Error = ex.Message;
                });
                if (kind == "check") Looked(false);
            }
        }
    }

    // Google refused, or cannot be reached: what needs Gemini stops until asked again; the other AIs go on.
    private void Halt(string problem)
    {
        _problem = problem;
        _halted = true;
        var others = OtherReaders().Any(a => !Resting(a.Id));      // they may go on with the queue
        _store.Change(lib =>
        {
            lib.Checking = lib.ClosingUp = false;
            if (!others) lib.Running = false;
            if (lib.Tests.All(test => IsGemini(LaneOf(Job(test).Ai)))) lib.Testing = false;
        });
        Nudge();
        Changed?.Invoke();
    }

    private void Unhalt()
    {
        _problem = "";
        _halted = false;
    }

    // Waits for a limit, as long as this is still what its lane should do: a change in the lists of other AIs does not cut
    // the wait short.
    private async Task WaitFor(Lane lane, DateTime until, string why, CancellationToken closing)
    {
        lane.Until = until;
        lane.Message = why;
        Changed?.Invoke();
        var (job, retries) = (lane.Job, _retries);
        while (DateTime.Now < until && retries == _retries && !(_halted && IsGemini(job!.Lane)) && Asked().FirstOrDefault(a => a.Lane == job!.Lane) == job)
            await Nap(until - DateTime.Now, closing);
        lane.Until = null;
    }

    // Sleeps unless something changes.
    private async Task Nap(TimeSpan time, CancellationToken closing)
    {
        if (time <= TimeSpan.Zero) return;
        using var both = CancellationTokenSource.CreateLinkedTokenSource(_nap.Token, closing);
        try { await Task.Delay(time, both.Token); }
        catch (OperationCanceledException) { closing.ThrowIfCancellationRequested(); }
    }

    // How far the step of this lane is.
    private void Progress(string phase, double fraction)
    {
        if (_lane.Value is not { } lane) return;
        lane.Phase = phase;
        lane.Fraction = Math.Clamp(fraction, 0, 1);
        Changed?.Invoke();
    }

    // What two lanes may need at once (the copy of a recording, its upload, its frames) is made by one at a time: the next
    // finds it done.
    private async Task<IDisposable> Alone(string what, CancellationToken stop)
    {
        if (!_gates.TryGetValue(what, out var gate)) _gates[what] = gate = new SemaphoreSlim(1, 1);
        await gate.WaitAsync(stop);
        return new Release(gate);
    }

    private sealed class Release(SemaphoreSlim gate) : IDisposable
    {
        public void Dispose() => gate.Release();
    }
}
