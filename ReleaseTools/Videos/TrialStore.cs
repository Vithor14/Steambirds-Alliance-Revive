using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// A test of the AIs against the ground truth: a recording of your screen and the truth file the server wrote while you
// recorded it ("/truth on").
internal sealed class Trial
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string File { get; set; } = "";         // the recording, where you keep it
    public double Duration { get; set; }
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public long Start { get; set; }                // Unix ms at second 0 of the video, from the file's name or time
    public double Offset { get; set; }             // your correction, in seconds, on top of it
    public double? Found { get; set; }             // the one the program worked out from the movement of the ground
    public bool FoundSure { get; set; }
    public string TruthName { get; set; } = "";    // the name of the truth file (its copy is truth.jsonl), "" while none
    public DateTime Added { get; set; }
    public Dictionary<string, string> Errors { get; set; } = new(StringComparer.Ordinal);   // AI -> why its last try failed
}

// The tests, one folder each in data\videos\trials\<id>\: trial.json, truth.jsonl, the readings (runs\<ai>.json, the same
// shape as a video's reading) and the small copies of the video. The package for Claude Code is kept apart, in
// data\videos\claude\<id>\, away from the truth it is tested against.
internal sealed class TrialStore
{
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    private readonly string _root, _packs, _trash;
    private readonly object _sync = new();

    public TrialStore(string dataFolder)
    {
        _root = Path.Combine(dataFolder, "videos", "trials");
        _packs = Path.Combine(dataFolder, "videos", "claude");
        _trash = Path.Combine(dataFolder, "videos", "trash");
        EmptyTrash();   // a test deleted before is only kept for the notice's Undo
    }

    public string Folder(string id) => Path.Combine(_root, id);
    public string PackFolder(string id) => Path.Combine(_packs, id);
    public string TruthPath(string id) => Path.Combine(Folder(id), "truth.jsonl");
    public string RunPath(string id, string ai) => Path.Combine(Folder(id), "runs", ai + ".json");
    public string NumbersPath(string id) => Path.Combine(Folder(id), "claude-numbers.json");

    public List<Trial> All()
    {
        lock (_sync)
        {
            if (!Directory.Exists(_root)) return [];
            return Directory.EnumerateDirectories(_root).Select(d => Load(Path.GetFileName(d))).Where(t => t != null).Select(t => t!)
                .OrderByDescending(t => t.Added).ToList();
        }
    }

    public Trial? Load(string id)
    {
        lock (_sync)
        {
            var file = Path.Combine(Folder(id), "trial.json");
            if (!System.IO.File.Exists(file)) return null;
            try { return JsonSerializer.Deserialize<Trial>(TextFiles.ReadShared(file), Format); }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
        }
    }

    public void Save(Trial trial)
    {
        lock (_sync) TextFiles.WriteAtomic(Path.Combine(Folder(trial.Id), "trial.json"), JsonSerializer.Serialize(trial, Format), withBom: false);
    }

    public void Update(string id, Action<Trial> change)
    {
        lock (_sync)
        {
            var trial = Load(id);
            if (trial == null) return;
            change(trial);
            Save(trial);
        }
    }

    // A new folder named after the moment the test was made.
    public string NewId()
    {
        var id = "t-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
        for (var n = 2; Directory.Exists(Folder(id)); n++) id = "t-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + n;
        Directory.CreateDirectory(Folder(id));
        return id;
    }

    // A deleted test goes to data\videos\trash\ until the next one is deleted (or the program starts again), so the
    // notice's Undo can bring it back.
    public void Delete(string id)
    {
        if (!IsTestId(id)) return;
        lock (_sync)
        {
            EmptyTrash();
            foreach (var (folder, kept) in Kept(id))
            {
                if (!Directory.Exists(folder)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                Directory.Move(folder, kept);
            }
        }
    }

    public bool Restore(string id)
    {
        if (!IsTestId(id)) return false;
        lock (_sync)
        {
            var kept = Kept(id).Where(k => Directory.Exists(k.Kept)).ToList();
            if (kept.Count == 0 || kept.Any(k => Directory.Exists(k.Folder))) return false;
            foreach (var (folder, from) in kept)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(folder)!);
                Directory.Move(from, folder);
            }
            return true;
        }
    }

    // A test's id names its folders: an empty or odd one would name the folder of every test.
    private static bool IsTestId(string id) => id.Length > 0 && id is not ("." or "..") && id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private (string Folder, string Kept)[] Kept(string id) =>
        [(Folder(id), Path.Combine(_trash, id, "test")), (PackFolder(id), Path.Combine(_trash, id, "package"))];

    private void EmptyTrash()
    {
        try { if (Directory.Exists(_trash)) Directory.Delete(_trash, recursive: true); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    public bool HasRun(string id, string ai) => System.IO.File.Exists(RunPath(id, ai));

    // Applied to every run as it is loaded, like the videos' readings (VideoStore.TidyReading): the AIs are scored on what the
    // program makes of their answers.
    public Action<Reading>? TidyReading { get; set; }

    public Reading? LoadRun(string id, string ai)
    {
        lock (_sync)
        {
            var file = RunPath(id, ai);
            if (!System.IO.File.Exists(file)) return null;
            try
            {
                var reading = JsonSerializer.Deserialize<Reading>(TextFiles.ReadShared(file), Format);
                if (reading != null) TidyReading?.Invoke(reading);
                return reading;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
        }
    }

    // The reader keeps a run's file path with the reading it works on (Reading.Store).
    public void SaveRun(string file, Reading reading)
    {
        lock (_sync) TextFiles.WriteAtomic(file, JsonSerializer.Serialize(reading, Format), withBom: false);
    }

    public void DeleteRun(string id, string ai)
    {
        lock (_sync)
        {
            if (System.IO.File.Exists(RunPath(id, ai))) System.IO.File.Delete(RunPath(id, ai));
        }
    }
}
