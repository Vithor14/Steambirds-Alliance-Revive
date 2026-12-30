using SteambirdsReleaseTools.Ai;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The queue's AIs and the files you attach to videos. Your other AIs read videos from files (yours, or downloaded for them
// with yt-dlp, Downloader.cs); Gemini reads the rest from their links.
internal sealed partial class Bridge
{
    private static readonly string[] VideoTypes = [".mp4", ".mkv", ".webm", ".mov", ".avi", ".m4v", ".flv"];

    private readonly Dictionary<string, string> _attaching = [];    // a video's file waiting for your "attach anyway"
    private readonly Dictionary<string, string> _matched = [];      // the files proposed from a folder, by video

    // Your other AIs, as the video screens name them.
    private object OtherAis() => _testAis.All().Where(a => a.Kind is "claude" or "grok" or "api")
        .Select(a => new { a.Id, a.Name, a.Queue }).ToList();

    // Who can read the queue, with what each scored on your last ground truth and what you corrected in its readings: what
    // to choose it by.
    private object QueueAis()
    {
        var corrected = CorrectionTally();
        return new
        {
            ais = _testAis.All().Where(a => a.Kind is "gemini" or "claude" or "grok" or "api").Select(a => new
            {
                a.Id, a.Name, a.Kind, a.Queue, local = a.Kind == "api" && AiPreset.Find(a.Preset)?.Local == true,
                found = a.Kind is not ("claude" or "grok") || AgentCli.Find(a.Kind) != null,
                hasKey = a.Kind != "api" || Reader.KeyOf(a) is "" or "other" || _keys.Has(Reader.KeyOf(a)),
                truth = LastScore(a.Id),
                fix = corrected.GetValueOrDefault(a.Name),
            }).ToList(),
        };
    }

    // What you corrected in the videos you marked as checked, by AI (its name, as the readings keep it).
    private Dictionary<string, object> CorrectionTally() =>
        _videos.Videos.Where(v => v.Off == null).Select(v => SummaryOf(v, false)?.Fixed).OfType<Corrections>()
            .Where(c => c.Ai.Length > 0).GroupBy(c => c.Ai)
            .ToDictionary(g => g.Key, g => (object)new
            {
                videos = g.Count(), removed = g.Sum(c => c.Removed), added = g.Sum(c => c.Added), swapped = g.Sum(c => c.Swapped),
            });

    // The last whole reading of this AI against a ground truth; null when it never made one.
    private object? LastScore(string ai)
    {
        foreach (var trial in _trials.All().OrderByDescending(t => t.Added))
        {
            if (trial.TruthName.Length == 0 || _trials.LoadRun(trial.Id, ai) is not { Finished: not null } reading
                || TruthFile.Read(_trials.TruthPath(trial.Id)) is not { } truth) continue;
            try
            {
                var view = Analysis.Build(reading, new VideoEntry { Id = "trial-" + trial.Id, Duration = (int)Math.Ceiling(trial.Duration) },
                    _units, _barks, out _);
                var score = Score.Of(trial, truth, Camera, _units, view, reading.PictureLate);
                if (score.Must > 0) return new { found = score.Found, must = score.Must, title = trial.Title };
            }
            catch (InvalidOperationException) { return null; }     // no game data on this PC: nothing is scored
        }
        return null;
    }

    private object SetQueueAi(string id, bool on)
    {
        _testAis.SetQueue(id, on);
        if (!on) ReleaseVideos(id);
        _reader.Retry();
        return QueueAis();
    }

    // The videos tied to an AI that no longer reads the queue go back to anyone.
    private void ReleaseVideos(string ai) => _videos.Change(lib =>
    {
        foreach (var video in lib.Videos)
        {
            if (video.Ai == ai) video.Ai = "";
            if (video.ReadBy == ai) video.ReadBy = "";
        }
    });

    // --- the files you attach ----------------------------------------------------------------------------------

    // A downloaded file lasts what the video does; a few seconds more or less are the download's own.
    private static bool SameLength(double file, int video) => Math.Abs(file - video) <= Math.Max(4, video * 0.002);

    private VideoEntry Attachable(string id)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        if (video.File != null) throw new InvalidOperationException(Strings.T("This video is a file already."));
        CheckNotRead(id);
        return video;
    }

    private void CheckNotRead(string id)
    {
        if (_reader.State.Jobs.Any(j => j.Kind is "read" or "check" && j.Id == id))
            throw new InvalidOperationException(Strings.T("This video is being read right now."));
    }

    private async Task<object> AttachFile(string id)
    {
        var video = Attachable(id);
        var file = (string)await Later(() =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = string.Format(Strings.T("The file of \"{0}\""), video.Title),
                Filter = Strings.T("Videos") + "|" + string.Join(';', VideoTypes.Select(t => "*" + t)) + "|" + Strings.T("All files") + "|*.*",
            };
            return dialog.ShowDialog(_form) == DialogResult.OK ? dialog.FileName : "";
        });
        if (file.Length == 0) return new { attached = false };
        var seconds = (await Ffmpeg.Probe(file)).Seconds;
        video = Attachable(id);
        if (video.Duration > 0 && !SameLength(seconds, video.Duration))
        {
            _attaching[id] = file;
            return new { attached = false, other = new { name = Path.GetFileName(file), seconds, duration = video.Duration } };
        }
        Attach(id, file, seconds);
        return new { attached = true };
    }

    private object AttachAnyway(string id)
    {
        Attachable(id);
        if (!_attaching.Remove(id, out var file) || !System.IO.File.Exists(file))
            throw new InvalidOperationException(Strings.T("Choose the file again."));
        Attach(id, file, 0);
        return new { attached = true };
    }

    private void Attach(string id, string file, double seconds)
    {
        if (seconds > 0) SetDuration(id, (int)Math.Ceiling(seconds));      // when nobody knew it
        var before = _videos.Find(id)?.Copy;
        _downloader.Cancel(id);
        _videos.Update(id, v => { v.Copy = file; v.AutoCopy = false; v.Error = ""; });
        if (_downloader.Ours(before) && !_downloader.Ours(file)) _downloader.Delete(id);      // the download it replaces
        Reader.CleanQueueFolder(id);        // frames cut from another file
        _reader.Retry();
    }

    private object Detach(string id)
    {
        CheckNotRead(id);
        var copy = _videos.Find(id)?.Copy;
        _videos.Update(id, v =>
        {
            v.Copy = null;
            v.AutoCopy = false;
            if (v.Ai.Length > 0 && !ModelLimits.Models.Contains(v.Ai)) v.Ai = "";
            if (v.ReadBy.Length > 0 && !ModelLimits.Models.Contains(v.ReadBy)) v.ReadBy = "";
        });
        if (_downloader.Ours(copy)) _downloader.Delete(id);       // one you attached stays on your disk
        Reader.CleanQueueFolder(id);
        _reader.Retry();
        return QueueData();
    }

    // The files of a folder that are videos of the list: by the video's id in the name, else by its title and length.
    private async Task<object> MatchFolder()
    {
        var folder = (string)await Later(() =>
        {
            using var dialog = new FolderBrowserDialog { Description = Strings.T("The folder with the files you downloaded"), UseDescriptionForTitle = true };
            return dialog.ShowDialog(_form) == DialogResult.OK ? dialog.SelectedPath : "";
        });
        _matched.Clear();
        if (folder.Length == 0) return new { chosen = false };
        if (!Ffmpeg.Available) throw new InvalidOperationException(Strings.T("ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again."));

        var videos = _videos.Videos.Where(v => v.File == null && v.Off == null && Reader.LocalFileOf(v) == null).ToList();
        var files = Directory.EnumerateFiles(folder, "*", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true })
            .Where(f => VideoTypes.Contains(Path.GetExtension(f).ToLowerInvariant())).Take(500).ToList();
        var lengths = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        async Task<double> Length(string file)
        {
            if (lengths.TryGetValue(file, out var known)) return known;
            try { return lengths[file] = (await Ffmpeg.Probe(file)).Seconds; }
            catch (InvalidOperationException) { return lengths[file] = 0; }      // not a video after all
        }

        var found = new List<object>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // the ids first, so a title that fits two videos never takes the file another is named for
        foreach (var byId in new[] { true, false })
            foreach (var video in videos.Where(v => !_matched.ContainsKey(v.Id)))
                foreach (var file in files.Where(f => !used.Contains(f)))
                {
                    var name = Path.GetFileNameWithoutExtension(file);
                    if (byId ? !name.Contains(video.Id, StringComparison.Ordinal) : video.Duration <= 0 || !SameTitle(name, video.Title)) continue;
                    var seconds = await Length(file);
                    var fits = video.Duration <= 0 || SameLength(seconds, video.Duration);
                    if (seconds <= 0 || !byId && !fits) continue;
                    _matched[video.Id] = file;
                    used.Add(file);
                    found.Add(new { id = video.Id, title = video.Title, name = Path.GetFileName(file), seconds, duration = video.Duration, byId, fits });
                    break;
                }
        return new { chosen = true, folder, files = files.Count, waiting = videos.Count, found };
    }

    // The same words, whatever the punctuation, the case and what a downloader adds around the title.
    private static bool SameTitle(string name, string title)
    {
        static string Plain(string text) => new(text.Normalize(System.Text.NormalizationForm.FormD).ToLowerInvariant()
            .Where(char.IsLetterOrDigit).ToArray());
        var (a, b) = (Plain(name), Plain(title));
        return a.Length >= 8 && b.Length >= 8 && (a.Contains(b, StringComparison.Ordinal) || b.Contains(a, StringComparison.Ordinal));
    }

    private object AttachMatched(List<string> ids)
    {
        var done = 0;
        foreach (var id in ids)
        {
            if (!_matched.TryGetValue(id, out var file) || !System.IO.File.Exists(file) || _videos.Find(id) is not { File: null }) continue;
            Attach(id, file, 0);
            done++;
        }
        _matched.Clear();
        return new { attached = done };
    }
}
