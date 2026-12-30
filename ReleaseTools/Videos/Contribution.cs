using System.IO.Compression;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// The analyses you have that the shared set does not: one zip for the maintainer, which the Video Analyser sends to the
// community server or saves for you to pass on (VideoAnalyser\Bridge.Send.cs), and the Release Tools read in Received. It
// holds what everybody would get (the form of SharedExport.cs), your pilot name and nothing else of yours.
internal sealed class Contribution
{
    public const string Manifest = "manifest.json";

    public List<SharedVideo> Videos { get; } = [];
    public List<(string Path, string Text)> Files { get; } = [];

    public static Contribution Gather(VideoStore store, string data, string? shared)
    {
        var result = new Contribution();
        var videos = Path.Combine(data, "videos");
        var mine = new Dictionary<string, VideoEntry>(StringComparer.Ordinal);
        foreach (var video in store.Videos.Where(v => YtDlp.IsId(v.Id))) mine.TryAdd(video.Id, video);
        var known = new Dictionary<string, SharedVideo>(StringComparer.Ordinal);
        var list = shared == null ? null : SharedCatalog.Load<SharedList>(shared, SharedCatalog.ListFile);
        foreach (var video in list?.Videos ?? []) known.TryAdd(video.Id, video);
        var wanted = new HashSet<string>(StringComparer.Ordinal);

        foreach (var kind in SharedCatalog.Folders)
        {
            var folder = Path.Combine(videos, kind);
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var path = kind + "/" + name + ".json";
                if (!SharedCatalog.IsFile(path) || kind != "closeups" && !mine.ContainsKey(name)) continue;
                if (SharedExport.Shared(file, kind) is not { } text) continue;
                // A reading still going on is not sent.
                if (kind != "closeups" && !Done(text)) continue;
                if (shared != null && SharedCatalog.Full(shared, path) is var theirs && File.Exists(theirs)
                    && SharedCatalog.ContentHash(TextFiles.ReadShared(theirs)) == SharedCatalog.ContentHash(text)) continue;
                result.Files.Add((path, text));
                if (kind != "closeups") wanted.Add(name);
            }
        }
        // The videos the shared list does not have, and the looks for cuts it does not have.
        foreach (var video in mine.Values)
            if (!known.TryGetValue(video.Id, out var other) || other.Cuts == null && video.Cuts != null) wanted.Add(video.Id);

        foreach (var video in wanted.Order(StringComparer.Ordinal).Select(id => mine[id]))
        {
            var entry = new SharedVideo { Id = video.Id };
            entry.Take(video);
            // What you leave out is your choice; that a video is edited from cuts is something found.
            entry.Off = video.Off == VideoEntry.Edited ? VideoEntry.Edited : null;
            entry.Keep = false;
            result.Videos.Add(entry);
        }
        return result;
    }

    private static bool Done(string text)
    {
        var root = SharedCatalog.Parse(text);
        return root?["finished"] != null || root?["checked"] != null;
    }

    public byte[] Zip(string from, string program)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var manifest = new ContributionManifest { From = from, Program = program, Sent = DateTime.UtcNow, Videos = Videos };
            Add(zip, Manifest, JsonSerializer.Serialize(manifest, SharedCatalog.Format));
            foreach (var (path, text) in Files) Add(zip, path, text);
        }
        return stream.ToArray();
    }

    private static void Add(ZipArchive zip, string path, string text)
    {
        using var entry = new StreamWriter(zip.CreateEntry(path, CompressionLevel.Optimal).Open());
        entry.Write(text);
    }
}

internal sealed class ContributionManifest
{
    public string From { get; set; } = "";
    public string Program { get; set; } = "";
    public DateTime Sent { get; set; }
    public List<SharedVideo> Videos { get; set; } = [];
}
