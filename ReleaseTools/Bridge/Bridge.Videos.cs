using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using SteambirdsReleaseTools.Ai;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The video screens: the list, the queue, a reading and your corrections, the units, the keys.
internal sealed partial class Bridge
{
    private VideoStore _videos = null!;
    private UnitCatalog _units = null!;
    private Places _places = null!;
    private KeyStore _keys = null!;
    private Gemini _gemini = null!;
    private YouTube _youtube = null!;
    private Reader _reader = null!;
    private Downloader _downloader = null!;
    private DateTime _downloadShown;
    private VideoImport _import = null!;
    private Backgrounds _backgrounds = null!;
    private Barks _barks = null!;
    private readonly Dictionary<(string Id, bool Reference), (DateTime Stamp, Summary Data)> _summaries = [];
    // A file of yours plays under the first address; its length is read under the second one, so that neither moves the other.
    private const string FileHost = "files.releasetools.example", ProbeHost = "probe.releasetools.example";
    private LocalMedia _media = null!;

    // Videos added with "read on their own" on, still waiting for their length.
    private readonly HashSet<string> _toRead = [];

    private sealed record Seen(string Video, double Best, int Max, int Named, List<ViewRun> Runs);

    private sealed record Summary(
        List<object> Scenes, List<string> Units, List<string> Places, int Need, string Source, bool Checked, bool Complete,
        double Fight, double Skip, List<(string Unit, Seen Where)> Seen, string Version, int Step, ReadingUsage Usage, bool Left,
        Corrections? Fixed);

    private void StartVideos()
    {
        _media = new LocalMedia(_web, FileHost, ProbeHost);
        var game = new GameUnits(_paths);
        game.Refresh();
        _videos = new VideoStore(_paths.Data);
        _units = new UnitCatalog(_paths, game);
        _places = new Places(_paths);
        if (game.Config.TryGetValue("Texts/en-US/lore", out var lore))
            _places.AddGameNames(lore.Pairs.Where(p => p.Key.StartsWith("territory_tile_", StringComparison.Ordinal) && p.Key.EndsWith("_name", StringComparison.Ordinal))
                .ToDictionary(p => p.Key["territory_tile_".Length..^"_name".Length], p => p.Value.AsString(""), StringComparer.OrdinalIgnoreCase));
        _keys = new KeyStore(_paths.Data);
        _gemini = new Gemini();
        _youtube = new YouTube();
        _import = new VideoImport(_videos, _places, _units);
        _backgrounds = new Backgrounds(_paths, game);
        _barks = new Barks(game, _units);
        _gameData = game;
        _trials = new TrialStore(_paths.Data);
        // Signposts to enemies off the screen are no enemies (Signposts.cs).
        _videos.TidyReading = _trials.TidyReading = reading => Signposts.Drop(reading, _units);
        _testAis = new TestAiStore(_paths.Data);
        var sheets = new PhotoSheets(_paths, _units, _places);
        _pack = new ClaudePack(_trials, sheets, _places, _units);
        _downloader = new Downloader(_videos, _paths.Data);
        _reader = new Reader(_videos, _units, _places, sheets, _backgrounds, _keys, _gemini, _trials, _testAis, _downloader);
        _downloader.Progress += () =>
        {
            if (DateTime.Now - _downloadShown < TimeSpan.FromMilliseconds(500)) return;
            _downloadShown = DateTime.Now;
            Event("download", _downloader.State);
        };
        _downloader.Done += (id, problem) => Event("downloaded", new { id, title = _videos.Find(id)?.Title ?? id, problem });
        _reader.Changed += () => Event("queue", QueueData());
        _reader.Finished += id => Event("readingDone", new { id, title = _videos.Find(id)?.Title ?? id });
        _reader.LeftOut += id => Event("leftOut", new { id, title = _videos.Find(id)?.Title ?? id });
        _reader.ChecksDone += (looked, left) => Event("checksDone", new { looked, left });
        _reader.TestDone += (trial, ai, problem) => Event("testDone", new { id = trial, ai, name = _testAis.Find(ai)?.Name ?? ai, problem, title = _trials.Load(trial)?.Title ?? trial });
        StartCloseUps();
        StartShared();
        _downloader.Sweep();
        // The queue, the looks for cuts, the close looks and the tests go on where they stopped.
        if (_videos.Running || _videos.Checking || _videos.Testing || _videos.ClosingUp) _reader.Wake();
    }

    private void StopVideos()
    {
        foreach (var sync in _syncs.Values) sync.Stop.Cancel();
        _outline?.Stop.Cancel();
        _reader.Dispose();
        _downloader.Dispose();
        StopShared();
        _gemini.Dispose();
        _youtube.Dispose();
    }

    private async Task<object?> Videos(string command, JsonElement args)
    {
        switch (command)
        {
            case "videoData": return VideoData();
            case "sharedGet": return await GetShared();
            case "unitData": return UnitData();
            case "queueData": return QueueData();
            case "videoAdd": return await AddLinks(args);
            case "videoSearch": return await Search(Text(args, "q"));
            case "videoAddFound": return AddFound(args);
            case "videoAddFile": return await AddFiles();
            case "videoImport": return await Later(Import);
            case "videoDuration": return SetDuration(Text(args, "id"), (int)Math.Round(Num(args, "seconds")));
            case "videoOut": return Leave(Strs(args, "ids"), VideoEntry.ByYou);
            case "videoBack": return Leave(Strs(args, "ids"), null);
            case "videoReread": return ReadAgain(Text(args, "id"));
            case "videoStep": return SetStep(Text(args, "id"), (int)Num(args, "step"));
            case "videoConfig": return SaveConfig(args);
            case "queueAdd": return Enqueue(Strs(args, "ids"));
            case "queueRemove": return Dequeue(Strs(args, "ids"));
            case "queueMove": return Move(Text(args, "id"), (int)Num(args, "delta"));
            case "videoAi": return SetAi(Text(args, "id"), Text(args, "ai"));
            case "videoAttach": return await AttachFile(Text(args, "id"));
            case "videoAttachAnyway": return AttachAnyway(Text(args, "id"));
            case "videoAttachFolder": return await MatchFolder();
            case "videoAttachFound": return AttachMatched(Strs(args, "ids"));
            case "videoDetach": return Detach(Text(args, "id"));
            case "videoDownload": _downloader.Ask(Text(args, "id")); return QueueData();
            case "videoDownloadStop": _downloader.Cancel(Text(args, "id")); return QueueData();
            case "videoOriginal": _videos.Update(Text(args, "id"), v => v.Original = Flag(args, "on")); return QueueData();
            case "queueAis": return QueueAis();
            case "queueAiSet": return SetQueueAi(Text(args, "id"), Flag(args, "on"));
            case "queueStart":
                // Nothing is recognised without the units of the game: said before anything is spent on a look.
                if (_units.All.Count == 0) throw new InvalidOperationException(Strings.T(_units.Problem.Length > 0 ? _units.Problem : "There are no unit pictures on this PC yet."));
                _reader.Start(); return QueueData();
            case "queuePause": _reader.Pause(); return QueueData();
            case "checkAdd": return AddChecks(Strs(args, "ids"));
            case "checkCancel": _reader.CancelChecks(); return QueueData();
            case "checkResume": _reader.Check([]); return QueueData();
            case "readingGet": return ReadingData(Text(args, "id"));
            case "readingEdit": return Edit(Text(args, "id"), args);
            case "readingUndo": return Undo(Text(args, "id"), (int)Num(args, "batch"));
            case "videoOpen": return OpenVideo(Text(args, "id"));
            case "videoUrl": return _videos.Find(Text(args, "id"))?.File is { } path ? MapFile(path, ProbeHost) : null;
            case "keys": return KeyStatus();
            case "keySet": return SetKey(Text(args, "name"), Text(args, "key"));
            case "keyTest": return await TestKey(Text(args, "name"));
            case "closePlan" or "closeStart" or "closeCancel" or "closeDelete" or "closeRestore" or "closeReport" or "packInfo" or "packMake":
                return await CloseUps(command, args);
            case "outlineInfo" or "outlineBuild" or "outlineCancel" or "outlineOpen" or "outlinePath":
                return await Outline(command, args);
            default: return await Trials(command, args);
        }
    }

    // A file window must not open inside the web view's own message: it runs right after it.
    private Task<object> Later(Func<object> work)
    {
        var done = new TaskCompletionSource<object>();
        _form.BeginInvoke(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception ex) { done.SetException(ex); }
        });
        return done.Task;
    }

    // --- the list ---------------------------------------------------------------------------------------

    private object VideoData()
    {
        var queue = _videos.Queue;
        var checks = _videos.Checks.ToHashSet();
        var state = _reader.State;
        var seen = new Dictionary<string, List<Seen>>(StringComparer.OrdinalIgnoreCase);
        var list = new List<object>();
        foreach (var video in _videos.Videos)
        {
            var ai = SummaryOf(video, false);
            var hand = SummaryOf(video, true);
            var summary = ai ?? hand;
            var status = video.Off != null ? "fora"
                : queue.Contains(video.Id) ? state.Running && state.Jobs.Any(j => j.Kind == "read" && j.Id == video.Id) ? "lendo" : "fila"
                : ai != null ? ai.Checked ? "conferido" : ai.Complete ? "lido" : "triado"
                : hand != null ? hand.Checked ? "conferido" : "lido"
                : "ler";
            // What a video left out shows is not counted: nothing is decided from it.
            if (summary != null && video.Off == null)
                foreach (var (unit, where) in summary.Seen)
                {
                    if (!seen.TryGetValue(unit, out var places)) seen[unit] = places = [];
                    places.Add(where);
                }
            list.Add(new
            {
                video.Step, video.Ai, video.ReadBy,
                copy = video.Copy == null ? null : Path.GetFileName(video.Copy), copyGone = video.Copy != null && !System.IO.File.Exists(video.Copy),
                ours = _downloader.Ours(video.Copy), auto = video.AutoCopy, fetch = Downloader.Downloadable(video), video.NoDownload,
                video.Original,
                video.Id, video.Title, video.Channel, video.Duration, video.Views, video.AgeText, video.AgeYears, video.Added, video.Published,
                file = video.File != null, video.Off, top = video.Top, video.Revive, video.Boss, video.Error,
                video.Cuts, video.Keep, checking = checks.Contains(video.Id),
                st = status, reading = summary == null ? null : new
                {
                    summary.Scenes, summary.Units, summary.Places, summary.Need, summary.Source, summary.Checked, summary.Complete,
                    summary.Fight, summary.Skip, summary.Version, summary.Step, summary.Usage, summary.Left, hand = hand != null,
                },
            });
        }
        var closeUps = _closeUps.All().Select(JobState).ToList();
        return new { videos = list, seen, queue, state, testTitles = TestTitles(state), config = _videos.Config, places = PlaceData(), measured = _videos.Measured, closeUps,
            ais = OtherAis(), download = _downloader.State, ytdlp = _downloader.Possible };
    }

    private object QueueData()
    {
        var state = _reader.State;
        return new { queue = _videos.Queue, state, testTitles = TestTitles(state), config = _videos.Config, ais = OtherAis(),
            download = _downloader.State, ytdlp = _downloader.Possible };
    }

    private Summary? SummaryOf(VideoEntry video, bool reference)
    {
        if (!_videos.HasReading(video.Id, reference)) return null;
        var stamp = _videos.ReadingStamp(video.Id, reference);
        if (_summaries.TryGetValue((video.Id, reference), out var kept) && kept.Stamp == stamp) return kept.Data;
        var reading = _videos.LoadReading(video.Id, reference);
        if (reading == null) return null;
        var config = _videos.Config;
        var view = Analysis.Build(reading, video, _units, _barks, out _, config);
        // Stretches left when the reading ended and no longer skipped: a zone read again, or a kind of scene.
        var left = !reference && reading.Finished != null && Reader.Pending(reading, video.Duration, config).Count > 0;
        var data = new Summary(
            view.Scenes.Select(s => (object)new
            {
                s.S, s.Pl, s.A, s.B, s.Off,
                u = view.Frames.Where(f => f.T >= s.A && f.T < s.B).SelectMany(f => f.G.Select(g => g.I)).GroupBy(i => i, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(g => g.Count()).Select(g => g.Key).Take(4).ToList(),
            }).ToList(),
            view.Species.Select(s => s.I).ToList(),
            view.Frames.Where(f => f.S == "luta" && f.Pl.Length > 0).Select(f => f.Pl).GroupBy(p => p).OrderByDescending(g => g.Count()).Select(g => g.Key).ToList(),
            view.Need.Count, view.Source, view.Checked, view.Complete, view.Fight, view.Skip,
            view.Species.Select(s => (s.I, new Seen(video.Id, s.Best, s.Max, s.Named, s.Run))).ToList(), view.GameVersion, view.Step, view.Usage, left,
            reference ? null : Corrections.Of(reading));
        _summaries[(video.Id, reference)] = (stamp, data);
        return data;
    }

    private IEnumerable<object> PlaceData() =>
        _places.All.Select(p => (object)new { key = p.Key, name = p.Name, color = p.Color, kind = p.Kind, bg = _backgrounds.Url(p), map = _places.HasMap(p) });

    private object UnitData()
    {
        var units = _units.All.OrderBy(u => u.Label, StringComparer.OrdinalIgnoreCase).Select(u => (object)new
        {
            id = u.Id, n = u.Name, k = u.Kind, p = u.Places, art = u.Art, pic = _units.PictureUrl(u.Art), half = u.Size, tier = u.Tier,
            hp = u.Health, min = u.MinSpeed, max = u.MaxSpeed, guns = u.Guns, ai = u.Ai, aiFile = u.AiFile, with = u.With,
        }).ToList();
        return new { units, problem = _units.Problem };
    }

    // --- adding videos ----------------------------------------------------------------------------------

    private async Task<object> AddLinks(JsonElement args)
    {
        var texts = Strs(args, "links");
        var ids = texts.Select(YouTube.Id).Where(i => i != null).Select(i => i!).Distinct().ToList();
        var bad = texts.Count(t => YouTube.Id(t) == null);
        var known = _videos.Videos.Select(v => v.Id).ToHashSet();
        var fresh = ids.Where(i => !known.Contains(i)).ToList();

        var found = new Dictionary<string, FoundVideo>();
        var key = _keys.Get("youtube");
        var problem = "";
        if (key.Length > 0 && fresh.Count > 0)
        {
            try { foreach (var v in await _youtube.Details(fresh, key)) found[v.Id] = v; }
            catch (Exception ex) when (ex is InvalidOperationException or HttpRequestException or TaskCanceledException) { problem = ex.Message; }
        }
        var entries = new List<VideoEntry>();
        foreach (var id in fresh)
        {
            var entry = new VideoEntry { Id = id, Title = id, Added = DateTime.Now };
            if (found.TryGetValue(id, out var v)) Fill(entry, v);
            else if (await _youtube.Card(id) is { } card) { entry.Title = card.Title; entry.Channel = card.Channel; }
            entry.Top = _import.Guess(entry.Title);
            entries.Add(entry);
        }
        _videos.Change(lib => lib.Videos.InsertRange(0, entries.Where(e => lib.Videos.All(v => v.Id != e.Id))));
        AutoRead(entries.Select(e => e.Id));
        return new { added = entries.Select(e => e.Id), old = ids.Count - fresh.Count, bad, problem };
    }

    private static void Fill(VideoEntry entry, FoundVideo v)
    {
        entry.Title = v.Title;
        entry.Channel = v.Channel;
        entry.Duration = v.Duration;
        entry.Views = v.Views;
        entry.Published = v.Published;
        if (v.Published is { } date) entry.AgeYears = Math.Max(0, (DateTime.UtcNow - date).TotalDays / 365.25);
    }

    private async Task<object> Search(string query)
    {
        var key = _keys.Get("youtube");
        if (key.Length == 0) return new { noKey = true, results = Array.Empty<object>(), today = 0 };
        var found = await _youtube.Search(query, key);
        _videos.AddQuota(Reader.QuotaDayNow(), day => day.Searches++);
        var known = _videos.Videos.Select(v => v.Id).ToHashSet();
        return new
        {
            noKey = false,
            results = found.Select(v => new { v.Id, v.Title, v.Channel, v.Duration, v.Views, v.Published, inList = known.Contains(v.Id) }),
            today = _videos.Quota(Reader.QuotaDayNow()).Searches,
        };
    }

    private object AddFound(JsonElement args)
    {
        var items = args.GetProperty("items").Deserialize<List<FoundVideo>>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [];
        var entries = items.Where(v => YouTube.Id(v.Id) == v.Id).Select(v =>
        {
            var entry = new VideoEntry { Id = v.Id, Added = DateTime.Now };
            Fill(entry, v);
            entry.Top = _import.Guess(entry.Title);
            return entry;
        }).ToList();
        _videos.Change(lib => lib.Videos.InsertRange(0, entries.Where(e => lib.Videos.All(v => v.Id != e.Id))));
        AutoRead(entries.Select(e => e.Id));
        return new { added = entries.Select(e => e.Id) };
    }

    private async Task<object> AddFiles()
    {
        var files = (string[])await Later(() =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = Strings.T("Video files"),
                Filter = Strings.T("Videos") + "|*.mp4;*.mkv;*.webm;*.mov;*.avi;*.m4v;*.flv|" + Strings.T("All files") + "|*.*",
                Multiselect = true,
            };
            return dialog.ShowDialog(_form) == DialogResult.OK ? dialog.FileNames : Array.Empty<string>();
        });
        var entries = new List<VideoEntry>();
        foreach (var file in files)
        {
            var info = new FileInfo(file);
            var id = "file-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(file.ToLowerInvariant() + info.Length)))[..12].ToLowerInvariant();
            var playable = await Playable(file, id);
            entries.Add(new VideoEntry
            {
                Id = id, Title = Path.GetFileNameWithoutExtension(file), Channel = Strings.T("Your file"), File = playable,
                Duration = MediaSeconds(playable), Added = DateTime.Now, Published = info.LastWriteTimeUtc,
                Top = _import.Guess(Path.GetFileNameWithoutExtension(file)),
            });
        }
        _videos.Change(lib => lib.Videos.InsertRange(0, entries.Where(e => lib.Videos.All(v => v.Id != e.Id))));
        AutoRead(entries.Select(e => e.Id));
        return new { added = entries.Select(e => e.Id) };
    }

    // The page plays mp4 and webm, and Google takes them: another recording (the mkv or flv of OBS, an avi) is copied into an
    // mp4 with the same picture and sound, once, and that copy is the video.
    private async Task<string> Playable(string file, string id)
    {
        if (Path.GetExtension(file).ToLowerInvariant() is ".mp4" or ".m4v" or ".webm" or ".mov") return file;
        var copy = Path.Combine(_paths.Data, "videos", "files", id + ".mp4");
        if (!File.Exists(copy)) await Ffmpeg.Remux(file, copy);
        return copy;
    }

    // The length Windows reads from the file, 0 when it cannot.
    private static int MediaSeconds(string file)
    {
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type == null) return 0;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic folder = shell.NameSpace(Path.GetDirectoryName(file));
            dynamic item = folder.ParseName(Path.GetFileName(file));
            object? ticks = item.ExtendedProperty("System.Media.Duration");
            return ticks == null ? 0 : (int)(Convert.ToInt64(ticks) / 10_000_000);
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException or InvalidCastException or OverflowException)
        {
            return 0;
        }
    }

    private object Import()
    {
        using var dialog = new OpenFileDialog
        {
            Title = Strings.T("Import a list of videos or a reading"),
            Filter = "JSON|*.json|" + Strings.T("All files") + "|*.*",
            Multiselect = true,
        };
        if (dialog.ShowDialog(_form) != DialogResult.OK) return new { videos = 0, readings = 0, problems = Array.Empty<string>() };
        var result = _import.Files(dialog.FileNames);
        return new { result.Videos, result.Readings, result.Problems };
    }

    private bool SetDuration(string id, int seconds)
    {
        if (seconds <= 0 || _videos.Find(id) is not { Duration: 0 }) return false;
        _videos.Update(id, v => v.Duration = seconds);
        if (_toRead.Remove(id)) ReadOnItsOwn([id]);
        return true;
    }

    private object Leave(List<string> ids, string? why)
    {
        _videos.Change(lib =>
        {
            foreach (var video in lib.Videos.Where(v => ids.Contains(v.Id)))
            {
                // Brought back after the program left it out for its cuts: it is not left out for them again.
                if (why == null && video.Off == VideoEntry.Edited) video.Keep = true;
                video.Off = why;
                if (why == null) continue;
                lib.Queue.Remove(video.Id);
                lib.Checks.Remove(video.Id);
            }
        });
        _reader.Wake();
        return QueueData();
    }

    // Looks for cuts without reading: the videos nobody looked at yet (one asked for by itself is looked at again).
    private object AddChecks(List<string> ids)
    {
        var added = _videos.Videos.Where(v => ids.Contains(v.Id) && v.Off == null && v.Duration > 0 && (v.Cuts == null || ids.Count == 1))
            .Select(v => v.Id).ToList();
        if (added.Count > 0) _reader.Check(added);
        return new { added };
    }

    // --- the queue --------------------------------------------------------------------------------------

    private object Enqueue(List<string> ids)
    {
        var added = new List<string>();
        _videos.Change(lib =>
        {
            foreach (var id in ids)
            {
                var video = lib.Videos.FirstOrDefault(v => v.Id == id);
                if (video == null || video.Off != null || lib.Queue.Contains(id)) continue;
                if (_videos.HasReading(id, false) && _videos.LoadReading(id, false) is { } reading
                    && reading.Finished != null && Reader.Pending(reading, video.Duration, _videos.Config).Count == 0) continue;
                video.Error = "";
                lib.Queue.Add(id);
                added.Add(id);
            }
        });
        _reader.Wake();
        return new { added, queue = _videos.Queue };
    }

    // The AI that reads a video of the queue: a Gemini model, one of yours (with the video's file, or downloading it), or ""
    // for the program to choose (one begun stays with its AI).
    private object SetAi(string id, string ai)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        if (ai.Length > 0 && !ModelLimits.Models.Contains(ai))
        {
            if (_testAis.Find(ai) is not { Queue: true }) throw new InvalidOperationException(Strings.T("This AI is not switched on for the queue."));
            if (Reader.LocalFileOf(video) == null && !(_videos.Config.AutoDownload && _downloader.Possible && Downloader.Downloadable(video)))
                throw new InvalidOperationException(Strings.T("Attach the video's file first: only Gemini opens a YouTube link."));
        }
        // one only assigned, with nothing read yet, is free again when you stop choosing for it
        _videos.Update(id, v => (v.Ai, v.ReadBy) = (ai, ai.Length == 0 && !_videos.HasReading(id, false) ? "" : v.ReadBy));
        _reader.Retry();
        return QueueData();
    }

    private void AutoRead(IEnumerable<string> ids)
    {
        if (!_videos.Config.AutoRead) return;
        var added = ids.ToList();
        // The ones whose length nobody knows yet go when the page tells it.
        foreach (var id in added.Where(i => _videos.Find(i) is { Duration: 0 })) _toRead.Add(id);
        ReadOnItsOwn(added.Where(i => !_toRead.Contains(i)).ToList());
    }

    private void ReadOnItsOwn(List<string> ids)
    {
        if (ids.Count == 0) return;
        var idle = _videos.Queue.Count == 0;
        Enqueue(ids);
        // It starts by itself, unless that would spend money without showing the cost, or you paused the queue.
        var config = _videos.Config;
        if (idle && (config.Plan == "free" || !config.AskPaid)) _reader.Start();
    }

    private object Dequeue(List<string> ids)
    {
        _videos.Change(lib => lib.Queue.RemoveAll(ids.Contains));
        _reader.Wake();
        return QueueData();
    }

    private object Move(string id, int delta)
    {
        _videos.Change(lib =>
        {
            var at = lib.Queue.IndexOf(id);
            if (at < 0) return;
            lib.Queue.RemoveAt(at);
            lib.Queue.Insert(Math.Clamp(at + delta, 0, lib.Queue.Count), id);
        });
        _reader.Wake();
        return QueueData();
    }

    private object ReadAgain(string id)
    {
        var state = _reader.State;
        if (state.Jobs.Any(j => j.Kind is "read" or "check" && j.Id == id)) throw new InvalidOperationException(Strings.T("This video is being read right now."));
        _videos.DeleteReading(id);
        _summaries.Remove((id, false));
        return Enqueue([id]);
    }

    // The interval between frames of one video's fights (0 = as the general setting), for its next reading.
    private object SetStep(string id, int step)
    {
        _videos.Change(lib =>
        {
            if (lib.Videos.FirstOrDefault(v => v.Id == id) is { } video) video.Step = step <= 0 ? 0 : Math.Min(step, 30);
        });
        return QueueData();
    }

    private object SaveConfig(JsonElement args)
    {
        var config = args.GetProperty("config").Deserialize<VideoConfig>(new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                     ?? throw new InvalidOperationException("No settings.");
        var shown = SkipSettings(_videos.Config);
        _videos.SaveConfig(config);
        if (!_videos.Config.AutoDownload) _downloader.StopAutomatic();
        // What is skipped changes how the readings are summed up.
        if (SkipSettings(_videos.Config) != shown) _summaries.Clear();
        _reader.Retry();
        return _videos.Config;
    }

    private static string SkipSettings(VideoConfig c) => $"{c.SkipNexus} {c.SkipMenu} {c.SkipLoading} {c.SkipOutside} {string.Join(',', c.SkipPlaces)}";

    // --- one reading ------------------------------------------------------------------------------------

    private object ReadingData(string id)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        var (reading, reference) = _videos.ViewReading(id);
        if (reading == null) return new { video = VideoHead(video), view = (ViewReading?)null };
        var view = Analysis.Build(reading, video, _units, _barks, out var numbered, _videos.Config);
        if (numbered) _videos.ChangeReading(id, reference, kept => { kept.Numbers = reading.Numbers; return kept; });
        // With a reading by hand next to the AI's: the score of the AI's own answer, and what the hand one has at each moment.
        object? compare = null, truth = null;
        if (!reference && _videos.LoadReading(id, true) is { } hand && _videos.LoadReading(id, false) is { } own)
        {
            own.Edits = [];
            var handView = Analysis.Build(hand, video, _units, _barks, out _);
            compare = Comparison.Of(Analysis.Build(own, video, _units, _barks, out _), handView);
            truth = handView.Frames.Where(f => !f.Nr).Select(f => new { f.T, f.S, u = f.G.Select(g => g.I).ToList() }).ToList();
        }
        return new { video = VideoHead(video), view, compare, truth, file = video.File != null ? MapFile(video.File) : null };
    }

    // A video file of yours plays in the page from where it is, under an address only this program knows.
    private string? MapFile(string file, string host = FileHost) => _media.Url(file, host);

    private bool OpenVideo(string id)
    {
        if (_videos.Find(id) is not { } video || Reader.LocalFileOf(video) is not { } file)
            throw new InvalidOperationException(Strings.T("The video file is no longer there."));
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(file) { UseShellExecute = true });
        return true;
    }

    private static object VideoHead(VideoEntry v) => new
    {
        v.Id, v.Title, v.Channel, v.Duration, v.AgeText, v.Views, file = v.File != null, copy = v.Copy != null, v.Top, v.Revive,
    };

    // One correction: swap, remove, add, ok, answer, scene (read this stretch after all) or close (checked), and swapOne and
    // removeOne, which change only the plane at one point of one frame.
    private object Edit(string id, JsonElement args)
    {
        var video = _videos.Find(id) ?? throw new InvalidOperationException(Strings.T("This video is not on the list."));
        var (current, reference) = _videos.ViewReading(id);
        if (current == null) throw new InvalidOperationException(Strings.T("This video has no reading."));
        var view = Analysis.Build(current, video, _units, _barks, out _, _videos.Config);
        var op = Text(args, "op");
        var requeue = false;

        var batch = _videos.ChangeReading(id, reference, reading =>
        {
            var first = reading.NextEdit;
            void Add(ReadingEdit edit)
            {
                edit.Id = reading.NextEdit++;
                edit.Batch = first;
                edit.At = DateTime.Now;
                reading.Edits.Add(edit);
            }
            void Swap(string from, string to, List<double>? times)
            {
                if (from == to) return;
                if (!reading.Numbers.ContainsKey(to) && reading.Numbers.TryGetValue(from, out var look) && times == null)
                    reading.Numbers[to] = new SpeciesLook { No = look.No, Col = look.Col };
                Add(new ReadingEdit { Op = "swap", I = from, To = to, Times = times });
            }

            switch (op)
            {
                case "swap":
                    var times = args.TryGetProperty("t", out var t) && t.ValueKind == JsonValueKind.Number ? new List<double> { t.GetDouble() } : null;
                    Swap(Text(args, "from"), Text(args, "to"), times);
                    break;
                case "remove":
                    Add(new ReadingEdit { Op = "remove", I = Text(args, "unit"), T = Num(args, "t") });
                    break;
                // Their own names, so that a program that does not know them leaves the frame as the AI read it
                // instead of changing every plane of the unit.
                case "swapOne":
                    var (one, into) = (Text(args, "from"), Text(args, "to"));
                    if (one != into) Add(new ReadingEdit { Op = "swapOne", I = one, To = into, T = Num(args, "t"), P = [Num(args, "x"), Num(args, "y")] });
                    break;
                case "removeOne":
                    Add(new ReadingEdit { Op = "removeOne", I = Text(args, "unit"), T = Num(args, "t"), P = [Num(args, "x"), Num(args, "y")] });
                    break;
                case "add":
                    var at = Num(args, "t");
                    var there = view.Frames.FirstOrDefault(f => Math.Abs(f.T - at) < 0.01)?.G.Count ?? 0;
                    Add(new ReadingEdit { Op = "add", I = Text(args, "unit"), T = at, P = [Math.Round(.5 + .2 * Math.Cos(there), 3), .3] });
                    break;
                case "ok":
                    Add(new ReadingEdit { Op = "ok", Units = Strs(args, "units") });
                    break;
                case "answer":
                    var choice = Text(args, "choice");
                    foreach (var unit in Strs(args, "ids"))
                        if (choice == "=" || string.Equals(unit, choice, StringComparison.OrdinalIgnoreCase)) Add(new ReadingEdit { Op = "ok", Units = [unit] });
                        else Swap(unit, choice, view.Species.FirstOrDefault(s => s.I.Equals(unit, StringComparison.OrdinalIgnoreCase))?.Dt);
                    break;
                case "scene":
                    var scene = view.Scenes.FirstOrDefault(s => Math.Abs(s.A - Num(args, "a")) < 0.01)
                                ?? throw new InvalidOperationException("No such stretch.");
                    Add(new ReadingEdit { Op = "scene", A = scene.A, B = scene.B });
                    reading.Forced.Add(new Span(scene.A, scene.B));
                    requeue = !reference;
                    break;
                case "close":
                    Add(new ReadingEdit { Op = "close" });
                    reading.Checked = DateTime.Now;
                    break;
                default:
                    throw new InvalidOperationException("Unknown correction.");
            }
            return (object)first;
        });
        _summaries.Remove((id, reference));
        if (requeue) Enqueue([id]);
        return new { batch, data = ReadingData(id) };
    }

    private object Undo(string id, int batch)
    {
        var (_, reference) = _videos.ViewReading(id);
        _videos.ChangeReading(id, reference, reading =>
        {
            foreach (var edit in reading.Edits.Where(e => e.Batch == batch).ToList())
            {
                if (edit.Op == "scene") reading.Forced.RemoveAll(s => s.A == edit.A && s.B == edit.B);
                if (edit.Op == "close") reading.Checked = null;
                reading.Edits.Remove(edit);
            }
            return reading;
        });
        _summaries.Remove((id, reference));
        return ReadingData(id);
    }

    // --- keys -------------------------------------------------------------------------------------------

    private object KeyStatus() => KeyStore.Names.ToDictionary(n => n, n => (object)new { has = _keys.Has(n), hint = _keys.Hint(n) });

    private object SetKey(string name, string key)
    {
        _keys.Set(name, key);
        _reader.Retry();
        return KeyStatus();
    }

    private async Task<object> TestKey(string name)
    {
        var key = _keys.Get(name);
        if (key.Length == 0) return new { ok = false, message = Strings.T("There is no key to test.") };
        try
        {
            if (name == "gemini") await _gemini.Check(key, Reader.ModelId(_videos.Config.Model), CancellationToken.None);
            else if (name == "youtube") await _youtube.Details(["jNQXAC9IVRw"], key);
            // Another service has no address of its own: it is tested from its AI, which knows it.
            else return new { ok = false, message = Strings.T("Test it from its AI on the ground truth screen.") };
            return new { ok = true, message = "" };
        }
        catch (Exception ex) when (ex is AiException or GeminiException or InvalidOperationException or HttpRequestException or TaskCanceledException or JsonException)
        {
            return new { ok = false, message = ex.Message };
        }
    }

    private static double Num(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number
            ? value.GetDouble() : 0;

    private static List<string> Strs(JsonElement args, string name) =>
        args.ValueKind == JsonValueKind.Object && args.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).ToList()
            : [];
}
