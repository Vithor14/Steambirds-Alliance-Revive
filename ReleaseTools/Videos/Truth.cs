using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// The ground truth the server writes while a recording is made ("/truth on", Server\Admin\TruthRecorder.cs): a line every
// half second with the place the player looks at and the units their game shows around it.
internal sealed record TruthUnit(int Id, string Unit, float X, float Y, int Flags)
{
    public bool Wreck => (Flags & 1) != 0;
    public bool Ally => (Flags & 2) != 0;
}

internal sealed record TruthSample(long At, string Role, float X, float Y, bool Dead, List<TruthUnit> Units);

internal sealed record TruthFile(string Path, long Started, List<TruthSample> Samples)
{
    public long First => Samples.Count > 0 ? Samples[0].At : Started;
    public long Last => Samples.Count > 0 ? Samples[^1].At : Started;

    // The sample closest to that moment, when one is within "within" milliseconds of it.
    public TruthSample? Near(long at, long within)
    {
        int low = 0, high = Samples.Count;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (Samples[middle].At < at) low = middle + 1; else high = middle;
        }
        TruthSample? best = null;
        for (var i = Math.Max(0, low - 1); i <= low && i < Samples.Count; i++)
            if (Math.Abs(Samples[i].At - at) <= within && (best == null || Math.Abs(Samples[i].At - at) < Math.Abs(best.At - at))) best = Samples[i];
        return best;
    }

    // The truth files the servers of this PC wrote, newest first: the testing copy's and the project's own.
    public static List<string> Find(AppPaths paths) =>
        new[] { System.IO.Path.Combine(paths.TestCopy, "server", "truth"), System.IO.Path.Combine(paths.Project, "Server", "truth") }
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "truth-*.jsonl"))
            .OrderByDescending(File.GetLastWriteTimeUtc)
            .ToList();

    public static TruthFile? Read(string path)
    {
        if (!File.Exists(path)) return null;
        long started = 0;
        var samples = new List<TruthSample>();
        // The server may still be writing it: the file is opened the way that lets it go on.
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(stream);
        while (reader.ReadLine() is { } line)
        {
            if (line.Length == 0) continue;
            JsonDocument doc;
            try { doc = JsonDocument.Parse(line); }
            catch (JsonException) { continue; }   // a line cut short by a server that stopped
            using (doc)
            {
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) continue;
                if (root.TryGetProperty("started", out var s) && s.TryGetInt64(out var first)) { started = first; continue; }
                if (!root.TryGetProperty("t", out var t) || !t.TryGetInt64(out var at)) continue;
                var units = new List<TruthUnit>();
                if (root.TryGetProperty("e", out var list) && list.ValueKind == JsonValueKind.Array)
                    foreach (var item in list.EnumerateArray())
                        if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() >= 5)
                            units.Add(new TruthUnit(item[0].GetInt32(), item[1].GetString() ?? "", item[2].GetSingle(), item[3].GetSingle(), item[4].GetInt32()));
                samples.Add(new TruthSample(at, root.TryGetProperty("role", out var role) ? role.GetString() ?? "" : "",
                    Number(root, "x"), Number(root, "y"), root.TryGetProperty("dead", out var dead) && dead.ValueKind == JsonValueKind.True, units));
            }
        }
        return new TruthFile(path, started, samples);
    }

    private static float Number(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetSingle(out var number) ? number : 0;
}
