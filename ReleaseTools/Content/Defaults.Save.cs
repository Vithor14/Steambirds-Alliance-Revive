using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// Writing changed defaults into Server\ (comments kept), a line in docs\notes\pending-notes.md for them, and undoing it.
internal sealed partial class Defaults
{
    private sealed record Entry(string path, bool existed, string? copy, string? after);
    private sealed record Journal(List<Entry> entries);

    public async Task<object> Save(IReadOnlyList<(string File, string Key, string Literal)> changes)
    {
        if (changes.Count == 0) throw new InvalidOperationException("Nothing to save.");
        var tag = await ProjectInfo.LastTag(paths.Project);
        var released = await Released(tag);
        var writes = new List<(string File, string Path, string Text, bool Bom)>();
        foreach (var group in changes.GroupBy(c => c.File, StringComparer.OrdinalIgnoreCase))
        {
            if (!Groups.Any(g => g.File.Equals(group.Key, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Unknown settings file.");
            var path = ServerFile(group.Key);
            var text = TextFiles.ReadKeepingBom(path, out var bom);
            foreach (var change in group)
            {
                var segments = change.Key.Split('.');
                var current = JsoncEdit.Raw(text, segments) ?? throw new InvalidOperationException(Strings.T("{0} is not in {1} any more.").Replace("{0}", change.Key).Replace("{1}", group.Key));
                var next = SettingValue.Canonical(change.Literal) ?? throw new InvalidOperationException(Strings.T("That is not a valid value:") + " " + change.Literal);
                if (Family(next) != Family(current)) throw new InvalidOperationException(Strings.T("That is not a valid value:") + " " + change.Literal);
                text = JsoncEdit.Set(text, segments, SettingValue.Styled(change.Literal.Trim(), current))!;
            }
            using (var check = Jsonc.Parse(text))
                if (check == null) throw new InvalidOperationException("The result of " + group.Key + " would not be valid JSON.");
            writes.Add((group.Key, path, text, bom));
        }

        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var folder = Path.Combine(paths.Data, "undo", stamp);
        var entries = new List<Entry>();
        foreach (var (file, path, text, bom) in writes)
        {
            var copy = Keep(folder, "Server\\" + file, path);
            TextFiles.WriteAtomic(path, text, bom);
            entries.Add(new Entry(path, true, copy, Hash(path)));
        }
        var notes = Path.Combine(paths.Project, "docs", "notes", "pending-notes.md");
        var notesCopy = Keep(folder, "pending-notes.md", notes);
        var existed = File.Exists(notes);
        foreach (var (file, _, text, _) in writes) Note(notes, file, released.GetValueOrDefault(file), text);
        if (File.Exists(notes)) entries.Add(new Entry(notes, existed, notesCopy, Hash(notes)));
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "journal.json"), JsonSerializer.Serialize(new Journal(entries)));
        return new { undo = stamp, count = changes.Count };
    }

    // Puts back the files of a save; one changed again since is left as it is (and returned).
    public object Undo(string stamp)
    {
        if (!Regex.IsMatch(stamp, @"^\d{8}-\d{6}-\d{3}$")) throw new InvalidOperationException("Unknown change.");
        var file = Path.Combine(paths.Data, "undo", stamp, "journal.json");
        if (!File.Exists(file)) throw new InvalidOperationException(Strings.T("Nothing to undo: the record of that change is gone."));
        var journal = JsonSerializer.Deserialize<Journal>(File.ReadAllText(file))!;
        var left = new List<string>();
        foreach (var entry in journal.entries)
        {
            var now = File.Exists(entry.path) ? Hash(entry.path) : null;
            if (now != entry.after) { left.Add(entry.path); continue; }
            if (!entry.existed) File.Delete(entry.path);
            else if (entry.copy != null) File.Copy(entry.copy, entry.path, true);
        }
        return new { left };
    }

    // bool, number, text, list or object: a change keeps the kind
    private static char Family(string json) => json.Length == 0 ? '?' : json.TrimStart()[0] switch
    {
        't' or 'f' => 'b',
        '"' => 's',
        '[' => 'a',
        '{' => 'o',
        _ => 'n',
    };

    private static string? Keep(string folder, string name, string path)
    {
        if (!File.Exists(path)) return null;
        var copy = Path.Combine(folder, "old", name);
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(path, copy, true);
        return copy;
    }

    // One line per file in pending-notes.md: the keys whose value differs from the last release (the same marks as
    // tools\content_sync.ps1, so either one replaces the other's line).
    private static void Note(string notes, string file, string? released, string text)
    {
        var lines = File.Exists(notes)
            ? File.ReadAllLines(notes).ToList()
            : new List<string>
            {
                "# Waiting for the notes of the next version", "",
                "What changed in the project since the last release notes. A line is added for each file changed in `Server\\`.",
                "At the start of the next cycle these lines move into that version's update notes and release notes",
                "(`docs/releasing.md`) and leave this file.", "",
            };
        var mark = new Regex(@" <!--\w+ " + Regex.Escape(file) + "-->$");
        lines.RemoveAll(l => mark.IsMatch(l));

        using var before = Jsonc.Parse(released);
        using var after = Jsonc.Parse(text);
        if (after != null)
        {
            var keys = before == null ? [] : Jsonc.Compare(before.RootElement, after.RootElement)
                .Where(r => !r.Key.EndsWith("note", StringComparison.OrdinalIgnoreCase) && !SettingValue.Same(r.Before, r.After))
                .Select(r => r.Key).ToList();
            if (before == null)
                lines.Add($"- Added the settings file `{file}`. <!--added {file}-->");
            else if (keys.Count > 0)
            {
                var named = string.Join(", ", keys.Take(8).Select(k => "`" + k + "`")) + (keys.Count > 8 ? $" and {keys.Count - 8} more" : "");
                lines.Add($"- Changed the defaults of {named} in `{file}`. <!--changed {file}-->");
            }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(notes)!);
        File.WriteAllLines(notes, lines);
    }

    private static string Hash(string path) => Convert.ToHexString(SHA1.HashData(File.ReadAllBytes(path)));
}
