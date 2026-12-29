using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsReleaseTools;

// The names of the settings in the window. The launcher's own come first (its SettingLabels, compiled in, and the field
// names of the Open world > Enemies page, read from its source); what the launcher names by page rather than by key is
// named here (SettingNames.Own.cs). Translated by the launcher's pt-BR.json and, for the names written here, the window's.
internal sealed partial class SettingNames
{
    private readonly Dictionary<string, string> _launcher = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (string Title, string Note)> _enemyFields = new(StringComparer.OrdinalIgnoreCase);

    public sealed record Name(string Title, string Note, string[]? Choices, string ValueNote, decimal NoteValue);

    public static SettingNames Load(string project)
    {
        var names = new SettingNames();
        if (Strings.All.Count > 0) try
        {
            using var document = JsonDocument.Parse(TextFiles.ReadShared(Path.Combine(project, "Launcher", "lang", "pt-BR.json")), JsoncFile.ParseOptions);
            foreach (var p in document.RootElement.EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.String && !p.Name.StartsWith('_')) names._launcher[p.Name] = p.Value.GetString()!;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }

        try
        {
            var page = TextFiles.ReadShared(Path.Combine(project, "Launcher", "UI", "WorldEnemiesPage.cs"));
            foreach (Match m in Regex.Matches(page, @"new Field\(""(\w+)"",\s*L\.T\(""((?:[^""\\]|\\.)*)""\),\s*L\.T\(""((?:[^""\\]|\\.)*)""\)"))
                names._enemyFields[m.Groups[1].Value] = (Regex.Unescape(m.Groups[2].Value), Regex.Unescape(m.Groups[3].Value));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { }
        return names;
    }

    private string T(string text) => _launcher.TryGetValue(text, out var found) && found.Length > 0 ? found : Strings.T(text);

    // path: the keys down to the value.
    public Name For(string file, IReadOnlyList<string> path)
    {
        var key = string.Join('.', path);
        var full = file + ":" + key;
        var leaf = path[^1];
        string title = leaf, note = "", valueNote = "";
        string[]? choices = null;
        decimal noteValue = 0;

        // the launcher's labels go by the last key alone: right for a top level key, wrong for "enabled" inside a group
        if (path.Count == 1)
        {
            var info = SettingLabels.For(leaf, file);
            if (info.Title != leaf || info.Description.Length > 0)
            {
                title = T(info.Title);
                note = info.Description.Length > 0 ? T(info.Description) : "";
                choices = info.Choices;
                if (info.ValueNote.Length > 0) (valueNote, noteValue) = (T(info.ValueNote), info.NoteValue);
            }
        }

        if (file == "world.json" && path.Count == 2 && (path[0] == "enemies" || key == "spawn.safeZoneRadius")
            && _enemyFields.TryGetValue(leaf, out var field))
            (title, note) = (T(field.Title), T(field.Note));
        if (Own.TryGetValue(full, out var own))
        {
            title = T(own.Title).TrimEnd(':', ' ');
            if (own.Note.Length > 0) note = T(own.Note);
            choices = own.Choices ?? choices;
        }

        if (path.Count > 1)
        {
            var parts = new List<string>();
            for (int i = 1; i < path.Count; i++)
                parts.Add(Groups.TryGetValue(file + ":" + string.Join('.', path.Take(i)), out var group) ? T(group) : path[i - 1]);
            parts.Add(title);
            title = string.Join(" · ", parts);
        }
        return new Name(title, Short(note), choices, valueNote, noteValue);
    }

    // The first plain paragraph of a help note; a note made only of icon lines is joined without the icons.
    private static string Short(string text)
    {
        var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0 && !l.StartsWith('{') && !l.StartsWith('#')).ToList();
        var plain = lines.Where(l => !l.StartsWith('%')).ToList();
        var pick = plain.Count > 0 ? plain[0] : string.Join(" ", lines.Select(l => Regex.Replace(l, @"^%\s*\S+\s+", "")));
        pick = Regex.Replace(pick, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "");
        return Clip(pick);
    }

    // Whole sentences up to about three lines.
    public static string Clip(string text, int max = 230)
    {
        if (text.Length <= max) return text;
        var ends = Regex.Matches(text, @"[.!?](?=\s)").Select(m => m.Index + 1).Where(i => i <= max).ToList();
        if (ends.Count > 0) return text[..ends[^1]];
        var space = text.LastIndexOf(' ', max);
        return text[..(space > 0 ? space : max)] + "…";
    }
}
