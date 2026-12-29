using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// The host settings files of a release are listed by hand in several places; this compares the lists. The release script's
// $hostSettingFiles is what the zip actually carries.
internal static class ReleaseLists
{
    public sealed record Listed(string Name, bool Project, bool Release, bool Launcher, bool Saves, bool Docs, string[] Problems, string? Note);

    public static object Check(string project)
    {
        var script = Read(project, "scripts", "Build launcher release.ps1");
        var release = Quoted(Regex.Match(script, @"\$hostSettingFiles\s*=\s*@\(([^)]*)\)").Groups[1].Value);
        var notDefaults = Quoted(Regex.Match(script, @"\$excludedRootFiles\s*=\s*@\(([^)]*)\)").Groups[1].Value);
        notDefaults.UnionWith(Quoted(Regex.Match(script, @"\$serverRootFiles\s*=\s*@\(([^)]*)\)").Groups[1].Value));

        var launcher = Names(Read(project, "Launcher", "SteambirdsLauncher.csproj"), @"LogicalName=""server-defaults/([^""]+)""");
        var saves = Names(Read(project, "recomplauncher.json"), @"""\{data\}/server/([\w-]+\.json)""");
        var table = Regex.Match(Read(project, "docs", "adding-content-to-the-release.md"), @"(?m)^\|\s*host settings:.*$").Value;
        var docs = Regex.Matches(table.Split('|').Skip(1).FirstOrDefault() ?? "", @"`([\w-]+)`")
            .Select(m => m.Groups[1].Value + ".json").ToHashSet(StringComparer.OrdinalIgnoreCase);

        var server = Path.Combine(project, "Server");
        var present = Directory.Exists(server)
            ? Directory.GetFiles(server, "*.json").Select(Path.GetFileName).Select(n => n!)
                .Where(n => !notDefaults.Contains(n)).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();

        var names = present.Union(release).Union(launcher).Union(docs, StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();
        var files = new List<Listed>();
        foreach (var name in names)
        {
            var row = (project: present.Contains(name), release: release.Contains(name), launcher: launcher.Contains(name),
                saves: saves.Contains(name), docs: docs.Contains(name));
            var problems = new List<string>();
            string? note = null;
            if (row.project && !row.release) problems.Add("Not in the release: the script only warns");
            if (row.release && !row.project) problems.Add("Listed for the release but missing in Server\\");
            if (row.release && !row.saves) problems.Add("RecompLauncher would not keep it as the host's own");
            if (row.release && !row.docs) problems.Add("Missing from the list in the documentation");
            if (row.release && !row.launcher)
            {
                // the Units page has no "reset to defaults"
                if (name.Equals("unit-origins.json", StringComparison.OrdinalIgnoreCase)) note = "No reset in the launcher: probably on purpose";
                else problems.Add("The launcher has no default to reset it to");
            }
            files.Add(new Listed(name, row.project, row.release, row.launcher, row.saves, row.docs, problems.ToArray(), note));
        }
        return new { files, problems = files.Count(f => f.Problems.Length > 0) };
    }

    private static string Read(string project, params string[] path)
    {
        var file = Path.Combine([project, .. path]);
        return File.Exists(file) ? TextFiles.ReadShared(file) : "";
    }

    private static HashSet<string> Quoted(string list) => Names(list, @"""([^""]+)""");

    private static HashSet<string> Names(string text, string pattern) =>
        Regex.Matches(text, pattern).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
