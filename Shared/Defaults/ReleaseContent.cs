using System.Security.Cryptography;

namespace SteambirdsShared;

// The game's content of a release (maps, AI files and formations, procedural rooms, loot tables) reaches the installs that update. Called by
// SettingsDefaults.CopyMissing, so by the launcher, the server and SteambirdsGameFiles.exe, whatever brought the release (the
// launcher's Update button or RecompLauncher).
//
// What the release added, changed or removed is applied in server\:
//   - a new file is created, a file the release changed replaces the one there and a file the release no longer has is deleted;
//   - a file the player changed stays while the release does not change it, and so do the player's own files (never part of a
//     release) and a file they deleted;
//   - a copy goes to server\_backup\update-<time>\ before a file that is not exactly what a release gave is replaced, and before
//     any file is deleted.
// The first run on an install made before this (no versions file yet) cannot tell an old release file from a changed one: every
// file that differs from the release is replaced, its copy in _backup.
//
// What a release gave is in server\defaults-versions.txt: one "<sha256><tab><path>" line per file, line ends and BOM aside.
// The release lists its content in defaults\release-content.txt (Build launcher release.ps1 writes it): an update unpacks over
// the folder, so a file the release dropped is still in defaults\ and only the list says it is gone. Without the list (a package
// put together by hand) every file of defaults\ counts and nothing is deleted.
public static class ReleaseContent
{
    public const string ListFileName = "release-content.txt";
    public const string VersionsFileName = "defaults-versions.txt";
    // In server\: left for the launcher to tell the player where their copies are (TakeNotice).
    private const string NoticeFileName = "update-notice.txt";

    private static readonly string[] Folders = { "maps", "ai", "procedural_dungeons", "loot_tables" };

    public sealed class Changes
    {
        public List<string> Replaced { get; } = new List<string>();
        public List<string> Removed { get; } = new List<string>();
        public List<string> BackedUp { get; } = new List<string>();
        public string BackupFolder { get; set; } = "";
    }

    // name = a path relative to server\ (or to defaults\). The host's file of a procedural dungeon is a setting, not content.
    public static bool IsContent(string name)
    {
        string[] parts = name.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Length > 1 && Folders.Contains(parts[0], StringComparer.OrdinalIgnoreCase)
            && !parts[^1].Equals("_dungeonhost.json", StringComparison.OrdinalIgnoreCase);
    }

    // delivered: the lines of defaults-delivered.txt. New names go to it and to "added"; the ones the release dropped leave it and
    // are returned. created: the files made where there was none. A file that cannot be read or written is left as it is and
    // tried again at the next start.
    public static HashSet<string> Apply(string defaultsFolder, string serverFolder, HashSet<string> delivered, List<string> added,
        List<string> created, Changes changes)
    {
        var dropped = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool listed = File.Exists(Path.Combine(defaultsFolder, ListFileName));
        List<string> release = listed ? ReadList(defaultsFolder) : AllContent(defaultsFolder);

        string record = Path.Combine(serverFolder, VersionsFileName);
        Dictionary<string, string> versions = ReadVersions(record);
        string backup = Path.Combine(serverFolder, "_backup", "update-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));

        foreach (string name in release)
        {
            try
            {
                string source = Path.Combine(defaultsFolder, name);
                string target = Path.Combine(serverFolder, name);
                if (!File.Exists(source)) continue;
                string now = Hash(source);
                versions.TryGetValue(name, out string? before);
                if (!File.Exists(target))
                {
                    // Deleted by the player: it comes back only when the release has changed it since.
                    if (!delivered.Contains(name) || (before != null && before != now))
                    {
                        Copy(source, target);
                        created.Add(name);
                    }
                }
                else
                {
                    string mine = Hash(target);
                    if (mine != now && before != now)
                    {
                        if (mine != before) Backup(target, name, backup, changes);
                        Copy(source, target);
                        changes.Replaced.Add(name);
                    }
                }
                if (delivered.Add(name)) added.Add(name);
                versions[name] = now;
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        // What an earlier release gave and this one no longer has. Only in the folders the list speaks of.
        if (listed && release.Count > 0)
        {
            var current = new HashSet<string>(release, StringComparer.OrdinalIgnoreCase);
            var folders = new HashSet<string>(release.Select(FirstFolder), StringComparer.OrdinalIgnoreCase);
            foreach (string name in delivered.Where(n => IsContent(n) && !current.Contains(n) && folders.Contains(FirstFolder(n))).ToList())
            {
                try
                {
                    string target = Path.Combine(serverFolder, name);
                    if (File.Exists(target))
                    {
                        Backup(target, name, backup, changes);
                        File.Delete(target);
                        changes.Removed.Add(name);
                    }
                    delivered.Remove(name);
                    dropped.Add(name);
                    versions.Remove(name);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        WriteVersions(record, versions);
        if (changes.BackedUp.Count > 0) WriteNotice(serverFolder, changes);
        return dropped;
    }

    // The copies an update made that the player was not told about yet, or null. Reading it takes the notice away.
    public static (int Files, string Folder)? TakeNotice(string serverFolder)
    {
        try
        {
            string notice = Path.Combine(serverFolder, NoticeFileName);
            if (!File.Exists(notice)) return null;
            string[] lines = File.ReadAllLines(notice);
            File.Delete(notice);
            return lines.Length >= 2 && int.TryParse(lines[0], out int files) ? (files, lines[1]) : null;
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static void WriteNotice(string serverFolder, Changes changes)
    {
        try
        {
            File.WriteAllLines(Path.Combine(serverFolder, NoticeFileName), new[] { changes.BackedUp.Count.ToString(), changes.BackupFolder });
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static void Backup(string file, string name, string folder, Changes changes)
    {
        Copy(file, Path.Combine(folder, name));
        changes.BackedUp.Add(name);
        changes.BackupFolder = folder;
    }

    private static void Copy(string source, string target)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: true);
    }

    private static string FirstFolder(string name) => name.Split(Path.DirectorySeparatorChar)[0];

    private static List<string> ReadList(string defaultsFolder) =>
        File.ReadAllLines(Path.Combine(defaultsFolder, ListFileName))
            .Select(line => line.Trim().Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar))
            .Where(name => name.Length > 0 && !name.Contains("..") && !Path.IsPathRooted(name) && IsContent(name))
            .ToList();

    private static List<string> AllContent(string defaultsFolder) =>
        Directory.GetFiles(defaultsFolder, "*", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(defaultsFolder, file))
            .Where(IsContent)
            .ToList();

    private static Dictionary<string, string> ReadVersions(string record)
    {
        var versions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(record)) return versions;
        foreach (string line in File.ReadAllLines(record))
        {
            int tab = line.IndexOf('\t');
            if (tab > 0) versions[line.Substring(tab + 1)] = line.Substring(0, tab);
        }
        return versions;
    }

    private static void WriteVersions(string record, Dictionary<string, string> versions)
    {
        var lines = versions.OrderBy(v => v.Key, StringComparer.OrdinalIgnoreCase).Select(v => v.Value + "\t" + v.Key).ToArray();
        if (File.Exists(record) && File.ReadAllLines(record).SequenceEqual(lines)) return;
        File.WriteAllLines(record, lines);
    }

    // The same text with other line ends or a BOM is the same file.
    private static string Hash(string file)
    {
        byte[] bytes = File.ReadAllBytes(file);
        int start = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        var plain = new byte[bytes.Length - start];
        int length = 0;
        for (int i = start; i < bytes.Length; i++)
        {
            if (bytes[i] == (byte)'\r' && i + 1 < bytes.Length && bytes[i + 1] == (byte)'\n') continue;
            plain[length++] = bytes[i];
        }
        return Convert.ToHexString(SHA256.HashData(plain.AsSpan(0, length)));
    }
}
