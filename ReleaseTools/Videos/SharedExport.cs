using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// The maintainer's program keeps VideoData\ up to date with what it knows, so the next push carries it: the list and the
// analyses of its videos. It only adds and updates, never deletes, and what makes sense on this PC only stays here
// (files, quota, warnings, the words heard in a video). Videos of your own (not on YouTube) are never written.
internal sealed class SharedExport
{
    private readonly string _folder;    // VideoData
    private readonly string _videos;    // data\videos

    public SharedExport(string folder, string data)
    {
        _folder = folder;
        _videos = Path.Combine(data, "videos");
    }

    // How many files changed.
    public int Run(IReadOnlyList<VideoEntry> library)
    {
        var listFile = Path.Combine(_folder, SharedCatalog.ListFile);
        var list = SharedCatalog.Load<SharedList>(_folder, SharedCatalog.ListFile);
        // A list that cannot be read (a merge left marks in it) is not replaced by yours.
        if (list == null && File.Exists(listFile)) return 0;
        list ??= new SharedList();

        var retired = list.Retired.ToHashSet(StringComparer.Ordinal);
        var byId = new Dictionary<string, SharedVideo>(StringComparer.Ordinal);
        foreach (var video in list.Videos) byId.TryAdd(video.Id, video);
        foreach (var video in library.Where(v => YtDlp.IsId(v.Id) && !retired.Contains(v.Id)))
        {
            if (!byId.TryGetValue(video.Id, out var known))
            {
                list.Videos.Add(known = byId[video.Id] = new SharedVideo { Id = video.Id });
            }
            known.Take(video);
        }

        var written = Put(SharedCatalog.ListFile, Text(list));
        foreach (var kind in SharedCatalog.Folders)
        {
            var source = Path.Combine(_videos, kind);
            if (!Directory.Exists(source)) continue;
            foreach (var file in Directory.EnumerateFiles(source, "*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var path = kind + "/" + name + ".json";
                // A close look is kept by unit; the other analyses by video, and only those of the list go.
                if (!SharedCatalog.IsFile(path) || kind != "closeups" && !byId.ContainsKey(name)) continue;
                if (Shared(file, kind) is not { } text) continue;
                var target = SharedCatalog.Full(_folder, path);
                if (File.Exists(target) && SharedCatalog.ContentHash(TextFiles.ReadShared(target)) == SharedCatalog.ContentHash(text)) continue;
                TextFiles.WriteAtomic(target, text, withBom: false);
                written++;
            }
        }
        Index();
        return written;
    }

    // An analysis as everybody gets it, or null when there is nothing to share.
    internal static string? Shared(string file, string kind)
    {
        try
        {
            if (SharedCatalog.Parse(TextFiles.ReadShared(file)) is not { } root) return null;
            foreach (var key in new[] { "usage", "warnings", "error", "earlier" }) root.Remove(key);
            // A close look with nothing watched yet keeps the one shared before.
            if (kind == "closeups" && root["results"] is not System.Text.Json.Nodes.JsonArray { Count: > 0 }) return null;
            return SharedCatalog.Lines(root);
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    // One video on each line.
    private static string Text(SharedList list) =>
        "{\n  \"videos\": [\n" + string.Join(",\n", list.Videos.Select(v => "    " + JsonSerializer.Serialize(v, SharedCatalog.Format))) +
        "\n  ],\n  \"retired\": " + JsonSerializer.Serialize(list.Retired, SharedCatalog.Format) + "\n}\n";

    private int Put(string path, string text)
    {
        var target = SharedCatalog.Full(_folder, path);
        if (File.Exists(target) && SharedCatalog.Hash(TextFiles.ReadShared(target)) == SharedCatalog.Hash(text)) return 0;
        TextFiles.WriteAtomic(target, text, withBom: false);
        return 1;
    }

    // Every file with its hash; "written" moves only when something did.
    private void Index()
    {
        var index = new SharedIndex();
        foreach (var path in Files()) index.Files[path] = SharedCatalog.Hash(TextFiles.ReadShared(SharedCatalog.Full(_folder, path)));
        var old = SharedCatalog.Load<SharedIndex>(_folder, SharedCatalog.IndexFile);
        if (old != null && old.Files.Count == index.Files.Count && index.Files.All(f => old.Files.GetValueOrDefault(f.Key) == f.Value)) return;
        index.Written = DateTime.UtcNow;
        Put(SharedCatalog.IndexFile, SharedCatalog.Lines(SharedCatalog.Parse(JsonSerializer.Serialize(index, SharedCatalog.Format))!));
    }

    private IEnumerable<string> Files()
    {
        if (File.Exists(Path.Combine(_folder, SharedCatalog.ListFile))) yield return SharedCatalog.ListFile;
        foreach (var kind in SharedCatalog.Folders)
        {
            var folder = Path.Combine(_folder, kind);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
                if (kind + "/" + Path.GetFileName(file) is var path && SharedCatalog.IsFile(path)) yield return path;
        }
    }
}
