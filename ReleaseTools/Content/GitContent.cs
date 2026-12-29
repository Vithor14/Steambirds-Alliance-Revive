using System.ComponentModel;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace SteambirdsReleaseTools;

// The content of Server\ as git sees it: now (tracked and new files) and at a release tag.
internal static class GitContent
{
    private static readonly string[] Known = ["maps", "ai", "loot_tables", "procedural_dungeons"];

    // The same folders the content engine ignores (generated from the game or written by the server).
    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
        { "bin", "obj", "Properties", "client-uploads", "death-clips", ".vs", "_backup", "accounts", "maptest", "data", "catalog", "logs" };

    private static readonly HashSet<string> NeverSettings = new(StringComparer.OrdinalIgnoreCase)
        { "appsettings.json", "appsettings.Development.json", "flocks.json", "discord.json", "discord-status.json" };

    // The folders of Server\ whose files are content: the ones without code.
    public static HashSet<string> Folders(string project)
    {
        var folders = new HashSet<string>(Known, StringComparer.OrdinalIgnoreCase);
        var server = Path.Combine(project, "Server");
        if (Directory.Exists(server))
            foreach (var folder in Directory.GetDirectories(server))
            {
                var name = Path.GetFileName(folder);
                if (!Ignored.Contains(name) && !Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories).Any()) folders.Add(name);
            }
        return folders;
    }

    // rel is relative to Server\, with backslashes.
    public static bool IsContent(string rel, HashSet<string> folders)
    {
        var extension = Path.GetExtension(rel);
        bool json = extension.Equals(".json", StringComparison.OrdinalIgnoreCase);
        if (!json && !extension.Equals(".md", StringComparison.OrdinalIgnoreCase)) return false;
        if (rel.Contains("\\_backup\\", StringComparison.OrdinalIgnoreCase)) return false;
        int slash = rel.IndexOf('\\');
        if (slash < 0) return !json || !NeverSettings.Contains(rel);
        return folders.Contains(rel[..slash]);
    }

    // The content files of the working tree (tracked or new, never the ignored ones), relative to Server\.
    public static async Task<List<string>> Current(string project, HashSet<string> folders)
    {
        var (code, output) = await GitCli.Run(project, "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "Server");
        if (code != 0) throw new InvalidOperationException(output);
        return output.Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(Rel).Where(r => r != null && IsContent(r, folders) && File.Exists(Path.Combine(project, "Server", r)))
            .Select(r => r!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    // rel -> blob id, for the content files of a tag.
    public static async Task<Dictionary<string, string>> AtTag(string project, string tag, HashSet<string> folders)
    {
        var (code, output) = await GitCli.Run(project, "ls-tree", "-r", "-z", tag, "--", "Server");
        if (code != 0) throw new InvalidOperationException(output);
        var found = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in output.Split('\0', StringSplitOptions.RemoveEmptyEntries))
        {
            int tab = entry.IndexOf('\t');
            if (tab < 0) continue;
            var head = entry[..tab].Split(' ');
            var rel = Rel(entry[(tab + 1)..]);
            if (head.Length == 3 && head[1] == "blob" && rel != null && IsContent(rel, folders)) found[rel] = head[2];
        }
        return found;
    }

    private static string? Rel(string path) =>
        path.StartsWith("Server/", StringComparison.Ordinal) ? path["Server/".Length..].Replace('/', '\\') : null;

    // Whether these bytes are the blob, line endings aside (git keeps LF).
    public static bool Is(byte[] bytes, string blob)
    {
        if (BlobId(bytes) == blob) return true;
        if (!bytes.Contains((byte)'\r')) return false;
        var lf = new List<byte>(bytes.Length);
        for (int i = 0; i < bytes.Length; i++)
            if (bytes[i] != '\r' || i + 1 >= bytes.Length || bytes[i + 1] != '\n') lf.Add(bytes[i]);
        return BlobId(lf.ToArray()) == blob;
    }

    private static string BlobId(byte[] bytes)
    {
        var head = Encoding.ASCII.GetBytes("blob " + bytes.Length + "\0");
        var all = new byte[head.Length + bytes.Length];
        head.CopyTo(all, 0);
        bytes.CopyTo(all, head.Length);
        return Convert.ToHexString(SHA1.HashData(all)).ToLowerInvariant();
    }

    // The text of many blobs with one git process: id -> text.
    public static async Task<Dictionary<string, string>> Texts(string project, IReadOnlyCollection<string> ids)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ids.Count == 0) return texts;
        var info = new ProcessStartInfo("git")
        {
            WorkingDirectory = project,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
        };
        foreach (var argument in new[] { "--no-optional-locks", "cat-file", "--batch" }) info.ArgumentList.Add(argument);

        byte[] output;
        try
        {
            using var process = Process.Start(info) ?? throw new InvalidOperationException("git did not start");
            var memory = new MemoryStream();
            var reading = process.StandardOutput.BaseStream.CopyToAsync(memory);
            foreach (var id in ids) await process.StandardInput.WriteAsync(id + "\n");
            process.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await reading.WaitAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token);
            output = memory.ToArray();
        }
        catch (Exception ex) when (ex is Win32Exception or IOException or OperationCanceledException)
        {
            throw new InvalidOperationException("git: " + ex.Message);
        }

        // "<id> blob <size>\n<content>\n" for each, or "<id> missing\n".
        int at = 0;
        while (at < output.Length)
        {
            int end = Array.IndexOf(output, (byte)'\n', at);
            if (end < 0) break;
            var head = Encoding.ASCII.GetString(output, at, end - at).Split(' ');
            at = end + 1;
            if (head.Length != 3 || !int.TryParse(head[2], out var size)) continue;
            var text = Encoding.UTF8.GetString(output, at, size);
            texts[head[0]] = text.Length > 0 && text[0] == '\uFEFF' ? text[1..] : text;
            at += size + 1;
        }
        return texts;
    }
}
