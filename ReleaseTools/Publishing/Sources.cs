using System.Security.Cryptography;
using System.Text;

namespace SteambirdsReleaseTools.Publishing;

// What the checks and the release zip are made from: the newest change of it and the list of its files. A run of the checks
// or a zip older than that is out of date.
internal static class Sources
{
    private static readonly string[] Folders = ["Server", "Launcher", "Shared", "QuieterPlugin", "ExportPlugin", "GameFiles"];
    // Files the programs write next to the sources when they run from the project folder: not sources.
    private static readonly HashSet<string> Written = new(StringComparer.OrdinalIgnoreCase)
    {
        "flocks.json", "world-map.json", "world-live.json", "world-enemies.json", "world-enemy-defaults.json", "world-request-result.json",
        "discord.json", "discord-status.json", "server-report.txt", "combat-sim-leaderboard.json", "redeemed-codes.json", "abuse-reports.txt",
    };

    public sealed record Snapshot(DateTime Newest, string NewestFile, string List);

    public static Snapshot Now(string project)
    {
        var files = Folders.SelectMany(folder => ProjectInfo.Files(new DirectoryInfo(Path.Combine(project, folder))))
            .Where(f => !Written.Contains(f.Name))
            .Concat(Extra(project))
            .ToList();
        var newest = files.MaxBy(f => f.LastWriteTimeUtc);
        var names = files.Select(f => Path.GetRelativePath(project, f.FullName)).Order(StringComparer.OrdinalIgnoreCase);
        var list = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\n', names))));
        return new Snapshot(newest?.LastWriteTimeUtc ?? DateTime.MinValue,
            newest == null ? "" : Path.GetRelativePath(project, newest.FullName), list);
    }

    // The notes are built into the launcher, and the release script and the manifest decide what goes into the zip.
    private static IEnumerable<FileInfo> Extra(string project)
    {
        var notes = new DirectoryInfo(Path.Combine(project, "docs", "notes"));
        if (notes.Exists)
            foreach (var file in notes.GetFiles("*-notes-*.md")) yield return file;
        foreach (var name in new[] { "recomplauncher.json", Path.Combine(ScriptCatalog.Folder, "Build launcher release.ps1") })
        {
            var file = new FileInfo(Path.Combine(project, name));
            if (file.Exists) yield return file;
        }
    }
}
