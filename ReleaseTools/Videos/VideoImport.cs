using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// Brings in a list of videos (the prototype's videos.json: id, t, c, d, y, w, v, off, rev, top, boss) and hand-made
// readings (real.json: video, step, frames). A hand-made reading is kept apart as the reference the AI is measured against.
internal sealed class VideoImport
{
    private readonly VideoStore _store;
    private readonly Places _places;
    private readonly UnitCatalog _units;

    public VideoImport(VideoStore store, Places places, UnitCatalog units)
    {
        _store = store;
        _places = places;
        _units = units;
    }

    public sealed record Result(int Videos, int Readings, List<string> Problems);

    public Result Files(IEnumerable<string> files)
    {
        int videos = 0, readings = 0;
        var problems = new List<string>();
        foreach (var file in files)
        {
            try
            {
                using var doc = JsonDocument.Parse(TextFiles.ReadShared(file), JsoncFile.ParseOptions);
                var root = doc.RootElement;
                if (root.ValueKind == JsonValueKind.Array) videos += List(root);
                else if (root.TryGetProperty("videos", out var list) && list.ValueKind == JsonValueKind.Array) videos += List(list);
                else if (root.TryGetProperty("video", out _) && root.TryGetProperty("frames", out _)) { Reading(root); readings++; }
                else problems.Add(string.Format(Strings.T("{0} is neither a list of videos nor a reading."), Path.GetFileName(file)));
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException or InvalidOperationException or KeyNotFoundException or FormatException)
            {
                problems.Add(Path.GetFileName(file) + ": " + ex.Message);
            }
        }
        return new Result(videos, readings, problems);
    }

    // Videos already in the list keep what you did with them; only what was missing is filled in.
    private int List(JsonElement list)
    {
        var added = 0;
        _store.Change(lib =>
        {
            var byId = lib.Videos.ToDictionary(v => v.Id);
            foreach (var item in list.EnumerateArray())
            {
                var id = Text(item, "id");
                if (id.Length == 0 || !(Text(item, "t").Length > 0)) continue;
                if (!byId.TryGetValue(id, out var video))
                {
                    lib.Videos.Add(video = byId[id] = new VideoEntry { Id = id, Added = DateTime.Now });
                    added++;
                }
                if (video.Title.Length == 0 || video.Title == id) video.Title = Text(item, "t");
                if (video.Channel.Length == 0) video.Channel = Text(item, "c");
                if (video.Duration == 0) video.Duration = (int)Number(item, "d");
                if (video.Views == 0) video.Views = (long)Number(item, "v");
                if (video.AgeText.Length == 0) video.AgeText = Text(item, "w");
                if (video.AgeYears == 0) video.AgeYears = Number(item, "y");
                video.Off ??= Text(item, "off") is { Length: > 0 } off ? off : null;
                video.Top ??= Text(item, "top") is { Length: > 0 } top && _places.Contains(top) ? top : Guess(video.Title);
                video.Revive |= Number(item, "rev") != 0;
                video.Boss |= Number(item, "boss") != 0;
            }
        });
        return added;
    }

    private void Reading(JsonElement root)
    {
        var id = Text(root, "video");
        var step = Number(root, "step") is >= 1 and var every ? (int)Math.Min(every, 60) : 5;
        var whole = Text(root, "place") is { Length: > 0 } p ? Place(p) : "";
        var reading = new Reading
        {
            Video = id, Source = "claude", Model = "Claude", Step = step,
            TriageDone = true, Started = DateTime.Now, Finished = DateTime.Now,
        };
        foreach (var item in root.GetProperty("frames").EnumerateArray())
        {
            var scene = Text(item, "s") is { Length: > 0 } s ? s : "luta";
            var place = Text(item, "pl") is { Length: > 0 } pl ? Place(pl) : "";
            var frame = new RawFrame { T = Number(item, "t"), S = scene, Pl = scene == "luta" ? (place.Length > 0 ? place : whole.Length > 0 ? whole : null) : place.Length > 0 ? place : null };
            if (item.TryGetProperty("x", out var texts) && texts.ValueKind == JsonValueKind.Array)
                frame.X = texts.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
            if (item.TryGetProperty("u", out var units) && units.ValueKind == JsonValueKind.Array)
                foreach (var unit in units.EnumerateArray())
                {
                    var entry = new RawUnit { I = Text(unit, "i"), H = Text(unit, "h") is { Length: > 0 } h ? h : "foto", C = (int)Number(unit, "c") };
                    if (entry.I.Length == 0) continue;
                    if (unit.TryGetProperty("p", out var points) && points.ValueKind == JsonValueKind.Array)
                        foreach (var point in points.EnumerateArray())
                            if (point.ValueKind == JsonValueKind.Array && point.GetArrayLength() == 2) entry.P.Add([point[0].GetDouble(), point[1].GetDouble()]);
                    if (entry.P.Count == 0) entry.P.Add([0.5, 0.15]);
                    if (unit.TryGetProperty("alt", out var alt) && alt.ValueKind == JsonValueKind.Array)
                        entry.Alt = alt.EnumerateArray().Select(x => x.GetString() ?? "").Where(x => x.Length > 0).ToList();
                    frame.U.Add(entry);
                }
            reading.Frames.Add(frame);
        }
        reading.Read.Add(new Span(0, reading.Frames.Count > 0 ? reading.Frames.Max(f => f.T) + reading.Step : 0));
        _store.SaveReading(reading, true);
        if (_store.Find(id) == null)
            _store.Change(lib => lib.Videos.Add(new VideoEntry { Id = id, Title = id, Added = DateTime.Now, Duration = (int)reading.Read[0].B }));
    }

    // A place written as its key ("d:temple") or as its name ("Temple of Bast").
    private string Place(string text) => _places.Contains(text) ? text : _places.Match(text);

    // The place a title talks about: its name, else the boss it names.
    public string? Guess(string title)
    {
        if (_places.Match(title) is { Length: > 0 } place) return place;
        var folded = Places.Fold(title);
        var boss = _units.All.Where(u => u.Kind == "boss" && u.Name.Length >= 4 && folded.Contains(Places.Fold(u.Name), StringComparison.Ordinal))
            .OrderByDescending(u => u.Name.Length).FirstOrDefault();
        return boss?.Places.FirstOrDefault();
    }

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? "" : "";

    private static double Number(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return 0;
        return value.ValueKind switch
        {
            JsonValueKind.Number => value.GetDouble(),
            JsonValueKind.True => 1,
            _ => 0,
        };
    }
}
