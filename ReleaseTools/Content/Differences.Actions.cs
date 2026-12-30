using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// Doing what was chosen on a row, undoing it, and the key-by-key view of one file.
internal sealed partial class Differences
{
    private sealed record Decision(string rel, string action, string from);

    public Task<object> Apply(List<(string Rel, string Action)> wanted) => InTurn(() => ApplyNow(wanted));

    private async Task<object> ApplyNow(List<(string Rel, string Action)> wanted)
    {
        var decisions = new List<Decision>();
        var kept = new List<string>();
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var folder = Path.Combine(_paths.Data, "undo", stamp);
        foreach (var (rel, action) in wanted)
        {
            if (!_test.TryGetValue(rel, out var item) || !Offered(item, action))
                throw new InvalidOperationException(Strings.T("The files changed since the list was made. Refresh it and choose again:") + " " + rel);
            switch (action)
            {
                case "keep":
                    _settings.DiffKept[rel] = item.Signature;
                    kept.Add(rel);
                    break;
                case "update" or "addKeys":
                    decisions.Add(Update(item, folder));
                    break;
                case "twinProject":
                    // Keep the project's file: yours goes, and the project's comes into the testing copy if it is not there.
                    decisions.Add(new Decision(rel, "removeTest", ""));
                    var other = item.Warnings.First(w => w.Code == "conflict").Rel!;
                    if (!File.Exists(Path.Combine(TestFolder, other))) decisions.Add(new Decision(other, "copyNew", ""));
                    break;
                case "twinTest":
                    decisions.Add(new Decision(rel, "replaceInto", ""));
                    break;
                default:
                    decisions.Add(new Decision(rel, action, ""));
                    break;
            }
        }
        if (kept.Count > 0) _settings.Save();
        if (decisions.Count == 0) return new { undo = (string?)null, kept, changed = 0 };

        var job = new
        {
            backup = Path.Combine(TestFolder, "_backup", stamp),
            journal = Path.Combine(folder, "journal.json"),
            decisions,
        };
        var result = await _engine.Apply(job);
        return new { undo = stamp, kept, changed = result.Changed, skipped = result.Skipped ?? [], why = result.Why ?? [], log = result.Log ?? [] };
    }

    private static bool Offered(DiffItem item, string action) => action switch
    {
        "update" => item.Update,
        "twinProject" or "twinTest" => item.Twin != null,
        _ => item.Actions.Contains(action),
    };

    // What "Update my testing copy" does with one row.
    private Decision Update(DiffItem item, string folder)
    {
        if (item.Status == "onlyProject") return new Decision(item.Rel, "copyNew", "");
        if (item.Status == "removed") return new Decision(item.Rel, "removeTest", "");
        if (item.Actions.Contains("addKeys"))
        {
            var test = File.ReadAllText(Path.Combine(TestFolder, item.Rel));
            var merged = Jsonc.AddMissingKeys(test, File.ReadAllText(Path.Combine(ServerFolder, item.Rel)))
                         ?? throw new InvalidOperationException(Strings.T("The new keys could not be added to {0}. Use the project's file, or add them by hand.").Replace("{0}", item.Rel));
            var file = Path.Combine(folder, "new", item.Rel);
            TextFiles.WriteAtomic(file, merged.Text, withBom: File.ReadAllBytes(Path.Combine(TestFolder, item.Rel)).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }));
            return new Decision(item.Rel, "writeTest", file);
        }
        return new Decision(item.Rel, "useProject", "");
    }

    public Task<object> Undo(string stamp) => InTurn(() => UndoNow(stamp));

    private async Task<object> UndoNow(string stamp)
    {
        if (!Regex.IsMatch(stamp, @"^\d{8}-\d{6}-\d{3}$")) throw new InvalidOperationException("Unknown change.");
        var journal = Path.Combine(_paths.Data, "undo", stamp, "journal.json");
        if (!File.Exists(journal)) throw new InvalidOperationException(Strings.T("Nothing to undo: the record of that change is gone."));
        var result = await _engine.Undo(journal);
        return new { left = result.Left ?? [] };
    }

    public void Unkeep(IEnumerable<string> rels)
    {
        foreach (var rel in rels) _settings.DiffKept.Remove(rel);
        _settings.Save();
    }

    // The keys (or lines) that differ: testing copy or release on the left, project on the right.
    public object Detail(string rel, bool release)
    {
        if (!(release ? _release : _test).ContainsKey(rel)) throw new InvalidOperationException("Refresh the list first.");
        string? before = release
            ? _atTag.TryGetValue(rel, out var blob) ? _blobTexts.GetValueOrDefault(blob) : null
            : ReadFile(Path.Combine(TestFolder, rel));
        var after = ReadFile(Path.Combine(ServerFolder, rel));
        if (before == null || after == null) return new { total = 0, rows = Array.Empty<string?[]>() };

        if (rel.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            using var a = Jsonc.Parse(before);
            using var b = Jsonc.Parse(after);
            if (a == null || b == null) return new { total = 0, rows = Array.Empty<string?[]>(), unreadable = true };
            var rows = Jsonc.Compare(a.RootElement, b.RootElement);
            return new { total = rows.Count, rows = rows.Take(40).Select(r => new[] { r.Key, Clip(r.Before), Clip(r.After) }).ToList() };
        }

        var old = Lines(before);
        var now = Lines(after);
        var gone = old.Except(now).ToList();
        var added = now.Except(old).ToList();
        return new { total = gone.Count + added.Count, lines = added.Take(12).Select(l => new[] { "+", Clip(l) }).Concat(gone.Take(12).Select(l => new[] { "-", Clip(l) })).ToList() };
    }

    private static List<string> Lines(string text) => text.Replace("\r\n", "\n").Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToList();
}
