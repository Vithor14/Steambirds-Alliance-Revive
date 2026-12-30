using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// The Defaults screen: every host setting with what a new install gets (Server\), what the testing copy has, what the
// last release had, and what someone who updates keeps or gets.
internal sealed partial class Defaults(AppPaths paths, Setups setups)
{
    // the host settings files with values a person tunes; unit-origins.json and redeem-codes.json are lists of data
    public static readonly (string File, string Name)[] Groups =
    [
        ("progression.json", "Progression"), ("items.json", "Items and loot"), ("world.json", "Open world"),
        ("dungeons.json", "Dungeons"), ("enemies.json", "Enemies"), ("quests.json", "Quests"), ("stores.json", "Stores"),
        ("social.json", "Social and squads"), ("network.json", "Network and server"), ("crafting.json", "Crafting"),
        ("combatsim.json", "Combat Sim"), ("death-clips.json", "Death clips"),
    ];

    private sealed record Row(string Id, string File, string Key, string Title, string Desc, string Kind, string[]? Choices,
        string ValueNote, decimal? NoteValue, string Value, string? Test, string? Release, bool IsNew, string? Other,
        bool Written, bool Follows, int? Items);

    private string ServerFile(string file) => Path.Combine(paths.Project, "Server", file);
    private string TestFile(string file) => Path.Combine(paths.TestCopy, "server", file);

    public async Task<object> Report()
    {
        var reading = Task.Run(() => CodeDefaults.Read(paths.Project));   // beside git, off the window's thread
        var tag = await ProjectInfo.LastTag(paths.Project);
        var released = await Released(tag);
        var code = await reading;
        var names = SettingNames.Load(paths.Project);
        var rows = new List<Row>();
        var groups = new List<object>();
        var unreadable = new List<string>();
        foreach (var (file, group) in Groups)
        {
            var text = ReadText(ServerFile(file));
            if (text == null) continue;
            var before = rows.Count;
            try
            {
                using var test = Jsonc.Parse(ReadText(TestFile(file)));
                using var release = Jsonc.Parse(released.GetValueOrDefault(file));
                foreach (var (segments, property) in Leaves(text, []))
                    rows.Add(MakeRow(file, segments, property, test, release, released.ContainsKey(file), tag, code, names));
            }
            catch (FormatException) { unreadable.Add(file); }
            groups.Add(new { file, name = group, count = rows.Count - before });
        }
        return new
        {
            tag,
            version = ProjectInfo.Version(paths.Project),
            testCopy = Directory.Exists(Path.Combine(paths.TestCopy, "server")),
            // the AI and formation chosen per biome in your test: not a setting of the release, but it changes what you play
            worldEnemies = File.Exists(TestFile("world-enemies.json")),
            groups,
            settings = rows,
            unreadable,
            setups = setups.View(),
            lists = ReleaseLists.Check(paths.Project),
        };
    }

    private static Row MakeRow(string file, List<string> segments, JsoncProperty property,
        JsonDocument? test, JsonDocument? release, bool inRelease, string? tag, CodeDefaults code, SettingNames names)
    {
        var key = string.Join('.', segments);
        var value = SettingValue.Canonical(property.RawValue) ?? property.RawValue;
        var name = names.For(file, segments);
        var note = name.Note.Length > 0 ? name.Note : SettingNames.Clip(property.Comment.Replace('\n', ' ').Trim());

        var (kind, items) = KindOf(property, value, name.Choices);
        var releaseValue = At(release, segments);
        // a whole file added since the release is copied as it is to the installs that lack it
        var newFile = tag != null && !inRelease;
        var isNew = tag != null && releaseValue == null;

        string? other = null;
        var written = false;
        // an updater gets this very value: a new file is copied whole, and older network.json files get the missing keys
        // from this file
        var follows = newFile || (isNew && file == "network.json");
        if (follows) (other, written) = (value, true);
        else
        {
            var found = code.Value(file, segments, out var fromBlock);
            if (fromBlock || isNew) (other, written) = (SettingValue.Canonical(found), fromBlock);
        }

        return new Row(file + "|" + key, file, key, name.Title, note, kind,
            kind == "choice" ? name.Choices : null,
            name.ValueNote, name.ValueNote.Length > 0 ? name.NoteValue : null,
            value, At(test, segments), releaseValue, isNew, other, written, follows, items);
    }

    // The settings of a file in its order. An object is walked into, except a list kept as an object (many entries of
    // lists or objects, or none), which is one setting. Keys that only explain ("note", "mapsNote") are not settings.
    private static IEnumerable<(List<string> Path, JsoncProperty Property)> Leaves(string text, List<string> prefix)
    {
        foreach (var property in JsoncFile.ReadTopLevel(text))
        {
            if (property.Key.EndsWith("note", StringComparison.OrdinalIgnoreCase)) continue;
            var path = prefix.Append(property.Key).ToList();
            if (property.Kind == JsoncKind.Object)
            {
                var inner = JsoncFile.ReadTopLevel(property.RawValue);
                var list = inner.Count == 0 || (inner.Count > 8 && inner.All(p => p.Kind is JsoncKind.Object or JsoncKind.Array));
                if (!list)
                {
                    foreach (var leaf in Leaves(property.RawValue, path)) yield return leaf;
                    continue;
                }
            }
            yield return (path, property);
        }
    }

    private static (string Kind, int? Items) KindOf(JsoncProperty property, string value, string[]? choices) => property.Kind switch
    {
        JsoncKind.Bool => ("bool", null),
        JsoncKind.Number => ("number", null),
        JsoncKind.String => choices != null && choices.Any(c => JsoncFile.FormatString(c) == value) ? ("choice", null) : ("text", null),
        JsoncKind.Array or JsoncKind.Object => value.Length <= 60 ? ("json", null) : ("long", Count(value)),
        _ => ("json", null),
    };

    private static int Count(string value)
    {
        using var document = Jsonc.Parse(value);
        return document?.RootElement.ValueKind switch
        {
            JsonValueKind.Array => document.RootElement.GetArrayLength(),
            JsonValueKind.Object => document.RootElement.EnumerateObject().Count(),
            _ => 0,
        };
    }

    private static string? At(JsonDocument? document, List<string> path)
    {
        if (document == null) return null;
        var element = document.RootElement;
        foreach (var segment in path)
            if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(segment, out element)) return null;
        return SettingValue.Canonical(element);
    }

    // The settings files of the last release (their names are the key), read from its tag.
    private async Task<Dictionary<string, string>> Released(string? tag)
    {
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (tag == null) return found;
        var files = await GitContent.AtTag(paths.Project, tag, new HashSet<string>());
        var wanted = Groups.Where(g => files.ContainsKey(g.File)).ToList();
        var texts = await GitContent.Texts(paths.Project, wanted.Select(g => files[g.File]).Distinct().ToList());
        foreach (var (file, _) in wanted)
            if (texts.TryGetValue(files[file], out var text)) found[file] = text;
        return found;
    }

    private static string? ReadText(string path)
    {
        if (!File.Exists(path)) return null;
        try { return TextFiles.ReadKeepingBom(path, out _); }
        catch (IOException) { return null; }
    }
}
