using System.Text.Json;

namespace SteambirdsReleaseTools.Publishing;

// What the publish screen remembers about each version (data\publish.json): the credits you confirmed, the lines a release
// date replaced, the last run of the checks and of the two proofs.
internal sealed class PublishState
{
    public sealed class ChecksRun
    {
        public DateTime At { get; set; }
        public DateTime SourcesAt { get; set; }       // the newest source file when it ran
        public string Sources { get; set; } = "";     // the list of source files (a deleted one changes it)
        public List<JobItem> Items { get; set; } = [];
    }

    public sealed class ProofRun
    {
        public DateTime At { get; set; }
        public bool Ok { get; set; }
        public string Zip { get; set; } = "";         // the zip it ran on, its size and date: a rebuilt zip needs a new run
        public long ZipSize { get; set; }
        public DateTime ZipAt { get; set; }
        public string? Folder { get; set; }           // kept after a failure, to look inside
        public List<JobItem> Items { get; set; } = [];
    }

    public sealed class VersionState
    {
        public string? Credits { get; set; }          // the people you confirmed (a key of who did what)
        public Dictionary<string, string>? Undated { get; set; }   // the lines as they were before the date was put
        public ChecksRun? Checks { get; set; }
        public ProofRun? Install { get; set; }
        public ProofRun? Update { get; set; }
    }

    public Dictionary<string, VersionState> Versions { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();
    private string _file = "";

    public static PublishState Load(AppPaths paths)
    {
        var file = Path.Combine(paths.Data, "publish.json");
        PublishState? state = null;
        try
        {
            if (File.Exists(file)) state = JsonSerializer.Deserialize<PublishState>(File.ReadAllText(file), Json);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
        state ??= new PublishState();
        state.Versions = new Dictionary<string, VersionState>(state.Versions, StringComparer.OrdinalIgnoreCase);
        state._file = file;
        return state;
    }

    public VersionState Of(string version)
    {
        lock (_gate)
        {
            if (!Versions.TryGetValue(version, out var state)) Versions[version] = state = new VersionState();
            return state;
        }
    }

    public void Change(string version, Action<VersionState> change)
    {
        lock (_gate)
        {
            change(Of(version));
            try
            {
                var temp = _file + ".new";
                File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
                File.Move(temp, _file, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
