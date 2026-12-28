using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// One finished run. The output is in data\logs as plain text; Kinds keeps the colour of each line, one letter per line.
internal sealed class RunRecord
{
    public string Id { get; set; } = "";
    public string Script { get; set; } = "";
    public DateTime Started { get; set; }
    public double Seconds { get; set; }
    public string State { get; set; } = "";
    public int Errors { get; set; }
    public int Warnings { get; set; }
    public string Log { get; set; } = "";
    public string Kinds { get; set; } = "";
}

// data\runs.json and data\logs: the last runs of each script.
internal sealed class RunHistory
{
    private const int KeptPerScript = 20;
    private static readonly JsonSerializerOptions Format = new() { WriteIndented = true };

    private readonly string _file;
    private readonly string _logs;
    private readonly List<RunRecord> _runs = [];

    public RunHistory(string file, string logs)
    {
        _file = file;
        _logs = logs;
        Directory.CreateDirectory(logs);
        try
        {
            if (File.Exists(file)) _runs = JsonSerializer.Deserialize<List<RunRecord>>(TextFiles.ReadShared(file), Format) ?? [];
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { _runs = []; }
    }

    public string LogPath(string name) => Path.Combine(_logs, name);

    public RunRecord? Last(string script) => _runs.LastOrDefault(r => r.Script == script);
    public RunRecord? Last() => _runs.LastOrDefault();

    // The duration of the last run that worked, to estimate how far a new one is.
    public double? Expected(string script) => _runs.LastOrDefault(r => r.Script == script && r.State is "ok" or "warn")?.Seconds;

    public void Add(RunRecord record)
    {
        _runs.Add(record);
        foreach (var old in _runs.Where(r => r.Script == record.Script).Reverse().Skip(KeptPerScript).ToList())
        {
            _runs.Remove(old);
            try { File.Delete(LogPath(old.Log)); } catch (IOException) { }
        }
        try { TextFiles.WriteAtomic(_file, JsonSerializer.Serialize(_runs, Format), withBom: false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // The lines of a finished run, with their colours.
    public List<(char Kind, string Text)> Lines(RunRecord record)
    {
        var path = LogPath(record.Log);
        if (!File.Exists(path)) return [];
        try
        {
            var lines = TextFiles.ReadLinesShared(path);
            return lines.Select((t, i) => (i < record.Kinds.Length ? record.Kinds[i] : 'l', t)).ToList();
        }
        catch (IOException) { return []; }
    }
}
