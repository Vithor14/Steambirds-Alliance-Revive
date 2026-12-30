using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// A close look at one unit: a few interesting stretches of the videos, watched at several frames a second with its game
// sheet, to say how it behaves. The plan of the requests and their answers are kept in data\videos\closeups\<unit>.json,
// so it goes on where it stopped.
internal sealed class CloseStretch
{
    public string Video { get; set; } = "";
    public double A { get; set; }
    public double B { get; set; }
}

internal sealed record ClosePhase(double From, double To, string Name, string StartsWhen, string Movement, string Attacks);
internal sealed record CloseAttack(int Gun, string What, int Bullets, double Every, List<double> Times);
internal sealed record CloseMove(double From, double To, string What);
internal sealed record CloseEvent(double At, string What, int Count);
internal sealed record CloseHealth(double At, int Percent);

// What the AI answered for one request.
internal sealed class CloseResult
{
    public string Video { get; set; } = "";
    public double A { get; set; }
    public double B { get; set; }
    public string Overview { get; set; } = "";
    public List<ClosePhase> Phases { get; set; } = [];
    public List<CloseAttack> Attacks { get; set; } = [];
    public List<CloseMove> Movement { get; set; } = [];
    public List<CloseEvent> Summons { get; set; } = [];
    public List<CloseHealth> Health { get; set; } = [];
    public List<CloseEvent> Lines { get; set; } = [];
    public List<string> Changed { get; set; } = [];     // from the original script
    public List<string> Unsure { get; set; } = [];
}

internal sealed class CloseLook
{
    public const int DefaultFps = 3, MaxPart = 120;    // seconds of video in one request

    public string Unit { get; set; } = "";
    public string Model { get; set; } = "helium";
    public int Fps { get; set; } = DefaultFps;
    public string Language { get; set; } = "English";
    public List<CloseStretch> Parts { get; set; } = [];  // one request each
    public List<CloseResult> Results { get; set; } = [];
    public DateTime Asked { get; set; }
    public DateTime? Finished { get; set; }
    public string Error { get; set; } = "";
    public ReadingUsage Usage { get; set; } = new();
    // The report of the run before, kept until this one has watched something: asking again and giving up does not lose it.
    public CloseLook? Earlier { get; set; }

    [JsonIgnore] public CloseLook Shown => Results.Count == 0 && Earlier != null ? Earlier : this;
    [JsonIgnore] public bool Complete => Parts.Count > 0 && Results.Count >= Parts.Count;
    [JsonIgnore] public CloseStretch? Next => Results.Count < Parts.Count ? Parts[Results.Count] : null;

    // The stretches in pieces of at most one request.
    public static List<CloseStretch> Split(IEnumerable<CloseStretch> stretches)
    {
        var parts = new List<CloseStretch>();
        foreach (var s in stretches)
        {
            var length = s.B - s.A;
            var n = Math.Max(1, (int)Math.Ceiling(length / MaxPart));
            for (var i = 0; i < n; i++)
                parts.Add(new CloseStretch { Video = s.Video, A = Math.Round(s.A + length * i / n), B = Math.Round(s.A + length * (i + 1) / n) });
        }
        return parts;
    }

    // What a request is expected to take in: Google counts 280 tokens a frame at high resolution.
    public static long Tokens(double seconds, int fps) => (long)(seconds * fps * 280) + 6000;

    // The answer of the AI. Its times are seconds of the whole video, but some count from the start of the stretch.
    public static CloseResult Parse(string answer, CloseStretch part)
    {
        using var doc = JsonDocument.Parse(answer.Length > 0 ? answer : "{}");
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("overview", out _) && !root.TryGetProperty("phases", out _))
            throw new InvalidOperationException(Strings.T("Google's answer was not the data that was asked."));

        var all = new List<double>();
        foreach (var name in new[] { "phases", "movement" }) foreach (var x in Items(root, name)) all.Add(Seconds(x, "from"));
        foreach (var name in new[] { "summons", "health", "lines" }) foreach (var x in Items(root, name)) all.Add(Seconds(x, "at"));
        all.RemoveAll(t => t < 0);
        var shift = part.A > 1 && all.Count > 0 && all.Min() < part.A - 2 && all.Max() <= part.B - part.A + 2 ? part.A : 0;
        double At(JsonElement e, string name) => Seconds(e, name) is >= 0 and var t ? Math.Round(Math.Clamp(t + shift, part.A, part.B), 1) : part.A;

        return new CloseResult
        {
            Video = part.Video, A = part.A, B = part.B, Overview = Text(root, "overview"),
            Phases = Items(root, "phases").Select(x => new ClosePhase(At(x, "from"), At(x, "to"), Text(x, "name"), Text(x, "starts_when"), Text(x, "movement"), Text(x, "attacks"))).ToList(),
            Attacks = Items(root, "attacks").Select(x => new CloseAttack((int)Math.Round(Number(x, "gun", -1)), Text(x, "what"), (int)Math.Round(Number(x, "bullets", 0)),
                Math.Round(Math.Max(0, Number(x, "every_seconds", 0)), 2),
                x.TryGetProperty("times", out var times) && times.ValueKind == JsonValueKind.Array
                    ? times.EnumerateArray().Select(Seconds).Where(t => t >= 0).Select(t => Math.Round(Math.Clamp(t + shift, part.A, part.B), 1)).Take(12).ToList() : [])).ToList(),
            Movement = Items(root, "movement").Select(x => new CloseMove(At(x, "from"), At(x, "to"), Text(x, "what"))).ToList(),
            Summons = Items(root, "summons").Select(x => new CloseEvent(At(x, "at"), Text(x, "what"), (int)Math.Round(Number(x, "count", 0)))).ToList(),
            Health = Items(root, "health").Select(x => new CloseHealth(At(x, "at"), (int)Math.Clamp(Number(x, "percent", 0), 0, 100))).ToList(),
            Lines = Items(root, "lines").Select(x => new CloseEvent(At(x, "at"), Text(x, "text"), 0)).Where(x => x.What.Length > 0).ToList(),
            Changed = TextList(root, "changed_from_script"), Unsure = TextList(root, "unsure"),
        };
    }

    // The report as text, for the package of Claude Code: title and link of each video given by the caller.
    public string Report(string name, Func<CloseResult, (string Title, string Where)> video)
    {
        var text = new StringBuilder();
        text.Append($"# Close look: {name} ({Unit})\n\n");
        text.Append($"An AI ({(Model == "lite" ? "gemini-3.5-flash-lite" : "gemini-helium")}) watched {Parts.Count} stretch(es) of gameplay at {Fps} frames a second. " +
            "These are observations, not facts: check what changes the fight. Times are seconds of each video.\n");
        foreach (var r in Results)
        {
            var (title, where) = video(r);
            text.Append($"\n## {Prompts.Time(r.A)} to {Prompts.Time(r.B)} of \"{title}\"\n\n{where}\n\n{r.Overview}\n");
            if (r.Phases.Count > 0) text.Append("\n### Phases\n\n" + string.Join("", r.Phases.Select(p =>
                $"- {T(p.From)}–{T(p.To)} **{p.Name}**: starts when {p.StartsWhen}. Movement: {p.Movement}. Attacks: {p.Attacks}\n")));
            if (r.Attacks.Count > 0) text.Append("\n### Attacks\n\n" + string.Join("", r.Attacks.Select(a =>
                $"- {(a.Gun >= 0 ? "gun " + a.Gun : "gun unknown")}: {a.What}" + (a.Bullets > 0 ? $", {a.Bullets} bullets" : "") +
                (a.Every > 0 ? $", every {a.Every.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)} s" : "") +
                (a.Times.Count > 0 ? $" (volleys at {string.Join(", ", a.Times.Select(T))})" : "") + "\n")));
            if (r.Movement.Count > 0) text.Append("\n### Movement\n\n" + string.Join("", r.Movement.Select(m => $"- {T(m.From)}–{T(m.To)}: {m.What}\n")));
            if (r.Summons.Count > 0) text.Append("\n### Summons\n\n" + string.Join("", r.Summons.Select(s => $"- {T(s.At)}: {s.What}{(s.Count > 0 ? $" (x{s.Count})" : "")}\n")));
            if (r.Health.Count > 0) text.Append("\n### Health bar\n\n" + string.Join("", r.Health.Select(h => $"- {T(h.At)}: {h.Percent}%\n")));
            if (r.Lines.Count > 0) text.Append("\n### Lines on screen\n\n" + string.Join("", r.Lines.Select(l => $"- {T(l.At)}: \"{l.What}\"\n")));
            if (r.Changed.Count > 0) text.Append("\n### Different from the original script\n\n" + string.Join("", r.Changed.Select(c => $"- {c}\n")));
            if (r.Unsure.Count > 0) text.Append("\n### Not sure\n\n" + string.Join("", r.Unsure.Select(c => $"- {c}\n")));
        }
        return text.ToString();
    }

    private static string T(double seconds)
    {
        var tenths = (int)Math.Round(seconds * 10);
        return Prompts.Time(tenths / 10) + (tenths % 10 == 0 ? "" : "." + tenths % 10);
    }

    private static IEnumerable<JsonElement> Items(JsonElement root, string name) =>
        root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.Object) : [];

    private static List<string> TextList(JsonElement root, string name) =>
        root.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim()).Where(x => x.Length > 0).ToList()
            : [];

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()!.Trim() : "";

    private static double Number(JsonElement element, string name, double fallback) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : fallback;

    // A time as a number of seconds, or as "01:23.5"; -1 when there is none.
    private static double Seconds(JsonElement element, string name) => element.TryGetProperty(name, out var value) ? Seconds(value) : -1;

    private static double Seconds(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String => Prompts.Seconds(value.GetString()),
        _ => -1,
    };
}

internal sealed class CloseStore
{
    private static readonly JsonSerializerOptions Format = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly string _root;
    private readonly object _sync = new();

    public event Action? Saved;

    public CloseStore(string dataFolder)
    {
        _root = Path.Combine(dataFolder, "videos", "closeups");
        // a report deleted before is only kept for the notice's Undo
        try
        {
            if (Directory.Exists(_root))
                foreach (var old in Directory.EnumerateFiles(_root, "*.deleted")) File.Delete(old);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }

    // Unit ids are letters, digits and underscores: anything else is no unit and no file name.
    public static bool IsId(string unit) => unit.Length > 0 && unit.All(c => char.IsAsciiLetterOrDigit(c) || c == '_');

    private string FileOf(string unit) => Path.Combine(_root, (IsId(unit) ? unit : throw new InvalidOperationException("Not a unit id.")) + ".json");

    public CloseLook? Load(string unit)
    {
        lock (_sync)
        {
            var file = FileOf(unit);
            if (!File.Exists(file)) return null;
            try { return JsonSerializer.Deserialize<CloseLook>(TextFiles.ReadShared(file), Format); }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
        }
    }

    public bool Exists(string unit) => IsId(unit) && File.Exists(FileOf(unit));

    public List<CloseLook> All()
    {
        if (!Directory.Exists(_root)) return [];
        return Directory.EnumerateFiles(_root, "*.json").Select(f => Path.GetFileNameWithoutExtension(f)).Where(IsId)
            .Select(Load).OfType<CloseLook>().ToList();
    }

    public void Save(CloseLook look)
    {
        lock (_sync) TextFiles.WriteAtomic(FileOf(look.Unit), JsonSerializer.Serialize(look, Format), withBom: false);
        Saved?.Invoke();
    }

    // Kept beside the others (one per unit) so the notice's Undo can bring it back.
    public void Delete(string unit)
    {
        lock (_sync) if (File.Exists(FileOf(unit))) File.Move(FileOf(unit), FileOf(unit) + ".deleted", overwrite: true);
    }

    public bool Restore(string unit)
    {
        lock (_sync)
        {
            var kept = FileOf(unit) + ".deleted";
            if (!File.Exists(kept) || File.Exists(FileOf(unit))) return false;
            File.Move(kept, FileOf(unit));
            return true;
        }
    }
}
