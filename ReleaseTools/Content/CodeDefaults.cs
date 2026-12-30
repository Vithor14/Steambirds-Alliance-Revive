using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// What a settings file that lacks a key gets, read from the server's source on each report, so it is never stale:
//  - the "new keys" blocks that write a key into an older file (NetworkFileKeys.AddMissing and the enemies keys of
//    WorldFileEnsure): the host who updates gets that value in the file;
//  - else the initializer of the property the file is read into (ProgressionSettings.DeathItemWear and friends), or the
//    type's default. Anything this cannot follow is "unknown", never a guess.
internal sealed class CodeDefaults
{
    // the class each settings file is read into (JsonSerializer.Deserialize<...>)
    private static readonly Dictionary<string, string> Roots = new(StringComparer.OrdinalIgnoreCase)
    {
        ["progression.json"] = "ProgressionSettings", ["items.json"] = "ItemSettings", ["world.json"] = "WorldSettings",
        ["dungeons.json"] = "CatalogFile", ["enemies.json"] = "EnemiesConfig", ["quests.json"] = "QuestSettings",
        ["stores.json"] = "StoreSettings", ["social.json"] = "SocialSettings", ["network.json"] = "ServerNetworkSettings",
        ["crafting.json"] = "CraftingSettings", ["death-clips.json"] = "DeathClipSettings",
    };

    private sealed record Property(string Name, string Type, string? Initial, string Class, string File);

    private readonly Dictionary<string, List<(string File, List<Property> Properties)>> _classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _constants = new(StringComparer.Ordinal);   // "Class.Name" -> expression
    private readonly Dictionary<(string File, string Name), string> _declared = new();       // the same, by file
    private readonly Dictionary<string, Dictionary<string, string>> _written = new(StringComparer.OrdinalIgnoreCase);   // file -> key path -> raw
    private readonly List<string> _strings = new();

    // Reading the sources takes a third of a second: the last reading stands while no .cs file changed.
    private sealed record Reading(string Stamp, CodeDefaults Code);
    private static Reading? _last;

    public static CodeDefaults Read(string project)
    {
        var files = new List<FileInfo>();
        foreach (var folder in new[] { "Server", "Shared" })
        {
            var root = new DirectoryInfo(Path.Combine(project, folder));
            if (!root.Exists) continue;
            files.AddRange(root.EnumerateFiles("*.cs", SearchOption.AllDirectories)
                .Where(f => !f.FullName.Contains("\\obj\\") && !f.FullName.Contains("\\bin\\")));
        }
        var stamp = string.Concat(files.Select(f => f.FullName + f.Length + ":" + f.LastWriteTimeUtc.Ticks + "|"));
        if (_last is { } last && last.Stamp == stamp) return last.Code;

        var code = new CodeDefaults();
        var sources = new List<(string File, string Text)>();
        foreach (var file in files)
        {
            try { sources.Add((file.FullName.Replace('\\', '/'), code.Skeleton(TextFiles.ReadShared(file.FullName)))); }
            catch (IOException) { }
        }
        foreach (var (file, text) in sources) code.Classes(file, text);
        foreach (var (file, text) in sources) code.Written(file, text);
        _last = new Reading(stamp, code);
        return code;
    }

    // What the key gets when the file lacks it, as JSON text; null when the code does not say. "Written" says it comes from a
    // new-keys block (an older file gets it written in), not from a property.
    public string? Value(string file, IReadOnlyList<string> path, out bool written)
    {
        written = false;
        var key = string.Join('.', path);
        if (_written.TryGetValue(file, out var keys) && keys.TryGetValue(key, out var raw))
        {
            written = true;
            return raw;
        }
        if (!Roots.TryGetValue(file, out var type)) return null;
        string? source = null;
        for (var i = 0; i < path.Count; i++)
        {
            var property = Find(type, path[i], source);
            if (property == null) return null;
            if (i == path.Count - 1)
                return property.Initial != null ? Literal(property.Initial, property.Class, 0) : TypeDefault(property.Type);
            type = property.Type.TrimEnd('?');
            type = type[(type.LastIndexOf('.') + 1)..];
            source = property.File;
        }
        return null;
    }

    private Property? Find(string type, string key, string? near)
    {
        if (!_classes.TryGetValue(type, out var declarations)) return null;
        // a name used by two classes (FileBody...): the one in the same file as the parent wins
        foreach (var declaration in declarations.OrderByDescending(d => d.File == near))
        {
            var found = declaration.Properties.FirstOrDefault(p => p.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (found != null) return found;
        }
        return null;
    }

    private string? Literal(string expression, string type, int depth)
    {
        var e = expression.Trim();
        if (depth > 4) return null;
        if (e is "true" or "false") return e;
        var number = Regex.Match(e, @"^(-?\d[\d_]*(\.\d+)?)[fFdDmMlLuU]?$");
        if (number.Success)
            return decimal.TryParse(number.Groups[1].Value.Replace("_", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var n)
                ? n.ToString(CultureInfo.InvariantCulture) : null;
        var text = Regex.Match(e, "^§(\\d+)§$");
        if (text.Success) return JsoncFile.FormatString(_strings[int.Parse(text.Groups[1].Value)]);
        if (!Regex.IsMatch(e, @"^[A-Za-z_][\w.]*$")) return null;
        var parts = e.Split('.');
        var name = parts.Length > 1 ? parts[^2] + "." + parts[^1] : type + "." + e;
        return _constants.TryGetValue(name, out var next) ? Literal(next, name[..name.IndexOf('.')], depth + 1) : null;
    }

    private static string? TypeDefault(string type) => type switch
    {
        "bool" => "false",
        "int" or "float" or "double" or "long" or "decimal" or "short" or "byte" or "uint" => "0",
        _ => null,
    };

    // The source without comments, each string replaced by §n§ (its text kept in _strings), so braces and keywords inside
    // strings and comments never count.
    private string Skeleton(string s)
    {
        var result = new StringBuilder(s.Length);
        var i = 0;
        while (i < s.Length)
        {
            var c = s[i];
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '/')
            {
                while (i < s.Length && s[i] != '\n') i++;
                continue;
            }
            if (c == '/' && i + 1 < s.Length && s[i + 1] == '*')
            {
                var end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                i = end < 0 ? s.Length : end + 2;
                continue;
            }
            if (c == '\'')
            {
                var j = i + 1;
                while (j < s.Length && s[j] != '\'') j += s[j] == '\\' ? 2 : 1;
                result.Append("' '");
                i = j + 1;
                continue;
            }
            var start = i;
            while (start < s.Length && s[start] is '$' or '@') start++;
            if (start < s.Length && s[start] == '"')
            {
                var verbatim = s[i..start].Contains('@');
                string value;
                if (start + 2 < s.Length && s[start + 1] == '"' && s[start + 2] == '"')
                {
                    var quotes = 3;
                    while (start + quotes < s.Length && s[start + quotes] == '"') quotes++;
                    var end = s.IndexOf(new string('"', quotes), start + quotes, StringComparison.Ordinal);
                    if (end < 0) break;
                    value = s[(start + quotes)..end];
                    i = end + quotes;
                }
                else
                {
                    var j = start + 1;
                    var text = new StringBuilder();
                    while (j < s.Length)
                    {
                        if (verbatim && s[j] == '"' && j + 1 < s.Length && s[j + 1] == '"') { text.Append('"'); j += 2; continue; }
                        if (s[j] == '"') break;
                        if (!verbatim && s[j] == '\\' && j + 1 < s.Length) { text.Append(s[j + 1] switch { 'n' => '\n', 't' => '\t', 'r' => '\r', var x => x }); j += 2; continue; }
                        text.Append(s[j++]);
                    }
                    value = text.ToString();
                    i = j + 1;
                }
                result.Append('§').Append(_strings.Count).Append('§');
                _strings.Add(value);
                continue;
            }
            result.Append(c);
            i++;
        }
        return result.ToString();
    }

    private void Classes(string file, string text)
    {
        var found = new List<(string Name, int Open, int Close)>();
        foreach (Match m in Regex.Matches(text, @"\b(?:class|record|struct)\s+(\w+)"))
        {
            var open = text.IndexOf('{', m.Index);
            var semicolon = text.IndexOf(';', m.Index);
            if (open < 0 || (semicolon >= 0 && semicolon < open)) continue;
            var depth = 0;
            var close = open;
            for (; close < text.Length; close++)
            {
                if (text[close] == '{') depth++;
                else if (text[close] == '}' && --depth == 0) break;
            }
            found.Add((m.Groups[1].Value, open, close));
        }
        foreach (var (name, open, close) in found)
        {
            // the body without the classes declared inside it
            var body = new StringBuilder(text[(open + 1)..Math.Min(close, text.Length)]);
            foreach (var inner in found.Where(c => c.Open > open && c.Close < close))
                for (var i = inner.Open + 1; i < inner.Close; i++) body[i - open - 1] = ' ';
            var own = body.ToString();
            var properties = new List<Property>();
            foreach (Match p in Regex.Matches(own,
                @"(?:\[JsonPropertyName\(\s*§(?<json>\d+)§\s*\)\]\s*)?(?:\[[^\]]*\]\s*)*public\s+(?:(?:required|new|virtual|override)\s+)*(?<type>[\w.]+(?:\s*<[^{}()=;]*>)?(?:\[\])?\??)\s+(?<name>\w+)\s*\{\s*get;\s*(?:(?:private|internal|protected)\s+)?(?:set|init)\s*;\s*\}(?:\s*=\s*(?<initial>[^;]+);)?"))
            {
                var json = p.Groups["json"].Success ? _strings[int.Parse(p.Groups["json"].Value)] : p.Groups["name"].Value;
                properties.Add(new Property(json, p.Groups["type"].Value.Replace(" ", ""), p.Groups["initial"].Success ? p.Groups["initial"].Value : null, name, file));
            }
            foreach (Match k in Regex.Matches(own, @"\b(?:const|static\s+readonly)\s+[\w.?]+\s+(\w+)\s*=\s*([^;]+);"))
            {
                _constants[name + "." + k.Groups[1].Value] = k.Groups[2].Value;
                _declared[(file, k.Groups[1].Value)] = k.Groups[2].Value;
            }
            if (!_classes.TryGetValue(name, out var list)) _classes[name] = list = new();
            list.Add((file, properties));
        }
    }

    // "NetworkFileKeys.AddMissing(path, X, log, "WORLD")" writes every key of the block X into an older world.json.
    private void Written(string file, string text)
    {
        foreach (Match m in Regex.Matches(text, @"NetworkFileKeys\.AddMissing\(\s*\w+\s*,\s*([\w.]+)\s*,\s*\w+\s*,\s*§(\d+)§\s*\)"))
        {
            var target = _strings[int.Parse(m.Groups[2].Value)].ToLowerInvariant() + ".json";
            var name = m.Groups[1].Value;
            // "Snippet" is declared in the same file as the call; "CarrierDropRules.Snippet" in its class
            var expression = name.Contains('.')
                ? _constants.GetValueOrDefault(name)
                : _declared.GetValueOrDefault((file, name));
            if (expression == null) continue;
            var found = Regex.Match(expression.Trim(), "^§(\\d+)§$");
            if (!found.Success) continue;
            using var block = Jsonc.Parse(_strings[int.Parse(found.Groups[1].Value)]);
            if (block == null) continue;
            foreach (var (key, value) in Jsonc.Flatten(block.RootElement)) Add(target, key, value);
        }
        // the keys of the enemies object that WorldFileEnsure writes one by one
        foreach (Match m in Regex.Matches(text, @"InsertEnemiesKey\(\s*path\s*,\s*§(\d+)§\s*,\s*§(\d+)§"))
            Add("world.json", "enemies." + _strings[int.Parse(m.Groups[1].Value)], _strings[int.Parse(m.Groups[2].Value)]);
    }

    private void Add(string file, string key, string raw)
    {
        if (!_written.TryGetValue(file, out var keys)) _written[file] = keys = new(StringComparer.OrdinalIgnoreCase);
        keys.TryAdd(key, raw);
    }
}
