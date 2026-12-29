using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos.Outline;

internal sealed record OutlineSaved(int N, int Width, int Height, int Walls, double From, double To, string Place);

internal sealed record OutlineRecord(double From, double To, DateTime Made, List<OutlineSaved> Pieces);

// The outlines of a video, in data\videos\outlines\<video>\: piece-N.png, beside it piece-N.json (what the map editor reads
// for its scale, and the walls as a map's drawing), and outline.json. Never in the project: they come from the game's radar.
internal sealed class OutlineStore(string data)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public string Folder(string id) => Path.Combine(data, "videos", "outlines", new string(id.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' ? c : '-').ToArray()));

    public OutlineRecord? Load(string id)
    {
        var file = Path.Combine(Folder(id), "outline.json");
        try { return File.Exists(file) ? JsonSerializer.Deserialize<OutlineRecord>(TextFiles.ReadShared(file), Json) : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    public byte[]? Picture(string id, int n)
    {
        var file = Path.Combine(Folder(id), $"piece-{n}.png");
        return File.Exists(file) ? File.ReadAllBytes(file) : null;
    }

    public OutlineRecord Save(VideoEntry video, double from, double to, IReadOnlyList<OutlinePiece> pieces, Func<OutlinePiece, string> place)
    {
        var folder = Folder(video.Id);
        Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder, "piece-*")) File.Delete(old);
        var saved = new List<OutlineSaved>();
        foreach (var piece in pieces.OrderBy(p => p.Times.Min(t => t.From)))       // in the order the video shows them
        {
            var picture = OutlinePicture.Of(piece);
            if (picture.Png.Length == 0) continue;
            var n = saved.Count + 1;
            var name = place(piece);
            var first = piece.Times.Min(t => t.From);
            var last = piece.Times.Max(t => t.To);
            File.WriteAllBytes(Path.Combine(folder, $"piece-{n}.png"), picture.Png);
            File.WriteAllText(Path.Combine(folder, $"piece-{n}.json"), JsonSerializer.Serialize(new
            {
                kind = "steambirds-outline",
                note = "Read from the radar of a gameplay video: a reconstruction to trace over, not the game's own map.",
                unitsPerPixel = OutlinePicture.UnitsPerPixel,
                video = video.Id, title = video.Title, place = name, from = first, to = last,
                lines = picture.Lines,
            }, Json));
            saved.Add(new OutlineSaved(n, picture.Width, picture.Height, piece.Walls, first, last, name));
        }
        var record = new OutlineRecord(from, to, DateTime.Now, saved);
        File.WriteAllText(Path.Combine(folder, "outline.json"), JsonSerializer.Serialize(record, Json));
        return record;
    }
}
