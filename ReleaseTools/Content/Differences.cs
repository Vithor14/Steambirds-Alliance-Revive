using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsReleaseTools;

// The Differences screen: the project (Server\), the testing copy (Launcher\dist\server) and the last release (its tag).
// Project against testing copy comes from the build's own content engine; project against release comes from git.
internal sealed partial class Differences
{
    private readonly AppPaths _paths;
    private readonly AppSettings _settings;
    private readonly ContentEngine _engine;
    private readonly GameUnits _units;

    // What the last comparison found, for the actions and the details.
    private Dictionary<string, DiffItem> _test = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, DiffItem> _release = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _atTag = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _blobTexts = new(StringComparer.Ordinal);
    private string? _tag;

    private readonly Setups _setups;

    public Differences(AppPaths paths, AppSettings settings, ContentEngine engine, Setups setups)
    {
        _setups = setups;
        _paths = paths;
        _settings = settings;
        _engine = engine;
        _units = new GameUnits(paths);
    }

    private string ServerFolder => Path.Combine(_paths.Project, "Server");
    private string TestFolder => Path.Combine(_paths.TestCopy, "server");

    // One comparison, choice or undo at a time: a comparison must not read files a choice is writing, and each choice is
    // checked against the last whole list.
    private readonly SemaphoreSlim _turn = new(1, 1);

    private async Task<object> InTurn(Func<Task<object>> work)
    {
        await _turn.WaitAsync();
        try { return await work(); }
        finally { _turn.Release(); }
    }

    public Task<object> Report() => InTurn(Compare);

    private async Task<object> Compare()
    {
        var engineRun = _engine.Report();
        var tag = await ProjectInfo.LastTag(_paths.Project);
        var folders = GitContent.Folders(_paths.Project);
        var current = await GitContent.Current(_paths.Project, folders);
        var atTag = tag == null ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) : await GitContent.AtTag(_paths.Project, tag, folders);
        var engine = await engineRun;

        // The old contents needed: every brain of the release (doubles, families) and what changed or left since.
        var now = current.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var wanted = atTag.Where(p => Kind(p.Key) == "AI" || !now.Contains(p.Key) || !Same(Path.Combine(ServerFolder, p.Key), p.Value))
            .Select(p => p.Value).Where(id => !_blobTexts.ContainsKey(id)).Distinct().ToList();
        foreach (var (id, text) in await GitContent.Texts(_paths.Project, wanted)) _blobTexts[id] = text;

        _tag = tag;
        _atTag = atTag;
        return await Task.Run(() => Assemble(engine, current));
    }

    private object Assemble(EngineReport engine, List<string> current)
    {
        _units.Refresh();
        var context = new Context(this, engine, current);
        var test = new Dictionary<string, DiffItem>(StringComparer.OrdinalIgnoreCase);
        var release = new Dictionary<string, DiffItem>(StringComparer.OrdinalIgnoreCase);

        if (!engine.NoTestCopy)
        {
            foreach (var found in engine.Items ?? [])
                if (found.Shippable && context.FromEngine(found) is { } item) test[item.Rel] = item;
            foreach (var rel in engine.New ?? [])
                test[rel] = context.NewInProject(rel);
            foreach (var text in engine.Texts ?? [])
                if (context.FromText(text) is { } item) test[item.Rel] = item;
        }

        foreach (var rel in current.Concat(_atTag.Keys).Distinct(StringComparer.OrdinalIgnoreCase))
            if (context.FromRelease(rel) is { } item) release[item.Rel] = item;

        context.NameRows(test.Values);
        context.NameRows(release.Values);
        // while a setup is on, a settings file it changed holds test values: it does not go to the project
        var setup = _setups.On();
        foreach (var item in test.Values)
        {
            item.Kept = _settings.DiffKept.TryGetValue(item.Rel, out var signature) && signature == item.Signature;
            if (setup is not { } on || !on.Files.Contains(item.Rel)) continue;
            item.Actions.RemoveAll(a => a is "toProject" or "replaceRemove" or "twinTest");
            item.Warnings.Add(new DiffWarning { Code = "setup", Detail = on.Name });
        }
        _test = test;
        _release = release;

        return new
        {
            at = DateTime.Now,
            tag = _tag,
            testCopy = !engine.NoTestCopy,
            identical = engine.Unchanged,
            pictures = "https://" + GameUnits.PictureHost + "/",
            test = test.Values.ToList(),
            release = release.Values.ToList(),
            doubles = context.Doubles(),
            worldEnemies = (engine.TestOnly ?? []).Contains("world-enemies.json"),
        };
    }

    // A file's hash (the signature of a row) and its git blob ids, as it is and with LF line endings.
    private sealed record Ids(string Hash, string Raw, string Lf);

    private readonly FileCache<Ids> _ids = new();

    private Ids? IdsOf(string file) => _ids.Get(file, f =>
    {
        var bytes = File.ReadAllBytes(f);
        var lf = GitContent.LfOnly(bytes);
        var raw = GitContent.BlobId(bytes);
        return new Ids(Convert.ToHexString(SHA1.HashData(bytes)), raw, lf.Length == bytes.Length ? raw : GitContent.BlobId(lf));
    });

    // Whether the file is this version of git's, line endings aside (git keeps LF).
    private bool Same(string file, string blob)
    {
        try { return IdsOf(file) is { } ids && (ids.Raw == blob || ids.Lf == blob); }
        catch (IOException) { return false; }
    }

    internal static string Kind(string rel)
    {
        if (rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase)) return "text";
        if (rel.StartsWith(@"ai\brains\", StringComparison.OrdinalIgnoreCase)) return "AI";
        if (rel.StartsWith(@"ai\formations\", StringComparison.OrdinalIgnoreCase)) return "formation";
        if (rel.StartsWith(@"ai\behaviors\", StringComparison.OrdinalIgnoreCase)) return "behavior";
        if (rel.StartsWith(@"maps\", StringComparison.OrdinalIgnoreCase)) return "map";
        if (rel.StartsWith(@"procedural_dungeons\", StringComparison.OrdinalIgnoreCase))
            return Path.GetFileName(rel).StartsWith("_dungeon", StringComparison.OrdinalIgnoreCase) ? "dungeon settings" : "room";
        if (rel.StartsWith(@"loot_tables\", StringComparison.OrdinalIgnoreCase)) return "loot table";
        return "settings file";
    }

    private static string TypeOf(string kind) => kind switch
    {
        "AI" or "formation" or "behavior" => "ai",
        "map" => "map",
        "room" or "dungeon settings" => "room",
        "loot table" => "loot",
        "text" => "text",
        _ => "config",
    };

    // ------------------------------------------------------------------ reading a content file

    private sealed record Meta(string Id, string Title, string Description, string Author, string MadeBy, List<string> Units, int? States, bool Valid);

    private static Meta Read(string rel, string? text)
    {
        var id = Path.GetFileNameWithoutExtension(rel);
        if (rel.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            var title = (text ?? "").Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("# "));
            return new Meta(id, title?[2..].Trim() ?? "", "", "", "", [], null, true);
        }
        using var document = Jsonc.Parse(text);
        if (document == null || document.RootElement.ValueKind != JsonValueKind.Object) return new Meta(id, "", "", "", "", [], null, false);
        var root = document.RootElement;
        string Field(string name) => root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
        var units = new List<string>();
        if (root.TryGetProperty("units", out var list) && list.ValueKind == JsonValueKind.Array)
            units.AddRange(list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!));
        else if (root.TryGetProperty("leader", out var leader) && leader.ValueKind == JsonValueKind.Object &&
                 leader.TryGetProperty("unit", out var unit) && unit.ValueKind == JsonValueKind.String)
            units.Add(unit.GetString()!);
        int? states = root.TryGetProperty("states", out var s) && s.ValueKind == JsonValueKind.Array ? s.GetArrayLength() : null;
        var description = Field("description");
        if (description.Length == 0) description = Field("note");
        return new Meta(id, Field("name"), description, Field("author"), Field("madeBy"), units, states, true);
    }

    private static string? ReadFile(string file)
    {
        try { return File.Exists(file) ? TextFiles.ReadShared(file) : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private string Hash(string file)
    {
        try { return IdsOf(file)?.Hash ?? "-"; }
        catch (IOException) { return "?"; }
    }

    private static string Pretty(string id)
    {
        var text = Regex.Replace(id, "^dungeon_", "");
        text = Regex.Replace(text, "_ai$", "");
        return text.Replace('_', ' ');
    }
}
