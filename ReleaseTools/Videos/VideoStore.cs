using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// Keeps the video data in data\videos\: the list and the queue (library.json), the settings (config.json), one file per
// reading (readings\ for the AI's, reference\ for the ones made by hand), and what was sent today (quota.json).
// The window and the reader both use it, so every change goes through one lock.
internal sealed class VideoStore
{
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private readonly string _root;
    private readonly object _sync = new();
    private VideoLibrary _library;
    private VideoConfig _config;

    public VideoStore(string dataFolder)
    {
        _root = Path.Combine(dataFolder, "videos");
        _library = Load<VideoLibrary>(LibraryFile) ?? new VideoLibrary();
        _config = Load<VideoConfig>(ConfigFile) ?? new VideoConfig();
        Tidy(_config);
    }

    private string LibraryFile => Path.Combine(_root, "library.json");
    private string ConfigFile => Path.Combine(_root, "config.json");
    private string QuotaFile => Path.Combine(_root, "quota.json");
    private string ReadingFile(string id, bool reference) => Path.Combine(_root, reference ? "reference" : "readings", id + ".json");

    public VideoConfig Config { get { lock (_sync) return Clone(_config); } }

    // The list or a reading was written (the shared set is brought up to date a little later, Bridge.Shared.cs).
    public event Action? Saved;

    // Every model has its limits, inside what makes sense.
    private static void Tidy(VideoConfig config)
    {
        foreach (var model in ModelLimits.Models)
        {
            var limits = config.Of(model);
            limits.Rpm = Math.Clamp(limits.Rpm, 0, 100_000);
            limits.Tpm = Math.Clamp(limits.Tpm, 0, 100_000_000);
            limits.Rpd = Math.Clamp(limits.Rpd, 0, 1_000_000);
            limits.Frames = limits.Frames <= 0 ? ModelLimits.Start(model).Frames : Math.Clamp(limits.Frames, 10, 150);
            config.Limits[model] = limits;
        }
    }

    public void SaveConfig(VideoConfig config)
    {
        config.SkipSeconds = Math.Clamp(config.SkipSeconds, 10, 20);
        config.Step = Math.Clamp(config.Step, 1, 30);
        config.SkipPlaces = [.. (config.SkipPlaces ?? []).Where(p => !string.IsNullOrEmpty(p)).Distinct().Order(StringComparer.Ordinal)];
        Tidy(config);
        config.DailySpend = Math.Clamp(config.DailySpend, 1, 100);
        lock (_sync)
        {
            _config = Clone(config);
            Save(ConfigFile, _config);
        }
    }

    // --- the list and the queue -----------------------------------------------------------------------

    public List<VideoEntry> Videos { get { lock (_sync) return _library.Videos.Select(Clone).ToList(); } }
    public List<string> Queue { get { lock (_sync) return [.. _library.Queue]; } }
    public bool Running { get { lock (_sync) return _library.Running; } }
    public List<string> Checks { get { lock (_sync) return [.. _library.Checks]; } }
    public bool Checking { get { lock (_sync) return _library.Checking; } }
    public List<string> Tests { get { lock (_sync) return [.. _library.Tests]; } }
    public bool Testing { get { lock (_sync) return _library.Testing; } }
    public List<string> CloseUps { get { lock (_sync) return [.. _library.CloseUps]; } }
    public bool ClosingUp { get { lock (_sync) return _library.ClosingUp; } }
    public string Hearing { get { lock (_sync) return _library.Hearing; } }
    public Calibration Measured { get { lock (_sync) return Clone(_library.Measured); } }

    public VideoEntry? Find(string id)
    {
        lock (_sync) return _library.Videos.FirstOrDefault(v => v.Id == id) is { } v ? Clone(v) : null;
    }

    public void Change(Action<VideoLibrary> change)
    {
        lock (_sync)
        {
            change(_library);
            _library.Queue.RemoveAll(id => _library.Videos.All(v => v.Id != id));
            _library.Checks.RemoveAll(id => _library.Videos.All(v => v.Id != id));
            Save(LibraryFile, _library);
        }
        Saved?.Invoke();
    }

    public void Update(string id, Action<VideoEntry> change) => Change(lib =>
    {
        var video = lib.Videos.FirstOrDefault(v => v.Id == id);
        if (video != null) change(video);
    });

    // --- readings -------------------------------------------------------------------------------------

    public bool HasReading(string id, bool reference) => File.Exists(ReadingFile(id, reference));

    public DateTime ReadingStamp(string id, bool reference) =>
        File.Exists(ReadingFile(id, reference)) ? File.GetLastWriteTimeUtc(ReadingFile(id, reference)) : DateTime.MinValue;

    // Applied to every reading as it is loaded (Signposts.cs): what is on disk stays as the AI answered it.
    public Action<Reading>? TidyReading { get; set; }

    public Reading? LoadReading(string id, bool reference)
    {
        lock (_sync) return Tidied(ReadingFile(id, reference));
    }

    private Reading? Tidied(string file)
    {
        var reading = Load<Reading>(file);
        if (reading != null) TidyReading?.Invoke(reading);
        return reading;
    }

    // The reading a screen works on: the AI's when there is one, else the hand-made one.
    public (Reading? Reading, bool Reference) ViewReading(string id)
    {
        lock (_sync)
        {
            var main = Tidied(ReadingFile(id, false));
            if (main != null) return (main, false);
            return (Tidied(ReadingFile(id, true)), true);
        }
    }

    public void SaveReading(Reading reading, bool reference)
    {
        lock (_sync) Save(ReadingFile(reading.Video, reference), reading);
        Saved?.Invoke();
    }

    // Changes a reading under the lock, so a correction made while the reader adds frames is not lost.
    public T? ChangeReading<T>(string id, bool reference, Func<Reading, T> change) where T : class
    {
        lock (_sync)
        {
            var reading = Load<Reading>(ReadingFile(id, reference));
            if (reading == null) return null;
            var result = change(reading);
            Save(ReadingFile(id, reference), reading);
            Saved?.Invoke();
            return result;
        }
    }

    public void DeleteReading(string id)
    {
        lock (_sync)
        {
            var file = ReadingFile(id, false);
            if (File.Exists(file)) File.Delete(file);
            // read again from the start, by whichever model is chosen then
            if (_library.Videos.FirstOrDefault(v => v.Id == id) is { ReadBy.Length: > 0 } video)
            {
                video.ReadBy = "";
                Save(LibraryFile, _library);
            }
        }
    }

    // --- what was sent today ---------------------------------------------------------------------------

    public QuotaDay Quota(string day)
    {
        lock (_sync)
        {
            var quota = Load<QuotaDay>(QuotaFile);
            return quota != null && quota.Day == day ? quota : new QuotaDay { Day = day };
        }
    }

    public void AddQuota(string day, Action<QuotaDay> add)
    {
        lock (_sync)
        {
            var quota = Quota(day);
            add(quota);
            Save(QuotaFile, quota);
        }
    }

    // --- files -------------------------------------------------------------------------------------

    private static T? Load<T>(string file) where T : class
    {
        if (!File.Exists(file)) return null;
        try { return JsonSerializer.Deserialize<T>(TextFiles.ReadShared(file), Format); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Kept aside instead of being overwritten by an empty one.
            try { File.Copy(file, file + ".broken", overwrite: true); } catch (IOException) { }
            return null;
        }
    }

    private static void Save<T>(string file, T value) =>
        TextFiles.WriteAtomic(file, JsonSerializer.Serialize(value, Format), withBom: false);

    private static T Clone<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Format), Format)!;
}
