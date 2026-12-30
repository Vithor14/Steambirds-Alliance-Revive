using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// Brings the shared videos and analyses (SharedCatalog.cs) into yours, when the program opens and after new ones are
// downloaded. What you changed since the last time stays yours, and a video taken off the list goes only when you did
// nothing with it. What was brought is noted in data\videos\shared-sync.json.
internal sealed class SharedSync
{
    private readonly VideoStore _store;
    private readonly string _videos;    // data\videos

    public sealed record Result(int Videos, int Analyses, int Removed);

    public SharedSync(VideoStore store, string data)
    {
        _store = store;
        _videos = Path.Combine(data, "videos");
    }

    private string RecordFile => Path.Combine(_videos, "shared-sync.json");

    // What came in, or null when the folder holds nothing new.
    public Result? Run(string? folder)
    {
        if (folder == null) return null;
        var index = SharedCatalog.Load<SharedIndex>(folder, SharedCatalog.IndexFile);
        var list = SharedCatalog.Load<SharedList>(folder, SharedCatalog.ListFile);
        if (index == null || list == null) return null;
        var record = SharedCatalog.Load<Record>(_videos, "shared-sync.json") ?? new Record();
        if (record.Written == index.Written) return null;
        if (!File.Exists(RecordFile)) Backup();

        var (added, removed) = List(list, record);
        var analyses = Analyses(folder, index, record);
        record.Written = index.Written;
        TextFiles.WriteAtomic(RecordFile, JsonSerializer.Serialize(record, SharedCatalog.Format), withBom: false);
        return new Result(added, analyses, removed);
    }

    // The list before the first time, in case you want it back.
    private void Backup()
    {
        var library = Path.Combine(_videos, "library.json");
        if (File.Exists(library) && !File.Exists(library + ".before-shared")) File.Copy(library, library + ".before-shared");
    }

    private (int Added, int Removed) List(SharedList list, Record record)
    {
        int added = 0, removed = 0;
        _store.Change(library =>
        {
            var byId = new Dictionary<string, VideoEntry>(StringComparer.Ordinal);
            foreach (var video in library.Videos) byId.TryAdd(video.Id, video);

            foreach (var shared in list.Videos.Where(v => YtDlp.IsId(v.Id)))
            {
                var before = record.Videos.GetValueOrDefault(shared.Id);
                if (!byId.TryGetValue(shared.Id, out var video))
                {
                    library.Videos.Add(video = byId[shared.Id] = new VideoEntry { Id = shared.Id, Added = DateTime.Now });
                    before = null;      // new to you: all of it is taken
                    added++;
                }
                Fill(video, shared);
                if (before == null) Complete(video, shared);
                else Follow(video, shared, before);
                record.Videos[shared.Id] = Marks.Of(shared);
            }

            foreach (var id in list.Retired.Where(id => !record.Retired.Contains(id)))
            {
                if (byId.TryGetValue(id, out var video) && Untouched(library, video))
                {
                    library.Videos.Remove(video);
                    removed++;
                }
                record.Videos.Remove(id);
                record.Retired.Add(id);
            }
        });
        return (added, removed);
    }

    // What you did not have is filled in.
    private static void Fill(VideoEntry video, SharedVideo shared)
    {
        if (video.Title.Length == 0 || video.Title == video.Id) video.Title = shared.Title;
        if (video.Channel.Length == 0) video.Channel = shared.Channel;
        if (video.Duration == 0) video.Duration = shared.Duration;
        if (video.Views == 0) video.Views = shared.Views;
        video.Published ??= shared.Published;
        if (video.AgeYears == 0) video.AgeYears = shared.AgeYears;
    }

    // The first time a video is met, the shared marks complete yours.
    private static void Complete(VideoEntry video, SharedVideo shared)
    {
        if (!video.Keep) video.Off ??= shared.Off;
        video.Top ??= shared.Top;
        video.Boss |= shared.Boss;
        video.Revive |= shared.Revive;
        video.Keep |= shared.Keep;
        video.Cuts ??= Cuts(shared.Cuts);
    }

    // Later, a mark follows the shared one only while you have not changed yours.
    private static void Follow(VideoEntry video, SharedVideo shared, Marks before)
    {
        if (video.Off == before.Off) video.Off = shared.Off;
        if (video.Top == before.Top) video.Top = shared.Top;
        if (video.Boss == before.Boss) video.Boss = shared.Boss;
        if (video.Revive == before.Revive) video.Revive = shared.Revive;
        if (video.Keep == before.Keep) video.Keep = shared.Keep;
        if (Marks.Of(video.Cuts) == before.Cuts) video.Cuts = Cuts(shared.Cuts);
    }

    private static CutCheck? Cuts(SharedCuts? cuts) => cuts == null ? null : new CutCheck { Cuts = cuts.Cuts, Talk = cuts.Talk, At = cuts.At };

    private bool Untouched(VideoLibrary library, VideoEntry video) =>
        video.File == null && video.Copy == null && !video.Keep && !library.Queue.Contains(video.Id) && !library.Checks.Contains(video.Id)
        && !_store.HasReading(video.Id, false) && !_store.HasReading(video.Id, true);

    // Each analysis that changed since it was brought replaces yours while you have not changed it.
    private int Analyses(string folder, SharedIndex index, Record record)
    {
        var count = 0;
        var queued = _store.Queue.ToHashSet(StringComparer.Ordinal);
        foreach (var path in index.Files.Keys.Where(p => p != SharedCatalog.ListFile && SharedCatalog.IsFile(p)))
        {
            var source = SharedCatalog.Full(folder, path);
            if (!File.Exists(source)) continue;
            var text = TextFiles.ReadShared(source);
            var content = SharedCatalog.ContentHash(text);
            var before = record.Files.GetValueOrDefault(path);
            if (content == before) continue;

            var yours = SharedCatalog.Full(_videos, path);
            var exists = File.Exists(yours);
            // Deleted by you to be read again, and waiting in the queue: the new reading is yours.
            if (!exists && before != null && queued.Contains(Path.GetFileNameWithoutExtension(yours))) continue;
            if (!exists || SharedCatalog.ContentHash(TextFiles.ReadShared(yours)) == before)
            {
                TextFiles.WriteAtomic(yours, text, withBom: false);
                count++;
            }
            record.Files[path] = content;
        }
        return count;
    }

    private sealed class Record
    {
        public DateTime Written { get; set; }
        public Dictionary<string, Marks> Videos { get; set; } = new(StringComparer.Ordinal);    // what the list said of each
        public Dictionary<string, string> Files { get; set; } = new(StringComparer.Ordinal);    // each analysis met: its hash
        public HashSet<string> Retired { get; set; } = new(StringComparer.Ordinal);
    }

    private sealed record Marks(string? Off, string? Top, bool Boss, bool Revive, bool Keep, string Cuts)
    {
        public static Marks Of(SharedVideo v) => new(v.Off, v.Top, v.Boss, v.Revive, v.Keep, v.Cuts is { } c ? $"{c.Cuts} {c.Talk}" : "");
        public static string Of(CutCheck? c) => c == null ? "" : $"{c.Cuts} {c.Talk}";
    }
}
