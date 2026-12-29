using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Publishing;

// The two edits of the recipe (docs\releasing.md) that are only text: "released today" before building the zip, and the start
// of the next cycle. The changes are shown first, written with a copy kept in the program's data, and can be undone.
internal sealed class Cycle
{
    public sealed record Change(string File, string Label, string? Before, string After);
    public sealed record Problem(string File, string Label);
    private sealed record Written(string Path, bool Existed, string HashAfter);

    private readonly string _project;
    private readonly Dictionary<string, string> _files = new(StringComparer.OrdinalIgnoreCase);
    public List<Change> Changes { get; } = [];
    public List<Problem> Problems { get; } = [];

    private Cycle(string project) => _project = project;

    private const string Claude = "CLAUDE.md";
    private const string Checklist = "CHECKLIST.md";
    private static readonly string Csproj = Path.Combine("Launcher", "SteambirdsLauncher.csproj");
    private static readonly string Pending = Path.Combine("docs", "notes", "pending-notes.md");

    private static string Notes(string kind, string version) => Path.Combine("docs", "notes", kind + "-notes-" + version + ".md");

    private const string StatusLine = @"^\*\*Status:[^*\r\n]*\*\*";
    private const string VersionLine = @"^- Version: launcher \*\*[\d.]+, [^*\r\n]+\*\* \([^\r\n]*?\),(?=\r?$)";
    private const string ChecklistStatus = @"^\*\*Status on \d\d/\d\d/\d{4}\*\* — launcher \*\*[\d.]+\*\* (?:in progress|closed \d\d/\d\d/\d{4})";

    // The lines a date takes over, kept when the version was still in progress, so taking the date off puts them back exactly.
    public Dictionary<string, string>? Undated { get; private set; }
    private IReadOnlyDictionary<string, string>? _originals;   // while taking the date off

    private static string Dmy(DateTime day) => day.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    // "Put today's date" (or the day you choose): both notes released, and the version lines of CLAUDE.md and CHECKLIST.md
    // closed. The review dates are today's: that is when the lines changed.
    public static Cycle Date(AppPaths paths, string version, DateTime release, DateTime today)
    {
        var cycle = new Cycle(paths.Project);
        var (day, now) = (Dmy(release), Dmy(today));
        var inProgress = Regex.IsMatch(cycle.Read(Claude) ?? "", @"^- Version: launcher \*\*[\d.]+, in progress\*\*", RegexOptions.Multiline);
        foreach (var kind in new[] { "update", "release" })
            cycle.Replace(Notes(kind, version), JobItem.K("The status line"), StatusLine, _ => $"**Status: released ({day}).**");
        cycle.Replace(Claude, JobItem.K("The version line"), VersionLine,
            _ => $"- Version: launcher **{version}, closed** ({day}, and published once `gh release view {version}` finds it),");
        cycle.NotesSentence(version, now, closed: true);
        cycle.RulesSentence(version, now, "closed");
        cycle.Replace(Checklist, JobItem.K("The status line"), ChecklistStatus, _ => $"**Status on {now}** — launcher **{version}** closed {day}");
        if (inProgress) cycle.Undated = cycle.Changes.ToDictionary(c => Spot(c.File, c.Label), c => c.Before ?? "");
        return cycle;
    }

    // The date taken off again (put by mistake, or the release moved): the lines as they were (`before`), else written anew as
    // not released, the version in progress since `started`.
    public static Cycle Undate(AppPaths paths, string version, IReadOnlyDictionary<string, string>? before, string started, DateTime today)
    {
        var cycle = new Cycle(paths.Project) { _originals = before };
        var now = Dmy(today);
        foreach (var kind in new[] { "update", "release" })
            cycle.Replace(Notes(kind, version), JobItem.K("The status line"), StatusLine, _ => "**Status: not released.**");
        cycle.Replace(Claude, JobItem.K("The version line"), VersionLine, _ => $"- Version: launcher **{version}, in progress** (started {started}),");
        cycle.NotesSentence(version, now, closed: false);
        cycle.RulesSentence(version, now, "in progress");
        cycle.Replace(Checklist, JobItem.K("The status line"), ChecklistStatus, _ => $"**Status on {now}** — launcher **{version}** in progress");
        return cycle;
    }

    // "Start next cycle": the launcher's version, two new notes with what waited in pending-notes.md, and the version lines.
    public static Cycle Next(AppPaths paths, string version, string next, DateTime today)
    {
        if (!Regex.IsMatch(next, @"^\d+\.\d+\.\d+$") || (Version.TryParse(version, out var now) && Version.Parse(next) <= now))
            throw new InvalidOperationException(string.Format(Strings.T("The next version has to be newer than {0}, like 1.2.3."), version));
        var cycle = new Cycle(paths.Project);
        var day = Dmy(today);
        var client = Regex.Match(cycle.Read(Claude) ?? "", @"client build \*\*(?<v>[\d.]+)\*\*") is { Success: true } c ? c.Groups["v"].Value : "201219.1413";
        var plugin = Regex.Match(cycle.Read(Path.Combine("QuieterPlugin", "QuieterPlugin.cs")) ?? "", "\\bVersion\\s*=\\s*\"(?<v>[\\d.]+)\"")
            is { Success: true } p ? p.Groups["v"].Value : "?";
        // Published without "Put today's date" first: the new cycle does not leave the old notes "not released".
        foreach (var kind in new[] { "update", "release" })
            if (Regex.IsMatch(cycle.Read(Notes(kind, version)) ?? "", @"^\*\*Status: not released", RegexOptions.Multiline))
                cycle.Replace(Notes(kind, version), JobItem.K("The status line"), @"^\*\*Status:[^*\r\n]*\*\*", _ => $"**Status: released ({day}).**");
        var released = Regex.Match(cycle.Read(Notes("update", version)) ?? "", @"^\*\*Status: released \((?<d>[\d/]+)\)", RegexOptions.Multiline)
            is { Success: true } r ? r.Groups["d"].Value : day;
        var pending = cycle.TakePending();

        cycle.Replace(Csproj, JobItem.K("The launcher's version"), @"<Version>\s*[\d.]+\s*</Version>", _ => $"<Version>{next}</Version>");

        var waiting = pending.Count == 0 ? "" : string.Join("\r\n", pending) + "\r\n\r\n";
        cycle.New(Notes("update", next), JobItem.K("A new full log"),
            $"# Steambirds Alliance Revive {next}\r\n\r\n**Status: not released.** English notes for GitHub: `release-notes-{next}.md`.\r\n\r\n" +
            $"Base: {version} ({released}). Client **{client}**. Steambirds Quieter **{plugin}**.\r\n" +
            (pending.Count == 0 ? "" : $"\r\n## Changes noted since {version}\r\n\r\n{string.Join("\r\n", pending)}\r\n"));
        cycle.New(Notes("release", next), JobItem.K("A new text for GitHub"),
            $"# Steambirds Alliance Revive {next}\r\n\r\n**Status: not released.** English notes for GitHub. Full log: `docs/notes/update-notes-{next}.md`.\r\n\r\n" +
            $"On top of {version}. Client **{client}**. Plugin **Steambirds Quieter {plugin}**.\r\n\r\n" +
            (pending.Count == 0 ? "" : $"## Still to be written in players' words\r\n\r\n{waiting}") +
            $"## Updating from {version}\r\n\r\nThe update brings the release's maps, enemy AI, formations, rooms and loot tables. If you changed " +
            "one of them, your copy goes to `server\\_backup\\update-<date>`. Your own files, accounts and settings stay.\r\n");

        cycle.Replace(Claude, JobItem.K("The version line"), @"^- Version: launcher \*\*[\d.]+, [^*\r\n]+\*\* \([^\r\n]*?\),(?=\r?$)",
            _ => $"- Version: launcher **{next}, in progress** (started {day}),");
        cycle.Replace(Claude, JobItem.K("The plugin's version"), @"Steambirds Quieter plugin \*\*[\d.]+\*\*, client build", _ => $"Steambirds Quieter plugin **{plugin}**, client build");
        cycle.NotesSentence(next, day, closed: false);
        cycle.RulesSentence(next, day, "in progress");
        cycle.Replace(Checklist, JobItem.K("The status line"),
            @"^\*\*Status on \d\d/\d\d/\d{4}\*\* — launcher \*\*[\d.]+\*\* (?:in progress|closed \d\d/\d\d/\d{4}), Steambirds Quieter plugin \*\*[\d.]+\*\*",
            _ => $"**Status on {day}** — launcher **{next}** in progress, Steambirds Quieter plugin **{plugin}**");
        cycle.Replace(Checklist, JobItem.K("The notes' names"), @"Its notes are `docs\\notes\\update-notes-[\d.]+\.md` and `release-notes-[\d.]+\.md`",
            _ => $"Its notes are `docs\\notes\\update-notes-{next}.md` and `release-notes-{next}.md`");
        return cycle;
    }

    // "Its notes are ... *(reviewed d)*" in "Where things stand" of CLAUDE.md.
    private void NotesSentence(string version, string day, bool closed) => Replace(Claude, JobItem.K("The sentence about the notes"),
        @"Its notes are `docs/notes/update-notes-[\d.]+\.md` and `release-notes-[\d.]+\.md`\.(?: The next change to the game starts the next cycle\r?\n\s*\(`docs/releasing\.md`\)\.)? \*\(reviewed \d\d/\d\d/\d{4}\)\*",
        _ => $"Its notes are `docs/notes/update-notes-{version}.md` and `release-notes-{version}.md`." +
             (closed ? $" The next change to the game starts the next cycle{(Read(Claude)!.Contains("\r\n") ? "\r\n" : "\n")}  (`docs/releasing.md`)." : "") +
             $" *(reviewed {day})*");

    // "... at the start of a cycle: X is in progress" in the rules of CLAUDE.md, with the review date of that paragraph.
    private void RulesSentence(string version, string day, string state) => Replace(Claude, JobItem.K("The rule about notes"),
        @"cycle: [\d.]+ is (?:closed|in progress)(?<rest>\r?\n[^\r\n]*?\*\(reviewed )\d\d/\d\d/\d{4}\)\*",
        m => $"cycle: {version} is {state}{m.Groups["rest"].Value}{day})*");

    private string? Read(string file)
    {
        if (_files.TryGetValue(file, out var text)) return text;
        var path = Path.Combine(_project, file);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    private static string Spot(string file, string label) => file + "|" + label;

    private void Replace(string file, string label, string pattern, Func<Match, string> replacement)
    {
        var text = Read(file);
        var match = text == null ? null : Regex.Match(text, pattern, RegexOptions.Multiline);
        if (match is not { Success: true })
        {
            Problems.Add(new Problem(file.Replace('\\', '/'), label));
            return;
        }
        var to = _originals?.GetValueOrDefault(Spot(file.Replace('\\', '/'), label)) is { Length: > 0 } original ? original : replacement(match);
        if (to == match.Value) return;
        Changes.Add(new Change(file.Replace('\\', '/'), label, match.Value, to));
        _files[file] = text![..match.Index] + to + text[(match.Index + match.Length)..];
    }

    private void New(string file, string label, string content)
    {
        if (File.Exists(Path.Combine(_project, file)))
        {
            Problems.Add(new Problem(file.Replace('\\', '/'), JobItem.K("It is already there: it was not replaced")));
            return;
        }
        Changes.Add(new Change(file.Replace('\\', '/'), label, null, content));
        _files[file] = content;
    }

    // The list items of pending-notes.md (with their continuation lines), taken out of it.
    private List<string> TakePending()
    {
        var text = Read(Pending);
        if (text == null) return [];
        var newline = text.Contains("\r\n") ? "\r\n" : "\n";
        var kept = new List<string>();
        var taken = new List<string>();
        var inItem = false;
        foreach (var line in text.Split('\n').Select(l => l.TrimEnd('\r')))
        {
            inItem = line.StartsWith("- ", StringComparison.Ordinal) || (inItem && line.Length > 0 && char.IsWhiteSpace(line[0]));
            if (inItem) taken.Add(Regex.Replace(line, @"\s*<!--.*?-->", ""));
            else kept.Add(line);
        }
        if (taken.Count == 0) return [];
        while (kept.Count > 0 && kept[^1].Length == 0) kept.RemoveAt(kept.Count - 1);
        Changes.Add(new Change(Pending.Replace('\\', '/'), JobItem.K("The lines that waited move to the new notes"), string.Join("\n", taken), ""));
        _files[Pending] = string.Join(newline, kept) + newline;
        return taken;
    }

    // ------------------------------------------------------------------ writing and undoing

    private static string Backups(AppPaths paths) => Path.Combine(paths.Data, "publish", "backups");

    // Writes the planned files; returns the stamp that undoes it.
    public string Apply(AppPaths paths)
    {
        if (_files.Count == 0) throw new InvalidOperationException(Strings.T("There is nothing to change."));
        var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        var folder = Path.Combine(Backups(paths), stamp);
        Directory.CreateDirectory(folder);
        var written = new List<Written>();
        var index = 0;
        foreach (var (file, content) in _files)
        {
            var path = Path.Combine(_project, file);
            var existed = File.Exists(path);
            var bom = false;
            if (existed)
            {
                var bytes = File.ReadAllBytes(path);
                bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                File.WriteAllBytes(Path.Combine(folder, index.ToString()), bytes);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content, new UTF8Encoding(bom));
            written.Add(new Written(file, existed, Hash(path)));
            index++;
        }
        File.WriteAllText(Path.Combine(folder, "files.json"), JsonSerializer.Serialize(written));
        return stamp;
    }

    public static void Undo(AppPaths paths, string stamp)
    {
        if (!Regex.IsMatch(stamp, @"^\d{8}-\d{6}$")) throw new InvalidOperationException("Unknown change.");
        var folder = Path.Combine(Backups(paths), stamp);
        var written = JsonSerializer.Deserialize<List<Written>>(File.ReadAllText(Path.Combine(folder, "files.json"))) ?? [];
        var changed = written.Where(w => !File.Exists(Path.Combine(paths.Project, w.Path)) || Hash(Path.Combine(paths.Project, w.Path)) != w.HashAfter)
            .Select(w => w.Path).ToList();
        if (changed.Count > 0)
            throw new InvalidOperationException(string.Format(Strings.T("Changed since then, so nothing was undone: {0}"), string.Join(", ", changed)));
        for (var i = 0; i < written.Count; i++)
        {
            var path = Path.Combine(paths.Project, written[i].Path);
            if (written[i].Existed) File.Copy(Path.Combine(folder, i.ToString()), path, true);
            else File.Delete(path);
        }
        Directory.Delete(folder, true);
    }

    private static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)));
}
