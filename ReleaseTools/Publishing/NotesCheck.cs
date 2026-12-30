using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools.Publishing;

// Step 3: the two notes of the version, the lines still waiting in pending-notes.md and the translations (the launcher's and
// Video Analyser's).
internal static class NotesCheck
{
    public const int DiscordLimit = 4096;   // the workflow posts the release text and Discord cuts it there

    public sealed record Note(string File, bool Exists, string? Status, int Length, bool StillToWrite);
    public sealed record Language(string Code, int Done, int Total, int Errors, int Warnings, List<string> Kinds);
    public sealed record Result(Note Release, Note Update, int Limit, List<string> Pending, List<Language> Translations,
        string? TranslationsError, string ReleaseText);

    public static async Task<Result> Read(AppPaths paths, string version)
    {
        var (languages, error) = await Translations(paths);
        var release = Read(paths, "release-notes-" + version + ".md", out var releaseText);
        return new Result(release, Read(paths, "update-notes-" + version + ".md", out _), DiscordLimit, Pending(paths), languages, error, releaseText);
    }

    private static Note Read(AppPaths paths, string name, out string text)
    {
        var file = Path.Combine(paths.Project, "docs", "notes", name);
        text = "";
        if (!File.Exists(file)) return new Note("docs/notes/" + name, false, null, 0, false);
        text = File.ReadAllText(file);
        var status = Regex.Match(text, @"^\*\*Status:\s*(?<status>[^*]+?)\.?\*\*", RegexOptions.Multiline);
        return new Note("docs/notes/" + name, true, status.Success ? status.Groups["status"].Value.Trim() : null, text.Length,
            text.Contains("## Still to be written", StringComparison.Ordinal) || text.Contains("## Changes noted since", StringComparison.Ordinal));
    }

    // The lines of pending-notes.md that wait to move into a version's notes.
    public static List<string> Pending(AppPaths paths)
    {
        var file = Path.Combine(paths.Project, "docs", "notes", "pending-notes.md");
        if (!File.Exists(file)) return [];
        return File.ReadAllLines(file).Where(l => l.StartsWith("- ", StringComparison.Ordinal))
            .Select(l => Regex.Replace(l[2..], "<!--.*?-->", "").Trim()).ToList();
    }

    // tools\check_translations.py, the check of the recipe: "es: 8956 of 8962 texts, 8 errors, 0 warnings" (the launcher's;
    // "Video Analyser es: ..." the analyser's) and each kind of problem.
    private static async Task<(List<Language> Languages, string? Error)> Translations(AppPaths paths)
    {
        var python = ScriptRunner.FindOnPath("python.exe");
        if (python == null || python.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase))
            return ([], Strings.T("Python is not installed, so the translations were not checked."));
        var script = Path.Combine(paths.Project, "tools", "check_translations.py");
        if (!File.Exists(script)) return ([], Strings.T("tools\\check_translations.py is missing."));
        var stamp = await Task.Run(() => Stamp(paths.Project));
        if (_checked is { } before && before.Stamp == stamp) return (before.Languages, null);
        var result = await Processes.Run(python, ["-I", script], paths.Project, TimeSpan.FromSeconds(60),
            environment: new Dictionary<string, string?> { ["PYTHONIOENCODING"] = "utf-8" });

        var languages = new List<Language>();
        foreach (var line in result.Output.Split('\n'))
        {
            var summary = Regex.Match(line, @"^(?<code>(?:Video Analyser )?[\w-]+): (?<done>\d+) of (?<total>\d+) texts, (?<errors>\d+) errors, (?<warnings>\d+) warnings");
            if (summary.Success)
                languages.Add(new Language(summary.Groups["code"].Value, int.Parse(summary.Groups["done"].Value), int.Parse(summary.Groups["total"].Value),
                    int.Parse(summary.Groups["errors"].Value), int.Parse(summary.Groups["warnings"].Value), []));
            else if (languages.Count > 0 && Regex.Match(line, @"^\s{2}(?<title>error|warning), (?<kind>.+): (?<n>\d+)\s*$") is { Success: true } kind)
                languages[^1].Kinds.Add($"{kind.Groups["title"].Value}: {kind.Groups["kind"].Value} ({kind.Groups["n"].Value})");
        }
        if (languages.Count == 0)
            return ([], Strings.T("The translation check did not answer:") + " " + result.Output.Trim().Split('\n').LastOrDefault());
        _checked = (stamp, languages);
        return (languages, null);
    }

    // The check takes seconds: its answer stands while no file it can read changed.
    private static (string Stamp, List<Language> Languages)? _checked;

    private static string Stamp(string project)
    {
        var files = new StringBuilder(project);
        void Add(DirectoryInfo folder)
        {
            if (!folder.Exists) return;
            foreach (var file in folder.EnumerateFiles()) files.Append('|').Append(file.FullName).Append(file.Length).Append(':').Append(file.LastWriteTimeUtc.Ticks);
            // not what a build writes, nor the Release Tools' own data
            foreach (var sub in folder.EnumerateDirectories())
                if (sub.Name is not ("bin" or "obj" or "data")) Add(sub);
        }
        foreach (var folder in new[] { "Launcher/lang", "Launcher/Core", "Shared", "VideoAnalyser", "ReleaseTools", "tools" })
            Add(new DirectoryInfo(Path.Combine(project, folder)));
        return Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(files.ToString())));
    }
}
