using System.Text.RegularExpressions;

namespace SteambirdsReleaseTools;

// What "Push to GitHub.ps1" would send (it commits everything, git add -A, then pushes main), and what in it looks wrong:
// game files, passwords and keys, big files, forgotten copies. A matched secret is never shown, only the file and the kind.
internal static class PushPreview
{
    private sealed record Entry(string Status, string Path, bool Committed);

    private static readonly Regex GameFile = new(
        @"\.(dll|exe|assets|ress|resource|unity3d|bundle|pak)$|(^|/)(configBinary|portraits_config\.txt|units_config\.txt)$|" +
        @"(^|/)(data|editor-assets|BepInEx|Managed|StreamingAssets|decompilado|decompiled|VersoesAntigas|OldVersions|Assets|Asset ripper)/",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex PlayerFile = new(
        @"(^|/)(discord\.json|discord-status\.json|\.env|accounts/.*|redeemed-codes\.json)$|\.(pem|pfx|p12|key)$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Image = new(@"\.(png|jpe?g|webp|gif|bmp|tga|dds|psd)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Copy = new(@"(-\d+| \(\d+\)| - C.pia| - Copy)\.cs$|\.(bak|orig|rej|tmp|old)$|(^|/)(_backup|_duplicates)/",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly (string Name, Regex Pattern)[] Secrets =
    [
        ("a Discord webhook address", new(@"https://(canary\.|ptb\.)?discord(app)?\.com/api/webhooks/\d{5,}/[\w-]{20,}", RegexOptions.Compiled)),
        ("a Google API key", new(@"AIza[0-9A-Za-z_-]{35}", RegexOptions.Compiled)),
        ("an Anthropic API key", new(@"sk-ant-[0-9A-Za-z_-]{20,}", RegexOptions.Compiled)),
        ("an OpenAI API key", new(@"\bsk-(proj-)?[0-9A-Za-z_-]{32,}", RegexOptions.Compiled)),
        ("a GitHub token", new(@"\b(ghp|gho|ghu|ghs|github_pat)_[0-9A-Za-z_]{30,}", RegexOptions.Compiled)),
        ("a private key", new(@"-----BEGIN [A-Z ]*PRIVATE KEY-----", RegexOptions.Compiled)),
    ];

    public static async Task<object> Build(string project)
    {
        var branch = await GitCli.Text(project, "rev-parse", "--abbrev-ref", "HEAD") ?? "?";
        var (statusCode, status) = await GitCli.Run(project, "status", "--porcelain=v1", "-z", "--untracked-files=all");
        if (statusCode != 0) throw new InvalidOperationException("git status failed: " + status);
        var changed = ParseStatus(status);

        var commits = new List<object>();
        var (logCode, log) = await GitCli.Run(project, "log", "--format=%h%x1f%an%x1f%cs%x1f%s%x1e", "origin/main..HEAD");
        if (logCode == 0)
            foreach (var record in log.Split('\x1e', StringSplitOptions.RemoveEmptyEntries))
            {
                var part = record.Trim('\r', '\n').Split('\x1f');
                if (part.Length == 4) commits.Add(new { hash = part[0], author = part[1], date = part[2], subject = part[3] });
            }

        var (diffCode, diff) = await GitCli.Run(project, "diff", "--name-status", "-z", "origin/main", "HEAD");
        var committed = diffCode == 0 ? ParseNameStatus(diff) : [];

        var warnings = new List<object>();
        var all = changed.Concat(committed.Where(c => changed.All(u => u.Path != c.Path))).ToList();
        foreach (var entry in all.Where(e => e.Status != "deleted"))
            Check(project, entry.Path, warnings);

        return new
        {
            branch,
            commits,
            files = changed.Select(e => new { status = e.Status, path = e.Path, size = SizeOf(project, e.Path) }).ToList(),
            warnings,
        };
    }

    private static void Check(string project, string path, List<object> warnings)
    {
        void Warn(string level, string text) => warnings.Add(new { level, path, text });
        if (PlayerFile.IsMatch(path)) Warn("bad", "a password file or a player's file");
        else if (GameFile.IsMatch(path)) Warn("bad", "looks like a file of the game");
        else if (Image.IsMatch(path) && !path.StartsWith("Branding/", StringComparison.OrdinalIgnoreCase))
            Warn("warn", "a new or changed picture: check it is not from the game");
        if (Copy.IsMatch(path)) Warn("warn", "looks like a forgotten copy or backup");
        if (path.StartsWith(".claude/", StringComparison.OrdinalIgnoreCase)) Warn("warn", "a file of Claude Code's own folder");

        var size = SizeOf(project, path);
        if (size > 5 * 1024 * 1024) Warn("warn", "a large file");
        if (size is > 0 and < 1_500_000 && Text(Path.Combine(project, path)) is { } content)
            foreach (var (name, pattern) in Secrets)
                if (pattern.IsMatch(content)) Warn("bad", "holds what looks like " + name);
    }

    private static string? Text(string file)
    {
        try
        {
            var bytes = File.ReadAllBytes(file);
            if (Array.IndexOf(bytes, (byte)0, 0, Math.Min(bytes.Length, 4096)) >= 0) return null;   // binary
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private static long SizeOf(string project, string path)
    {
        var file = new FileInfo(Path.Combine(project, path));
        try { return file.Exists ? file.Length : 0; }
        catch (IOException) { return 0; }
    }

    // "XY path\0", a rename or a copy followed by "old path\0".
    private static List<Entry> ParseStatus(string output)
    {
        var parts = output.Split('\0');
        var result = new List<Entry>();
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length < 4) continue;
            var code = parts[i][..2];
            var path = parts[i][3..];
            var status = code.Contains('?') || code.Contains('A') ? "new"
                       : code.Contains('D') ? "deleted"
                       : code.Contains('R') ? "renamed" : "changed";
            if (code.Contains('R') || code.Contains('C')) i++;   // the old path
            result.Add(new Entry(status, path, false));
        }
        return result;
    }

    private static List<Entry> ParseNameStatus(string output)
    {
        var parts = output.Split('\0');
        var result = new List<Entry>();
        for (int i = 0; i + 1 < parts.Length; i += 2)
        {
            var code = parts[i];
            if (code.Length == 0) break;
            if (code[0] is 'R' or 'C') i++;   // status, old path, new path
            var path = parts[i + 1];
            var status = code[0] switch { 'A' => "new", 'D' => "deleted", 'R' => "renamed", _ => "changed" };
            result.Add(new Entry(status, path, true));
        }
        return result;
    }
}
