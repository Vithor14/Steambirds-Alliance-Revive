using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// One AI of the ground truth tests. The two Gemini models and Claude Code by hand are always there; the others are added
// on the screen (data\videos\ais.json).
internal sealed class TestAi
{
    public string Id { get; set; } = "";
    public string Kind { get; set; } = "api";       // gemini, paste (Claude Code by hand), claude, grok or api
    public string Preset { get; set; } = "";        // api: which service (AiPreset.Id)
    public string Model { get; set; } = "";
    public string Url { get; set; } = "";           // api: the address of the service
    public int Images { get; set; } = 4;            // api: pictures a request may carry
    public int Tiles { get; set; } = 1;             // api: frames in one picture: 1, or 4 as a grid
    public int Rpm { get; set; }                    // api: requests a minute, 0 = no wait
    public bool Queue { get; set; }                 // it reads the queue's videos that have a file (you switch it on)

    public bool BuiltIn => Kind is "gemini" or "paste";

    public string Name => Kind switch
    {
        "gemini" => Reader.ModelId(Id),
        "paste" => Strings.T("Claude Code (you paste)"),
        "claude" => "Claude Code · " + (Model.Length > 0 ? char.ToUpperInvariant(Model[0]) + Model[1..] : Model),
        "grok" => "Grok Build · " + Model,
        _ => (AiPreset.Find(Preset) is { } preset ? Strings.T(preset.Name) : Preset) + " · " + Model[(Model.LastIndexOf('/') + 1)..],
    };
}

// A service the program knows: where it is, its key (none for one on this PC), a model to start with and what a request
// may carry. "Local" ones run on this PC.
internal sealed record AiPreset(string Id, string Name, string Url, string Key, string Model, int Images, int Tiles, int Rpm,
    bool Local = false)
{
    public static readonly AiPreset[] All =
    [
        // qwen3-vl:8b itself thinks before it answers, which takes many times longer: the "instruct" one does not. Two
        // pictures a request (a photo sheet and one frame): a small model mixes up the frames of a larger one.
        new("ollama", "Ollama", "http://localhost:11434", "", "qwen3-vl:8b-instruct", 2, 1, 0, Local: true),
        new("other", "Other service", "", "other", "", 4, 1, 10),
    ];

    public static AiPreset? Find(string id) => All.FirstOrDefault(p => p.Id == id);

    public string Address(string typed) => typed.Trim().Length > 0 ? typed.Trim().TrimEnd('/') : Url;
}

internal sealed class TestAiStore
{
    private static readonly JsonSerializerOptions Format = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    private static readonly TestAi[] Built =
    [
        new() { Id = "helium", Kind = "gemini" },
        new() { Id = "lite", Kind = "gemini" },
        new() { Id = "claude", Kind = "paste", Model = "claude-code" },
    ];

    private readonly string _file;
    private readonly object _sync = new();

    public TestAiStore(string dataFolder) => _file = Path.Combine(dataFolder, "videos", "ais.json");

    public List<TestAi> All()
    {
        lock (_sync) return [.. Built, .. Added()];
    }

    public TestAi? Find(string id) => All().FirstOrDefault(a => a.Id == id);

    // A new AI, or the settings of one already there (the same service and model).
    public TestAi Save(TestAi ai)
    {
        ai.Model = ai.Model.Trim();
        ai.Url = ai.Url.Trim().TrimEnd('/');
        if (ai.Kind is not ("claude" or "grok" or "api")) throw new InvalidOperationException("Unknown kind of AI.");
        if (ai.Model.Length == 0) throw new InvalidOperationException(Strings.T("Say which model."));
        if (ai.Kind == "api")
        {
            var preset = AiPreset.Find(ai.Preset) ?? throw new InvalidOperationException("Unknown service.");
            ai.Url = preset.Address(ai.Url);
            if (!Uri.TryCreate(ai.Url, UriKind.Absolute, out var address) || address.Scheme is not ("http" or "https"))
                throw new InvalidOperationException(string.Format(Strings.T("This is not an address: {0}"), ai.Url));
            ai.Images = Math.Clamp(ai.Images, 1, 50);
            ai.Tiles = ai.Tiles >= 4 ? 4 : 1;
            ai.Rpm = Math.Clamp(ai.Rpm, 0, 600);
        }
        else
        {
            (ai.Preset, ai.Url, ai.Images, ai.Tiles, ai.Rpm) = ("", "", 0, 1, 0);
        }
        ai.Id = IdOf(ai);
        lock (_sync)
        {
            var list = Added();
            var at = list.FindIndex(a => a.Id == ai.Id);
            if (at >= 0) (list[at], ai.Queue) = (ai, list[at].Queue);
            else list.Add(ai);
            Write(list);
        }
        return ai;
    }

    // Whether an added AI reads the queue's videos that have a file.
    public void SetQueue(string id, bool on)
    {
        lock (_sync)
        {
            var list = Added();
            var ai = list.FirstOrDefault(a => a.Id == id) ?? throw new InvalidOperationException(Strings.T("This AI is no longer in the list."));
            ai.Queue = on;
            Write(list);
        }
    }

    // Its readings stay in the tests' folders: adding it again brings them back.
    public void Remove(string id)
    {
        lock (_sync)
        {
            var list = Added();
            if (list.RemoveAll(a => a.Id == id) > 0) Write(list);
        }
    }

    // A name safe for a file: the kind (or service) and the model.
    private static string IdOf(TestAi ai)
    {
        var text = (ai.Kind == "api" ? ai.Preset : ai.Kind) + "-" + ai.Model;
        var safe = new string(text.ToLowerInvariant().Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-').ToArray());
        while (safe.Contains("--", StringComparison.Ordinal)) safe = safe.Replace("--", "-", StringComparison.Ordinal);
        return safe.Trim('-');
    }

    // Before the file exists: Claude Code with Sonnet, run by the program. An AI of a service the program no longer knows
    // is left out.
    private List<TestAi> Added()
    {
        if (!File.Exists(_file)) return [new TestAi { Id = "claude-sonnet", Kind = "claude", Model = "sonnet" }];
        try
        {
            return (JsonSerializer.Deserialize<List<TestAi>>(TextFiles.ReadShared(_file), Format) ?? [])
                .Where(a => a.Id.Length > 0 && a.Kind is "claude" or "grok" or "api" && Built.All(b => b.Id != a.Id)
                    && (a.Kind != "api" || AiPreset.Find(a.Preset) != null)).ToList();
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    private void Write(List<TestAi> list) => TextFiles.WriteAtomic(_file, JsonSerializer.Serialize(list, Format), withBom: false);
}
