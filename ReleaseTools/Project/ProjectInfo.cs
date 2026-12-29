using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools;

// Where the project stands: version, git, and whether the testing copy is older than the project.
internal static class ProjectInfo
{
    // Sources of the testing copy, and the folders in them the build makes or the program writes.
    private static readonly string[] SourceFolders = ["Server", "Launcher", "Shared", "QuieterPlugin", "ExportPlugin", "GameFiles"];
    private static readonly HashSet<string> Generated = new(StringComparer.OrdinalIgnoreCase)
    {
        "bin", "obj", ".vs", "dist", "build", "data", "catalog", "accounts", "logs", "editor-assets", "_backup", "client-uploads", "death-clips",
    };

    public static string Version(string project)
    {
        try
        {
            var csproj = File.ReadAllText(Path.Combine(project, "Launcher", "SteambirdsLauncher.csproj"));
            return Regex.Match(csproj, @"<Version>\s*([^<\s]+)\s*</Version>") is { Success: true } m ? m.Groups[1].Value : "?";
        }
        catch (IOException) { return "?"; }
    }

    public static async Task<object> Read(string project)
    {
        var version = Version(project);
        var branch = await GitCli.Text(project, "rev-parse", "--abbrev-ref", "HEAD");
        var ahead = await GitCli.Text(project, "rev-list", "--count", "origin/main..main");
        var behind = await GitCli.Text(project, "rev-list", "--count", "main..origin/main");
        var status = await GitCli.Text(project, "status", "--porcelain", "--untracked-files=all");
        var lastTag = await LastTag(project);

        return new
        {
            version,
            branch,
            ahead = int.TryParse(ahead, out var a) ? a : (int?)null,
            behind = int.TryParse(behind, out var b) ? b : (int?)null,
            changed = status == null ? (int?)null : status.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length,
            lastTag,
            notes = NotesAfter(project, lastTag),
            test = await Task.Run(() => TestCopy(project)),
        };
    }

    // The newest release tag (x.y.z), or null.
    public static async Task<string?> LastTag(string project)
    {
        var tags = await GitCli.Text(project, "tag", "--list");
        return (tags ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(t => t.Trim())
            .Where(t => Regex.IsMatch(t, @"^\d+\.\d+\.\d+$"))
            .OrderBy(System.Version.Parse)
            .LastOrDefault();
    }

    // The versions with update notes newer than the last release tag.
    private static List<string> NotesAfter(string project, string? lastTag)
    {
        var folder = Path.Combine(project, "docs", "notes");
        if (!Directory.Exists(folder)) return [];
        var floor = lastTag != null ? System.Version.Parse(lastTag) : new System.Version(0, 0, 0);
        return Directory.GetFiles(folder, "update-notes-*.md")
            .Select(f => Regex.Match(Path.GetFileName(f), @"^update-notes-(\d+\.\d+\.\d+)\.md$"))
            .Where(m => m.Success)
            .Select(m => System.Version.Parse(m.Groups[1].Value))
            .Where(v => v > floor)
            .OrderBy(v => v)
            .Select(v => v.ToString())
            .ToList();
    }

    private static object TestCopy(string project)
    {
        var launcher = Path.Combine(project, "Launcher", "dist", "SteambirdsLauncher.exe");
        if (!File.Exists(launcher)) return new { exists = false };
        var builtAt = File.GetLastWriteTimeUtc(launcher);

        DateTime newest = DateTime.MinValue;
        string? newestFile = null;
        int newer = 0;
        foreach (var folder in SourceFolders)
            foreach (var file in Files(new DirectoryInfo(Path.Combine(project, folder))))
            {
                if (file.LastWriteTimeUtc <= builtAt) continue;
                newer++;
                if (file.LastWriteTimeUtc > newest) { newest = file.LastWriteTimeUtc; newestFile = Path.GetRelativePath(project, file.FullName); }
            }
        return new
        {
            exists = true,
            builtAt = builtAt.ToLocalTime(),
            newer,
            newest = newestFile,
            newestAt = newestFile == null ? (DateTime?)null : newest.ToLocalTime(),
        };
    }

    // Every file under a folder, leaving out what the builds and the programs write (the Generated folders above).
    internal static IEnumerable<FileInfo> Files(DirectoryInfo folder)
    {
        if (!folder.Exists) yield break;
        var pending = new Stack<DirectoryInfo>();
        pending.Push(folder);
        while (pending.Count > 0)
        {
            var current = pending.Pop();
            FileSystemInfo[] entries;
            try { entries = current.GetFileSystemInfos(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                if (entry is DirectoryInfo sub) { if (!Generated.Contains(sub.Name)) pending.Push(sub); }
                else if (entry is FileInfo file) yield return file;
            }
        }
    }
}
