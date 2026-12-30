using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

internal sealed record ReceivedItem(string Key, string Kind, string Id, string Title, string State, bool Tick, int Frames, int Units);

internal sealed record ReceivedSend(string File, DateTime At, long Size, string From, List<ReceivedItem> Items, int Same, string Problem);

// The analyses players sent (Videos\Contribution.cs): what the community server kept in its video-inbox\ and the files you
// added yourself. Nothing of a send is kept until you import it, what an import replaces goes to videos\replaced\, and what
// a stranger wrote is cleaned first.
internal sealed class ReceivedInbox
{
    public const string FromServer = "server", Added = "added", Done = "done";
    private const long MaxZip = 25L * 1024 * 1024, MaxEntry = 8L * 1024 * 1024, MaxTotal = 100L * 1024 * 1024;
    private const int MaxEntries = 1000, Shown = 40;

    private sealed class Sent
    {
        public ContributionManifest Manifest { get; set; } = new();
        public Dictionary<(string Kind, string Name), object> Analyses { get; } = [];
    }

    private readonly Dictionary<string, string> _folders;
    private readonly string _videos;    // data\videos

    public ReceivedInbox(string server, string data)
    {
        _videos = Path.Combine(data, "videos");
        _folders = new(StringComparer.Ordinal) { [FromServer] = Path.Combine(server, "video-inbox"), [Added] = Path.Combine(_videos, "received") };
    }

    public string Folder(string which) => _folders[which];

    // "<folder>/<file>.zip", newest first.
    private List<(string Key, FileInfo File)> Waiting() => _folders
        .SelectMany(f => Directory.Exists(f.Value) ? new DirectoryInfo(f.Value).GetFiles("*.zip").Select(x => (f.Key + "/" + x.Name, x)) : [])
        .OrderByDescending(x => x.Item2.LastWriteTimeUtc).ToList();

    public int Count()
    {
        try { return Waiting().Count; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return 0; }
    }

    private string PathOf(string key)
    {
        var parts = key.Split('/');
        if (parts.Length == 2 && _folders.TryGetValue(parts[0], out var folder) && parts[1] == Path.GetFileName(parts[1])
            && parts[1].EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(folder, parts[1])))
            return Path.Combine(folder, parts[1]);
        throw new InvalidOperationException(Strings.T("That file is not there any more."));
    }

    // --- what is waiting -------------------------------------------------------------------------------

    public List<ReceivedSend> List(VideoStore store, Func<string, string?> unitName, IReadOnlySet<string> retired)
    {
        var mine = store.Videos.ToDictionary(v => v.Id, StringComparer.Ordinal);
        var sends = new List<ReceivedSend>();
        foreach (var (key, file) in Waiting().Take(Shown))
        {
            var items = new List<ReceivedItem>();
            var from = "";
            int same = 0;
            var problem = "";
            try
            {
                var sent = Read(file.FullName);
                from = sent.Manifest.From;
                var listed = Listed(sent);
                foreach (var video in listed.Values)
                {
                    if (!mine.TryGetValue(video.Id, out var have))
                    {
                        var off = retired.Contains(video.Id);
                        var read = sent.Analyses.Keys.Any(a => a.Name == video.Id && a.Kind != "closeups");
                        items.Add(new ReceivedItem("video/" + video.Id, "video", video.Id, Name(video), off ? "retired" : video.Cuts?.Cuts == true ? "newCuts" : "new", read && !off, 0, 0));
                    }
                    else if (have.Cuts == null && video.Cuts != null)
                        items.Add(new ReceivedItem("video/" + video.Id, "video", video.Id, Title(have, video), video.Cuts.Cuts ? "cuts" : "noCuts", true, 0, 0));
                }
                foreach (var ((kind, name), content) in sent.Analyses.OrderBy(a => a.Key.Name, StringComparer.Ordinal))
                {
                    var theirs = Hash(content);
                    var target = Path.Combine(_videos, kind, name + ".json");
                    var yours = File.Exists(target) && Typed(kind, name, TextFiles.ReadShared(target)) is { } own ? Hash(own) : null;
                    if (yours == theirs) { same++; continue; }
                    var state = File.Exists(target) ? "differs" : "new";
                    var title = name;
                    var tick = state == "new";
                    if (kind == "closeups") title = unitName(name) ?? name;
                    else if (mine.TryGetValue(name, out var have)) title = Title(have, listed.GetValueOrDefault(name));
                    else if (listed.TryGetValue(name, out var video))
                    {
                        title = Name(video);
                        tick &= !retired.Contains(name);
                    }
                    else continue;      // a reading of a video nobody says anything about
                    var (frames, units) = Size(content);
                    items.Add(new ReceivedItem(kind + "/" + name, kind, name, title, state, tick, frames, units));
                }
            }
            catch (Exception ex) when (Unreadable(ex)) { problem = Strings.T("This file could not be read."); }
            sends.Add(new ReceivedSend(key, file.LastWriteTimeUtc, file.Length, from, items, same, problem));
        }
        return sends;
    }

    private static string Name(SharedVideo video) => video.Title.Length > 0 ? video.Title : video.Id;

    private static string Title(VideoEntry mine, SharedVideo? theirs) => (mine.Title.Length > 0 && mine.Title != mine.Id) || theirs == null ? mine.Title : Name(theirs);

    private static (int Frames, int Units) Size(object content) => content switch
    {
        Reading r => (r.Frames.Count, r.Frames.SelectMany(f => f.U).Select(u => u.I).Where(i => i.Length > 0 && i != "?").Distinct(StringComparer.OrdinalIgnoreCase).Count()),
        CloseLook c => (c.Results.Count, 0),
        _ => (0, 0),
    };

    private static Dictionary<string, SharedVideo> Listed(Sent sent)
    {
        var listed = new Dictionary<string, SharedVideo>(StringComparer.Ordinal);
        foreach (var video in sent.Manifest.Videos.Where(v => YtDlp.IsId(v.Id)).Take(2000)) listed.TryAdd(video.Id, video);
        return listed;
    }

    // --- import ----------------------------------------------------------------------------------------

    // Takes the ticked items of one send into your data and puts the file in done\.
    public (int Videos, int Analyses) Import(string key, IReadOnlyCollection<string> ticked, VideoStore store, CloseStore closeUps)
    {
        var file = PathOf(key);
        Sent sent;
        try { sent = Read(file); }
        catch (Exception ex) when (Unreadable(ex)) { throw new InvalidOperationException(Strings.T("This file could not be read.")); }

        var listed = Listed(sent);
        var chosen = sent.Analyses.Where(a => ticked.Contains(a.Key.Kind + "/" + a.Key.Name)).ToList();
        var backup = Path.Combine(_videos, "replaced", DateTime.Now.ToString("yyyyMMdd-HHmmss"));
        int videos = 0, analyses = 0;

        // The videos first: the ticked ones, and those a ticked reading is about.
        var wanted = listed.Keys.Where(id => ticked.Contains("video/" + id))
            .Union(chosen.Where(a => a.Key.Kind != "closeups").Select(a => a.Key.Name).Where(listed.ContainsKey)).ToList();
        foreach (var id in wanted)
        {
            var theirs = listed[id];
            var cuts = theirs.Cuts is { } c ? new CutCheck { Cuts = c.Cuts, Talk = c.Talk, At = c.At } : null;
            var read = chosen.Any(a => a.Key.Name == id && a.Key.Kind != "closeups") || store.HasReading(id, false) || store.HasReading(id, true);
            var changed = false;
            store.Change(library =>
            {
                var have = library.Videos.FirstOrDefault(v => v.Id == id);
                if (have == null)
                {
                    library.Videos.Add(have = new VideoEntry
                    {
                        Id = id, Title = Name(theirs), Channel = theirs.Channel, Duration = theirs.Duration, Views = theirs.Views, Published = theirs.Published,
                        AgeYears = theirs.AgeYears, Top = theirs.Top, Boss = theirs.Boss, Revive = theirs.Revive, Added = DateTime.UtcNow,
                    });
                    changed = true;
                }
                if (have.Cuts == null && cuts != null && ticked.Contains("video/" + id))
                {
                    have.Cuts = cuts;
                    // as when the program looks itself: a video edited from cuts is left out, unless you brought it back or it was read
                    if (cuts.Cuts && !have.Keep && have.Off == null && !read) have.Off = VideoEntry.Edited;
                    changed = true;
                }
            });
            if (changed) videos++;
        }

        foreach (var ((kind, name), content) in chosen)
        {
            if (content is Reading && store.Find(name) == null) continue;
            var target = Path.Combine(_videos, kind, name + ".json");
            if (File.Exists(target))
            {
                var copy = Path.Combine(backup, kind, name + ".json");
                Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
                File.Copy(target, copy, overwrite: true);
            }
            if (content is Reading reading) store.SaveReading(reading, kind == "reference");
            else closeUps.Save((CloseLook)content);
            analyses++;
        }
        Finish(file);
        return (videos, analyses);
    }

    public void Discard(string key) => Finish(PathOf(key));

    private static void Finish(string file)
    {
        var folder = Path.Combine(Path.GetDirectoryName(file)!, Done);
        Directory.CreateDirectory(folder);
        File.Move(file, Path.Combine(folder, Path.GetFileName(file)), overwrite: true);
    }

    // Files somebody passed to you: the ones that are a send are copied in beside those of the server.
    public (int Added, List<string> Problems) Add(IEnumerable<string> files)
    {
        var added = 0;
        var problems = new List<string>();
        foreach (var file in files)
        {
            try
            {
                var sent = Read(file);
                if (sent.Analyses.Count == 0 && sent.Manifest.Videos.Count == 0) throw new InvalidDataException();
                Directory.CreateDirectory(_folders[Added]);
                var name = Path.GetFileNameWithoutExtension(file);
                var target = Path.Combine(_folders[Added], name + ".zip");
                for (var n = 2; File.Exists(target); n++) target = Path.Combine(_folders[Added], $"{name} {n}.zip");
                File.Copy(file, target);
                added++;
            }
            catch (Exception ex) when (Unreadable(ex)) { problems.Add(Path.GetFileName(file) + ": " + Strings.T("This file could not be read.")); }
        }
        return (added, problems);
    }

    // --- reading a send --------------------------------------------------------------------------------

    private static bool Unreadable(Exception ex) =>
        ex is IOException or InvalidDataException or JsonException or UnauthorizedAccessException or ArgumentException or NotSupportedException or InvalidOperationException;

    private static Sent Read(string file)
    {
        if (new FileInfo(file).Length > MaxZip) throw new InvalidDataException();
        using var zip = ZipFile.OpenRead(file);
        if (zip.Entries.Count > MaxEntries) throw new InvalidDataException();
        var sent = new Sent();
        long total = 0;
        var manifest = false;
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName == Contribution.Manifest)
            {
                if (SharedCatalog.Parse(Text(entry, ref total)) is not { } root || Clean(root)?.Deserialize<ContributionManifest>(SharedCatalog.Format) is not { } read) continue;
                read.From = read.From.Length > 40 ? read.From[..40] : read.From;
                sent.Manifest = read;
                manifest = true;
                continue;
            }
            // only the paths an analysis can have: nothing else of the zip is looked at
            if (!SharedCatalog.IsFile(entry.FullName) || entry.FullName == SharedCatalog.ListFile) continue;
            var slash = entry.FullName.IndexOf('/');
            if (slash < 0) continue;
            var kind = entry.FullName[..slash];
            var name = entry.FullName[(slash + 1)..^".json".Length];
            var text = Text(entry, ref total);
            try
            {
                if (Typed(kind, name, text) is { } content) sent.Analyses[(kind, name)] = content;
            }
            catch (Exception ex) when (Unreadable(ex)) { }
        }
        if (!manifest) throw new InvalidDataException();
        return sent;
    }

    private static string Text(ZipArchiveEntry entry, ref long total)
    {
        using var input = entry.Open();
        using var memory = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
        {
            total += read;
            // the sizes a zip says it has are not trusted
            if (memory.Length + read > MaxEntry || total > MaxTotal) throw new InvalidDataException();
            memory.Write(buffer, 0, read);
        }
        memory.Position = 0;
        using var reader = new StreamReader(memory);
        return reader.ReadToEnd();
    }

    // What a stranger wrote stays words in a page: no tags, no way out of an attribute. Empty values are left out, so the
    // program's own defaults take their place.
    private static JsonNode? Clean(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject map:
                return new JsonObject(map.Where(p => p.Value != null).Select(p => KeyValuePair.Create(SharedCatalog.Words(p.Key), Clean(p.Value))));
            case JsonArray list:
                return new JsonArray(list.Where(x => x != null).Select(Clean).ToArray());
            case JsonValue value when value.GetValueKind() == JsonValueKind.String:
                return JsonValue.Create(SharedCatalog.Words(value.GetValue<string>()));
            default:
                return node?.DeepClone();
        }
    }

    // An analysis of that kind and name as the program reads it, or null when it is none.
    private static object? Typed(string kind, string name, string text)
    {
        if (SharedCatalog.Parse(text) is not { } root || Clean(root) is not JsonObject clean) return null;
        if (kind == "closeups")
        {
            if (clean.Deserialize<CloseLook>(SharedCatalog.Format) is not { } look) return null;
            if (look.Unit != name || !CloseStore.IsId(name) || look.Results.Count == 0 || look.Results.Count > 1000) return null;
            look.Earlier = null;
            look.Error = "";
            look.Usage = new ReadingUsage();
            look.Results.ForEach(Fill);
            return look;
        }
        if (clean.Deserialize<Reading>(SharedCatalog.Format) is not { } reading || reading.Video != name || !Sound(reading)) return null;
        reading.Usage = new ReadingUsage();
        reading.Warnings = [];
        return reading;
    }

    // Numbers the screens can draw.
    private static bool Sound(Reading r) =>
        r.Step is >= 1 and <= 60 && r.TriageStep is >= 1 and <= 60 && r.Frames.Count <= 50_000 && r.Triage.Count <= 50_000 && r.Edits.Count <= 50_000
        && r.Frames.All(f => f.T is >= 0 and <= 172_800 && f.U.All(u => u.P.All(p => p.Length >= 2)))
        && r.Triage.All(f => f.T is >= 0 and <= 172_800)
        && r.Edits.All(e => e.P is null or { Length: >= 2 });

    // What the AI may leave out of an answer is empty, not missing.
    private static void Fill(CloseResult r)
    {
        r.Phases = r.Phases.Select(p => p with { Name = p.Name ?? "", StartsWhen = p.StartsWhen ?? "", Movement = p.Movement ?? "", Attacks = p.Attacks ?? "" }).ToList();
        r.Attacks = r.Attacks.Select(a => a with { What = a.What ?? "", Times = a.Times ?? [] }).ToList();
        r.Movement = r.Movement.Select(m => m with { What = m.What ?? "" }).ToList();
        r.Summons = r.Summons.Select(e => e with { What = e.What ?? "" }).ToList();
        r.Lines = r.Lines.Select(e => e with { What = e.What ?? "" }).ToList();
    }

    // Two analyses that say the same hash the same, whichever program wrote them.
    private static string Hash(object content) => SharedCatalog.ContentHash(JsonSerializer.Serialize(content, content.GetType(), SharedCatalog.Format));
}
