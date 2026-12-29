using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsReleaseTools.Ai;
using SteambirdsReleaseTools.Videos;

namespace SteambirdsReleaseTools;

// The Ground truth screen: recordings of your own tested against what the server saw ("/truth on"), one reading for each
// AI, and where two of them disagree.
internal sealed partial class Bridge
{
    private TrialStore _trials = null!;
    private TestAiStore _testAis = null!;
    private readonly OpenAiCompatible _services = new();
    private ClaudePack _pack = null!;
    private GameUnits _gameData = null!;
    private (IReadOnlyDictionary<string, SteambirdsLauncher.Core.GameData.ConfigNode> Config, GameCamera Camera)? _camera;
    private readonly HashSet<string> _packing = [];
    // The tests whose offset is being worked out, to stop one and wait for it (ffmpeg reads the recording).
    private readonly Dictionary<string, (CancellationTokenSource Stop, Task Work)> _syncs = new(StringComparer.Ordinal);

    // The camera of the game, from the data on this PC, read again when the data changes.
    private GameCamera Camera
    {
        get
        {
            _gameData.Refresh();
            if (_camera is not { } kept || !ReferenceEquals(kept.Config, _gameData.Config))
                _camera = (_gameData.Config, new GameCamera(_gameData.Config));
            return _camera!.Value.Camera;
        }
    }

    private async Task<object?> Trials(string command, JsonElement args)
    {
        switch (command)
        {
            case "trialData": return TrialData();
            case "trialView": return TrialView(Text(args, "id"));
            case "trialNew": return await NewTrial();
            case "trialTruth": return await ChooseTruth(Text(args, "id"), Text(args, "file"));
            case "trialOffset":
                _trials.Update(Text(args, "id"), t => t.Offset = Math.Round(Math.Clamp(Num(args, "offset"), -3600, 3600), 2));
                return TrialView(Text(args, "id"));
            case "trialRun": return await RunTrial(Text(args, "id"), Text(args, "ai"), Flag(args, "fresh"));
            case "trialImport": return ImportAnswer(Text(args, "id"));
            case "trialStop": _reader.CancelTests(Text(args, "id"), Text(args, "ai")); return TrialData();
            case "trialResume": _reader.ResumeTests(); return TrialData();
            case "trialSync": return await SyncTrial(Text(args, "id"));
            case "trialDelete":
                _reader.CancelTests(Text(args, "id"));
                await StopSync(Text(args, "id"));
                _trials.Delete(Text(args, "id"));
                DeleteWork(Text(args, "id"), "");
                return TrialData();
            case "trialRestore":
                if (!_trials.Restore(Text(args, "id"))) throw new InvalidOperationException(Strings.T("It cannot be brought back any more."));
                return TrialData();
            case "aiSave": return SaveAi(args);
            case "aiRemove":
                _reader.CancelAi(Text(args, "id"));
                _testAis.Remove(Text(args, "id"));
                ReleaseVideos(Text(args, "id"));
                return TrialData();
            case "aiModels": return await ServiceModels(Text(args, "preset"), Text(args, "url"));
            case "aiTest": return await TestAiAnswers(args);
            case "trialFolder": return OpenTrialFolder(Text(args, "id"));
            default: throw new InvalidOperationException("Unknown command: " + command);
        }
    }

    private Trial TrialOf(string id) =>
        _trials.Load(id) ?? throw new InvalidOperationException(Strings.T("This test is no longer there."));

    private object TrialData()
    {
        var files = TruthFile.Find(_paths).Take(20).Select(TruthFile.Read).Where(f => f is { Samples.Count: > 0 }).Select(f => f!)
            .Select(f => new { path = f.Path, name = Path.GetFileName(f.Path), first = f.First, last = f.Last, samples = f.Samples.Count }).ToList();
        var state = _reader.State;
        var waiting = _videos.Tests.ToHashSet(StringComparer.Ordinal);
        var ais = _testAis.All();
        var trials = _trials.All().Select(t => new
        {
            t.Id, t.Title, t.Duration, t.Added, t.Start, truth = t.TruthName, covered = Covered(t),
            ais = ais.ToDictionary(a => a.Id, a => AiState(t, a, state, waiting)),
        }).ToList();
        var corrected = CorrectionTally();
        return new
        {
            ffmpeg = Ffmpeg.Available, files, trials, state, config = _videos.Config, resets = Reader.QuotaResetLocal(),
            folders = new[] { Path.Combine(_paths.TestCopy, "server", TruthFolder), Path.Combine(_paths.Project, "Server", TruthFolder) },
            ais = ais.Select(a => AiInfo(a, corrected.GetValueOrDefault(a.Name))).ToList(),
            presets = AiPreset.All.Select(p => new { p.Id, p.Name, p.Url, p.Key, p.Model, p.Images, p.Tiles, p.Rpm }).ToList(),
        };
    }

    // What a row of the tests needs to know about its AI: whether it can run on this PC now, and what you corrected in its
    // readings of the videos you checked.
    private object AiInfo(TestAi a, object? fix) => new
    {
        a.Id, a.Name, a.Kind, a.Preset, a.Model, a.Url, a.Images, a.Tiles, a.Rpm, a.BuiltIn, fix,
        found = a.Kind is not ("claude" or "grok") || AgentCli.Find(a.Kind) != null,
        hasKey = a.Kind != "api" || Reader.KeyOf(a) is "" or "other" || _keys.Has(Reader.KeyOf(a)),
    };

    private const string TruthFolder = "truth";

    // The share of the video that the truth covers (at the offset).
    private double Covered(Trial trial)
    {
        if (trial.TruthName.Length == 0 || TruthFile.Read(_trials.TruthPath(trial.Id)) is not { Samples.Count: > 0 } truth) return 0;
        var from = trial.Start + (long)(trial.Offset * 1000);
        var to = from + (long)(trial.Duration * 1000);
        var seconds = Math.Max(0, Math.Min(to, truth.Last) - Math.Max(from, truth.First)) / 1000.0;
        return trial.Duration > 0 ? Math.Round(Math.Min(1, seconds / trial.Duration), 2) : 0;
    }

    // "<recording> · <AI>" of each test asked for or being read, by its job.
    private Dictionary<string, string> TestTitles(QueueState state) =>
        _videos.Tests.Concat(state.Jobs.Where(j => j.Kind == "test").Select(j => j.Id)).Distinct().ToDictionary(job => job, job =>
        {
            var at = job.IndexOf('/');
            var ai = job[(at + 1)..];
            return $"{_trials.Load(job[..at])?.Title} · {_testAis.Find(ai)?.Name ?? ai}";
        });

    // none, packing (frames being cut), waiting, paused, running, packed (the package waits for Claude Code), partial or done.
    private object AiState(Trial trial, TestAi ai, QueueState state, HashSet<string> waiting)
    {
        var job = trial.Id + "/" + ai.Id;
        var reading = _trials.LoadRun(trial.Id, ai.Id);
        var now = state.Jobs.FirstOrDefault(j => j.Kind == "test" && j.Id == job);
        // Google refused or cannot be reached: the Gemini tests wait to be asked again, the others go on.
        var halted = state.Halted && ai.Kind == "gemini";
        var st = now != null && waiting.Contains(job) && (state.Testing || state.Running) ? "running"
            : waiting.Contains(job) ? state.Testing && !halted ? "waiting" : "paused"
            : _packing.Contains(job) ? "packing"
            : reading?.Finished != null ? "done"
            : reading != null ? "partial"
            : ai.Kind == "paste" && _pack.Made(trial.Id) ? "packed"
            : "none";
        var running = st == "running" ? now : null;
        return new
        {
            // what it still takes: requests (runs, for Claude Code and Grok), all of them to read again
            needs = ai.Kind switch
            {
                "gemini" => Reader.RequestsLeft(st == "done" ? null : reading, trial.Duration, _videos.Config, ai.Id),
                "paste" => 0,
                _ => Reader.BatchesLeft(st == "done" ? null : reading, trial.Duration, _videos.Config, ai),
            },
            st, fraction = running?.Fraction ?? 0, phase = running?.Phase ?? "", until = running?.Until,
            // a paused test says why the reading stopped (a refused key, the server down...)
            message = running?.Message ?? (st == "paused" && (halted || !state.Halted) ? state.Problem : ""), error = trial.Errors.GetValueOrDefault(ai.Id, ""),
        };
    }

    private object TrialView(string id)
    {
        var trial = TrialOf(id);
        var config = _videos.Config;
        // An answer of Claude Code that came in since the last look is taken in.
        var answer = _pack.AnswerFile(id);
        if (File.Exists(answer) && (_trials.LoadRun(id, "claude")?.Finished is not { } done || File.GetLastWriteTime(answer) > done.AddSeconds(1)))
            TakeAnswer(trial);

        var truth = trial.TruthName.Length > 0 ? TruthFile.Read(_trials.TruthPath(id)) : null;
        var camera = Camera;
        var aspect = trial.Height > 0 ? (double)trial.Width / trial.Height : 16.0 / 9;
        // Around the video, with room for moving the offset. The place the camera looked at is there for the page to see a jump.
        var samples = truth?.Samples.Where(s => s.At >= trial.Start - 120_000 && s.At <= trial.Start + (long)(trial.Duration * 1000) + 120_000)
            .Select(s => new object[]
            {
                Math.Round((s.At - trial.Start) / 1000.0, 2), s.Dead ? 1 : 0,
                Score.Spots(s, camera, _units, aspect).Select(p => new object[] { p.X, p.Y, p.Id, p.Zone, p.Instance }).ToList(),
                Math.Round(s.X, 1), Math.Round(s.Y, 1),
            }).ToList();

        var state = _reader.State;
        var waiting = _videos.Tests.ToHashSet(StringComparer.Ordinal);
        var scores = new Dictionary<string, RunScore>(StringComparer.Ordinal);
        var runs = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var ai in _testAis.All())
        {
            var reading = _trials.LoadRun(id, ai.Id);
            object? score = null, usage = null, frames = null;
            if (reading != null)
            {
                var view = Analysis.Build(reading, new VideoEntry { Id = "trial-" + id, Duration = (int)Math.Ceiling(trial.Duration) }, _units, _barks, out _);
                // What it answered on each frame, with the places: the page puts them over that frame of the recording.
                frames = view.Frames.Where(f => !f.Nr).Select(f => new object[] { f.T, f.S, f.G.Select(g => new object[] { g.I, g.P }).ToList() }).ToList();
                if (truth != null)
                {
                    var result = Score.Of(trial, truth, camera, _units, view, reading.PictureLate);
                    scores[ai.Id] = result;
                    score = result;
                }
                var price = Reader.Price(ai.Id);
                usage = new
                {
                    input = reading.Usage.InputTokens, output = reading.Usage.OutputTokens, requests = reading.Usage.Requests,
                    // What it would cost on the paid plan, whatever the plan is now: that is what compares. null: not known,
                    // and "note" says why (a subscription, this PC).
                    spend = ai.Kind switch
                    {
                        "gemini" => Math.Round((reading.Usage.InputTokens * price.In + reading.Usage.OutputTokens * price.Out) / 1_000_000, 4),
                        "claude" => reading.Usage.Spend > 0 ? Math.Round(reading.Usage.Spend, 4) : (double?)null,
                        _ => null,
                    },
                    note = ai.Kind != "api" ? "subscription" : AiPreset.Find(ai.Preset)?.Local == true ? "local" : "",
                    // Claude Code by hand and Grok do not say what they used: it is worked out from the pictures.
                    estimated = ai.Kind is "paste" or "grok",
                    seconds = reading.Usage.VideoSeconds,
                };
            }
            runs[ai.Id] = new
            {
                state = AiState(trial, ai, state, waiting), score, usage, frames, late = reading?.PictureLate, step = reading?.Step, warnings = reading?.Warnings,
                version = reading?.GameVersion,
            };
        }

        var pairs = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var a in scores.Keys)
            foreach (var b in scores.Keys)
                if (string.CompareOrdinal(a, b) < 0) pairs[a + "|" + b] = Score.Disagreements(scores[a], scores[b], _units);

        var play = Path.Combine(_trials.Folder(id), "play.mp4");
        return new
        {
            trial = new
            {
                trial.Id, trial.Title, trial.File, trial.Duration, trial.Width, trial.Height, trial.Offset, trial.Start, truth = trial.TruthName,
                trial.Found, trial.FoundSure,
            },
            syncing = _syncs.ContainsKey(id),
            url = MapFile(File.Exists(play) ? play : trial.File),
            samples, runs, pairs, step = config.Step, hasKey = _keys.Has("gemini"), pack = _trials.PackFolder(id),
        };
    }

    // --- making a test --------------------------------------------------------------------------------

    private async Task<object> NewTrial()
    {
        if (!Ffmpeg.Available) throw new InvalidOperationException(Strings.T("ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again."));
        var file = (string?)await Later(() =>
        {
            using var dialog = new OpenFileDialog
            {
                Title = Strings.T("The recording of your screen"),
                Filter = Strings.T("Videos") + "|*.mp4;*.mkv;*.mov;*.webm;*.avi;*.m4v;*.flv|" + Strings.T("All files") + "|*.*",
            };
            return dialog.ShowDialog(_form) == DialogResult.OK ? dialog.FileName : "";
        });
        if (string.IsNullOrEmpty(file)) return new { id = "" };

        var shape = await Ffmpeg.Probe(file);
        var trial = new Trial
        {
            Id = _trials.NewId(), Title = Path.GetFileNameWithoutExtension(file), File = file, Duration = Math.Round(shape.Seconds, 2),
            Width = shape.Width, Height = shape.Height, Added = DateTime.Now, Start = RecordingStart(file, shape.Seconds),
        };
        try
        {
            // What the page cannot play (an mkv) gets an mp4 copy with the same pictures.
            if (Path.GetExtension(file).ToLowerInvariant() is not (".mp4" or ".m4v" or ".webm" or ".mov"))
                await Ffmpeg.Remux(file, Path.Combine(_trials.Folder(trial.Id), "play.mp4"));
            _trials.Save(trial);
        }
        catch
        {
            _trials.Delete(trial.Id);
            throw;
        }

        // The truth file that covers most of the recording.
        var best = TruthFile.Find(_paths).Take(30).Select(TruthFile.Read).Where(f => f is { Samples.Count: > 0 }).Select(f => f!)
            .Select(f => (File: f, Overlap: Math.Min(trial.Start + (long)(trial.Duration * 1000), f.Last) - Math.Max(trial.Start, f.First)))
            .Where(f => f.Overlap > 0).OrderByDescending(f => f.Overlap).Select(f => f.File).FirstOrDefault();
        if (best != null) TakeTruth(trial.Id, best.Path);
        return new { id = trial.Id };
    }

    // OBS names its files "2026-12-28 14-30-05": the moment the recording started. Else the file's own times.
    private static long RecordingStart(string file, double seconds)
    {
        var match = Regex.Match(Path.GetFileName(file), @"(20\d\d)-(\d\d)-(\d\d)[ _T](\d\d)-(\d\d)-(\d\d)");
        DateTime local;
        if (match.Success && DateTime.TryParseExact(string.Join("", match.Groups.Cast<Group>().Skip(1).Select(g => g.Value)), "yyyyMMddHHmmss",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var named)) local = named;
        else
        {
            var created = File.GetCreationTime(file);
            var written = File.GetLastWriteTime(file);
            // A copied file was "created" after it was written: then the end of the recording is what tells.
            local = created <= written ? created : written.AddSeconds(-seconds);
        }
        return new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local)).ToUnixTimeMilliseconds();
    }

    private void TakeTruth(string id, string source)
    {
        var copy = _trials.TruthPath(id);
        using (var from = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var to = File.Create(copy))
            from.CopyTo(to);
        _trials.Update(id, t => (t.TruthName, t.Found, t.FoundSure) = (Path.GetFileName(source), null, false));
    }

    private async Task<object> ChooseTruth(string id, string file)
    {
        TrialOf(id);
        if (file.Length == 0)
            file = (string?)await Later(() =>
            {
                using var dialog = new OpenFileDialog
                {
                    Title = Strings.T("The truth file of the server"),
                    Filter = "truth|*.jsonl|" + Strings.T("All files") + "|*.*",
                    InitialDirectory = Path.Combine(_paths.TestCopy, "server", TruthFolder),
                };
                return dialog.ShowDialog(_form) == DialogResult.OK ? dialog.FileName : "";
            }) ?? "";
        if (file.Length > 0)
        {
            if (TruthFile.Read(file) is not { Samples.Count: > 0 }) throw new InvalidOperationException(Strings.T("This file has no truth samples."));
            TakeTruth(id, file);
        }
        return TrialView(id);
    }

    // Works out the offset from the movement of the ground (Videos\AutoSync.cs). It is used when it is sure; otherwise it is
    // only shown.
    private async Task<object> SyncTrial(string id)
    {
        var trial = TrialOf(id);
        if (!Ffmpeg.Available) throw new InvalidOperationException(Strings.T("ffmpeg is not on this PC: install it (winget install ffmpeg) and open the program again."));
        if (trial.TruthName.Length == 0 || TruthFile.Read(_trials.TruthPath(id)) is not { Samples.Count: > 0 } truth)
            throw new InvalidOperationException(Strings.T("Choose the truth file of this recording first."));
        if (_syncs.ContainsKey(id)) throw new InvalidOperationException(Strings.T("The offset is already being worked out."));

        var play = Path.Combine(_trials.Folder(id), "play.mp4");
        var stop = new CancellationTokenSource();
        var progress = new Progress<double>(fraction => Event("trialSync", new { id, fraction }));
        var work = AutoSync.Find(File.Exists(play) ? play : trial.File, trial.Width, trial.Height, trial.Duration, truth, trial.Start, trial.Offset, progress, stop.Token);
        _syncs[id] = (stop, work);
        SyncResult? result;
        try { result = await work; }
        finally
        {
            _syncs.Remove(id);
            stop.Dispose();
        }
        _trials.Update(id, t =>
        {
            (t.Found, t.FoundSure) = (result?.Offset, result?.Sure == true);
            if (result is { Sure: true }) t.Offset = result.Offset;
        });
        return new { found = result?.Offset, sure = result?.Sure == true, before = trial.Offset, view = TrialView(id) };
    }

    private async Task StopSync(string id)
    {
        if (!_syncs.TryGetValue(id, out var sync)) return;
        sync.Stop.Cancel();
        try { await sync.Work; }
        catch (Exception ex) when (ex is OperationCanceledException or InvalidOperationException or IOException) { }
    }

    // --- the AIs --------------------------------------------------------------------------------------

    private async Task<object> RunTrial(string id, string ai, bool fresh)
    {
        var trial = TrialOf(id);
        var test = _testAis.Find(ai) ?? throw new InvalidOperationException(Strings.T("This AI is no longer in the list."));
        _trials.Update(id, t => t.Errors.Remove(ai));
        if (test.Kind != "paste")
        {
            if (test.Kind == "gemini" && !_keys.Has("gemini")) throw new InvalidOperationException(Strings.T("There is no Gemini key yet: type it in Settings."));
            if (test.Kind is "claude" or "grok" && AgentCli.Find(test.Kind) == null)
                throw new InvalidOperationException(string.Format(Strings.T("{0} is not on this PC."), AgentCli.Name(test.Kind)));
            if (test.Kind == "api" && Reader.KeyOf(test) is { Length: > 0 } key && key != "other" && !_keys.Has(key))
                throw new InvalidOperationException(string.Format(Strings.T("There is no {0} key yet: type it in Settings."), AiPreset.Find(test.Preset)?.Name));
            // One that was read to the end is read again from the start, and so is a partial one when asked.
            if (fresh && _reader.State.Jobs.Any(j => j.Kind == "test" && j.Id == id + "/" + ai))
                throw new InvalidOperationException(Strings.T("Its last request is still being answered: try again in a moment."));
            if (fresh || _trials.LoadRun(id, ai)?.Finished != null) { _trials.DeleteRun(id, ai); DeleteWork(id, ai); }
            _reader.Test(id, ai);
            return new { prompt = "", view = TrialView(id) };
        }

        var job = id + "/" + ai;
        if (!_packing.Add(job)) throw new InvalidOperationException(Strings.T("The package is being made."));
        try
        {
            _trials.DeleteRun(id, ai);
            await _pack.Make(trial, _videos.Config.Step);
        }
        finally { _packing.Remove(job); }
        var prompt = string.Format(Strings.T("Read the file {0} and do what it asks. Read only the files of that folder."), _pack.RequestFile(id));
        await Later(() => { Clipboard.SetText(prompt); return true; });
        return new { prompt, view = TrialView(id) };
    }

    private object ImportAnswer(string id)
    {
        var trial = TrialOf(id);
        if (!File.Exists(_pack.AnswerFile(id))) throw new InvalidOperationException(Strings.T("Claude Code has not written answer.json yet."));
        var problem = TakeAnswer(trial);
        if (problem.Length > 0) throw new InvalidOperationException(problem);
        return TrialView(id);
    }

    // Returns what went wrong, "" when the answer was taken (or there is none).
    private string TakeAnswer(Trial trial)
    {
        var step = _videos.Config.Step;
        // The step of the frames that are there, whatever the setting is now.
        var frames = Path.Combine(_trials.PackFolder(trial.Id), "frames");
        if (Directory.Exists(frames))
        {
            var times = Directory.EnumerateFiles(frames, "t_*.jpg").Select(f => int.TryParse(Path.GetFileNameWithoutExtension(f)[2..], out var s) ? s : -1)
                .Where(s => s > 0).Order().Take(1).ToList();
            if (times.Count > 0) step = times[0];
        }
        var reading = _pack.Read(trial, step, out var problem);
        if (reading != null) _trials.SaveRun(_trials.RunPath(trial.Id, "claude"), reading);
        _trials.Update(trial.Id, t => { if (problem.Length > 0) t.Errors["claude"] = problem; else t.Errors.Remove("claude"); });
        return problem;
    }

    // --- the other AIs --------------------------------------------------------------------------------

    private object SaveAi(JsonElement args)
    {
        _testAis.Save(new TestAi
        {
            Kind = Text(args, "kind"), Preset = Text(args, "preset"), Model = Text(args, "model"), Url = Text(args, "url"),
            Images = (int)Num(args, "images"), Tiles = (int)Num(args, "tiles"), Rpm = (int)Num(args, "rpm"),
        });
        _reader.Retry();        // a test waiting on this AI asks again with what changed
        return TrialData();
    }

    private async Task<object> ServiceModels(string preset, string url)
    {
        var service = AiPreset.Find(preset) ?? throw new InvalidOperationException("Unknown service.");
        var key = service.Key.Length > 0 ? _keys.Get(service.Key) : "";
        try
        {
            return service.Id == "ollama" ? await _services.OllamaModels(service.Address(url), CancellationToken.None)
                : await _services.Models(service.Address(url), key, CancellationToken.None);
        }
        catch (AiException ex) { throw new InvalidOperationException(ex.Message); }
    }

    // A picture with a number in it: whether the AI reads it says whether it takes pictures at all.
    private async Task<object> TestAiAnswers(JsonElement args)
    {
        var kind = Text(args, "kind");
        var model = Text(args, "model").Trim();
        var number = Random.Shared.Next(100, 1000);
        var picture = Pictures.Number(number);
        try
        {
            string answer, note = "";
            if (kind == "api")
            {
                var service = AiPreset.Find(Text(args, "preset")) ?? throw new InvalidOperationException("Unknown service.");
                if (model.Length == 0) throw new InvalidOperationException(Strings.T("Say which model."));
                const string system = "You answer with JSON.";
                AiPart[] parts = [new AiPart("What number is written in the picture? Answer only {\"number\": N}."), new AiPart("", picture, "image/png")];
                var address = service.Address(Text(args, "url"));
                var said = service.Id == "ollama"
                    ? await _services.AskOllama(address, model, system, parts, 2000, CancellationToken.None)
                    : await _services.Ask(address, service.Key.Length > 0 ? _keys.Get(service.Key) : "", model, system, parts, 2000, CancellationToken.None);
                (answer, note) = (said.Text, said.Note);
            }
            else
            {
                if (kind is not ("claude" or "grok")) throw new InvalidOperationException("Unknown kind of AI.");
                if (model.Length == 0) throw new InvalidOperationException(Strings.T("Say which model."));
                var program = AgentCli.Find(kind) ?? throw new InvalidOperationException(string.Format(Strings.T("{0} is not on this PC."), AgentCli.Name(kind)));
                var folder = Reader.WorkFolder("test", kind);
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, "number.png"), picture);
                answer = (await AgentCli.Run(kind, program, model, folder, "Read the file number.png in this folder and answer with only the number written in it.",
                    null, TimeSpan.FromMinutes(3), CancellationToken.None)).Text;
            }
            var shown = answer.Length > 200 ? answer[..200] + "..." : answer;
            return Regex.IsMatch(answer, $@"(?<!\d){number}(?!\d)")
                ? new { ok = true, message = (Strings.T("It sees the pictures.") + " " + note).TrimEnd() }
                : new { ok = false, message = string.Format(Strings.T("It did not read the number {0} in the picture. It answered: {1}"), number, shown) };
        }
        catch (Exception ex) when (ex is AiException or InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            return new { ok = false, message = ex.Message };
        }
    }

    // The folder an AI read in (frames, photo sheets, its last answer), of one test or of one AI of it.
    private static void DeleteWork(string trial, string ai)
    {
        var folder = Reader.WorkFolder(trial, ai);
        try { if (trial.Length > 0 && Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    private bool OpenTrialFolder(string id)
    {
        var folder = Directory.Exists(_trials.PackFolder(id)) ? _trials.PackFolder(id) : _trials.Folder(id);
        if (!Directory.Exists(folder)) return false;
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder) { UseShellExecute = true });
        return true;
    }
}
