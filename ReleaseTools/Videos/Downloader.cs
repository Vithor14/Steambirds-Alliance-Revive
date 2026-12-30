namespace SteambirdsReleaseTools.Videos;

// What the downloads are doing, for the screens: the video being downloaded (Part: "video", "audio" or "merge"), the ones
// you asked for that wait their turn, and why downloads stopped (Until null: until you start the queue or ask for one).
internal sealed record DownloadState(string? Video, string Part, double Fraction, bool Keep, List<string> Waiting, string? Paused, DateTime? Until);

// Downloads YouTube videos into data\downloads\: the ones the queue asks for, which your other AIs read and which are
// deleted once read (Reader.Queue.cs), and the ones you ask for, which stay. One at a time, as YouTube takes many at once
// for a bot; yours go before the queue's next one. Everything runs on the window's thread.
internal sealed class Downloader(VideoStore store, string dataFolder) : IDisposable
{
    private const double BytesPerHour = 1.3e9;      // of a video at 720p, about the most measured

    private sealed class Job(string id, bool keep)
    {
        public string Id => id;
        public bool Keep = keep;                    // you asked for it
        public bool Cancelled;                      // by you: what it got goes too
        public string Part = "video";
        public double Fraction;
        public readonly CancellationTokenSource Stop = new();
    }

    private readonly string _folder = Path.Combine(dataFolder, "downloads");
    private Job? _job;
    private readonly List<string> _asked = [];                  // yours, waiting
    private readonly HashSet<string> _declined = [];            // you cancelled or deleted it: the queue does not fetch it again
    private string? _paused;
    private DateTime? _until;
    private int _failures;                                      // of yt-dlp, in a row
    private CancellationTokenSource _wake = new();

    public event Action? Progress;                  // the running one is a bit further
    public event Action? Changed;                   // one started, ended or was asked for, or downloads go on again
    public event Action<string, string?>? Done;     // one you asked for: the video, and null or what went wrong

    public bool Possible => YtDlp.Available;
    public string? Fetching => _job?.Id;
    private string? Paused => _until is { } until && DateTime.Now >= until ? null : _paused;

    public DownloadState State => new(_job?.Id, _job?.Part ?? "", _job?.Fraction ?? 0, _job?.Keep ?? false, [.. _asked], Paused,
        Paused == null ? null : _until);

    public static bool Downloadable(VideoEntry video) => video.File == null && video.NoDownload.Length == 0 && YtDlp.IsId(video.Id);

    // A file in the program's folder, which it may delete; the ones you attach stay where they are.
    public bool Ours(string? file) => file != null
        && Path.GetFullPath(file).StartsWith(Path.GetFullPath(_folder) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    // For the queue: starts this one, unless another is running or downloads are stopped. True when it is the one running.
    public bool Want(string id)
    {
        if (_job != null) return _job.Id == id;
        if (Paused != null || _declined.Contains(id) || !Possible) return false;
        Start(id, keep: false);
        return true;
    }

    // The queue never fetches one you cancelled or deleted while the program is open.
    public bool Declined(string id) => _declined.Contains(id);

    // By you: the file is kept. One being downloaded or downloaded for the queue becomes yours.
    public void Ask(string id)
    {
        var video = store.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        if (video.File != null || !YtDlp.IsId(id)) throw new InvalidOperationException(Strings.T("Only a YouTube video can be downloaded."));
        if (!Possible)
            throw new InvalidOperationException(Strings.T("yt-dlp is not on this PC: install it (winget install yt-dlp.yt-dlp) and open the program again."));
        _declined.Remove(id);
        Resume();
        if (Reader.LocalFileOf(video) is { } file)
        {
            if (!Ours(file)) throw new InvalidOperationException(Strings.T("This video has a file already."));
            store.Update(id, v => v.AutoCopy = false);
        }
        else
        {
            store.Update(id, v => v.NoDownload = "");       // asking again is a new try
            if (_job?.Id == id) _job.Keep = true;
            else if (!_asked.Contains(id)) _asked.Add(id);
            Next();
        }
        Changed?.Invoke();
    }

    public void Cancel(string id)
    {
        _asked.Remove(id);
        if (_job?.Id == id)
        {
            _declined.Add(id);
            _job.Cancelled = true;
            _job.Stop.Cancel();
        }
        Changed?.Invoke();
    }

    // The queue stopped: what it was fetching stops, and goes on from where it was next time.
    public void StopAutomatic()
    {
        if (_job is { Keep: false } job) job.Stop.Cancel();
    }

    // You started the queue: what stopped is tried again, the videos you cancelled too.
    public void Restart()
    {
        _declined.Clear();
        Resume();
    }

    // Downloads stopped by a refusal or a failure go on.
    public void Resume()
    {
        _paused = null;
        _until = null;
        _failures = 0;
        _wake.Cancel();
        Next();
    }

    // The downloaded file of a video goes, and it is not fetched again by itself.
    public void Delete(string id)
    {
        _declined.Add(id);
        Cancel(id);
        if (store.Find(id) is { } video && Ours(video.Copy)) store.Update(id, v => { v.Copy = null; v.AutoCopy = false; });
        Remove(id);
    }

    // The files that were downloaded for the queue go once their video has left it (busy: the videos being read now), and
    // a download for the queue of a video no longer in it stops.
    public void Tidy(IReadOnlyCollection<string> busy)
    {
        var queue = store.Queue.ToHashSet();
        if (_job is { Keep: false, Id: var fetching } && !queue.Contains(fetching)) _job.Stop.Cancel();
        foreach (var video in store.Videos.Where(v => v.AutoCopy && !queue.Contains(v.Id) && !busy.Contains(v.Id) && v.Id != _job?.Id))
        {
            Remove(video.Id);
            if (YtDlp.Found(_folder, video.Id) == null) store.Update(video.Id, v => { v.Copy = null; v.AutoCopy = false; });
        }
    }

    // When the program opens, what no video of the list or of the queue needs goes: a video taken off the list, or a
    // download cut short more than a week ago.
    public void Sweep()
    {
        if (!Directory.Exists(_folder)) return;
        var videos = store.Videos.ToDictionary(v => v.Id);
        if (videos.Count == 0) return;      // a list that could not be read loses nothing
        var queue = store.Queue.ToHashSet();
        foreach (var file in Directory.EnumerateFiles(_folder))
        {
            var id = Path.GetFileName(file).Split('.')[0];
            var needed = videos.TryGetValue(id, out var video) && (queue.Contains(id)
                || (YtDlp.Partial(file) ? File.GetLastWriteTimeUtc(file) > DateTime.UtcNow.AddDays(-7)
                    : string.Equals(video.Copy, file, StringComparison.OrdinalIgnoreCase)));
            if (!needed) TryDelete(file);
        }
    }

    public void Dispose()
    {
        _asked.Clear();
        _job?.Stop.Cancel();
        _wake.Cancel();
    }

    private void Next()
    {
        while (_job == null && Paused == null && _asked.Count > 0)
        {
            var id = _asked[0];
            _asked.RemoveAt(0);
            if (store.Find(id) != null) Start(id, keep: true);
        }
    }

    private async void Start(string id, bool keep)
    {
        var job = _job = new Job(id, keep);
        try
        {
            await Task.Yield();     // the caller, which may be reading the queue, goes on first
            Changed?.Invoke();
            var file = YtDlp.Found(_folder, id) ?? await Get(job);
            if (store.Find(id) == null) Remove(id);
            else
            {
                store.Update(id, v => { v.Copy = file; v.AutoCopy = !job.Keep; v.Error = ""; });
                Reader.CleanQueueFolder(id);        // frames cut from another file
                _failures = 0;
                if (job.Keep) Done?.Invoke(id, null);
            }
        }
        catch (OperationCanceledException)
        {
            if (job.Cancelled) Remove(id);
        }
        catch (DownloadException ex) { Fault(job, ex.Fault, ex.Message); }
        catch (Exception ex) { Fault(job, DownloadFault.Tool, ex.Message); }
        finally
        {
            _job = null;
            job.Stop.Dispose();
            Next();
            Changed?.Invoke();
        }
    }

    private Task<string> Get(Job job)
    {
        CheckRoom(store.Find(job.Id)?.Duration ?? 0);
        return YtDlp.Download(job.Id, _folder, (fraction, part) =>
        {
            (job.Fraction, job.Part) = (fraction, part);
            Progress?.Invoke();
        }, job.Stop.Token);
    }

    // The video and its sound come apart and are then merged: about twice the file while that lasts.
    private void CheckRoom(int seconds)
    {
        var need = (seconds > 0 ? seconds / 3600.0 : 4) * BytesPerHour * 2 + 1e9;
        double free;
        try
        {
            Directory.CreateDirectory(_folder);
            free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_folder))!).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException) { return; }     // it cannot tell
        if (free < need)
            throw new DownloadException(DownloadFault.Disk, string.Format(Strings.T("There is not enough space on the disk: about {0} GB are needed."),
                Math.Ceiling(need / 1e9)));
    }

    private void Fault(Job job, DownloadFault fault, string message)
    {
        switch (fault)
        {
            case DownloadFault.Refused:
                Pause(string.Format(Strings.T("YouTube is refusing downloads for now: {0}"), message), DateTime.Now.AddHours(2));
                break;
            case DownloadFault.Network:
                Pause(string.Format(Strings.T("The download could not reach YouTube: {0}"), message), DateTime.Now.AddMinutes(5));
                break;
            case DownloadFault.Disk:
                Pause(message, null);
                break;
            default:
                // the video's own, or yt-dlp's: this one is not tried again by itself, and a yt-dlp that keeps failing stops all
                store.Update(job.Id, v => v.NoDownload = message);
                if (fault == DownloadFault.Tool && ++_failures >= 3)
                    Pause(string.Format(Strings.T("yt-dlp could not download: {0} Updating it may help (winget upgrade yt-dlp.yt-dlp)."), message), null);
                break;
        }
        if (job.Keep) Done?.Invoke(job.Id, message);
    }

    private async void Pause(string why, DateTime? until)
    {
        (_paused, _until) = (why, until);
        _wake.Cancel();
        if (until is not { } end) return;
        _wake = new CancellationTokenSource();
        try { await Task.Delay(end - DateTime.Now + TimeSpan.FromSeconds(1), _wake.Token); }
        catch (OperationCanceledException) { return; }
        (_paused, _until) = (null, null);
        Next();
        Changed?.Invoke();
    }

    // Every file of a video in the folder, the unfinished ones too.
    private void Remove(string id)
    {
        if (!YtDlp.IsId(id) || !Directory.Exists(_folder)) return;
        foreach (var file in Directory.EnumerateFiles(_folder, id + ".*")) TryDelete(file);
    }

    private static void TryDelete(string file)
    {
        try { File.Delete(file); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }     // in use: another time
    }
}
