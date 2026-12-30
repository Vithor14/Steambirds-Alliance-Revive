using System.Globalization;
using System.Text.Json;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Core.GameData;

namespace SteambirdsReleaseTools.Videos;

// One unit of the game as the video screens show it. Ai is who made its AI in the project ("" none, batch, original,
// assisted, hand) and AiFile that file; With are the units it flies with in a formation.
internal sealed record Unit(
    string Id, string Name, string Kind, List<string> Places, string Art, double Size, int Tier, double Health,
    double MinSpeed, double MaxSpeed, int Guns, string Ai, string AiFile, List<string> With)
{
    public string Label => Name.Length > 0 ? Name : Id;
}

// The units with a picture and a place, from this PC's game data (units_config.txt, configBinary, the editor's pictures)
// and the project (which place each one belongs to, which have an AI, which fly together). Read again when one of those
// files changes. Nothing of it goes into the project.
internal sealed class UnitCatalog
{
    private readonly AppPaths _paths;
    private readonly GameUnits _game;
    private Dictionary<string, Unit> _units = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, List<string>> _byName = new(StringComparer.OrdinalIgnoreCase);
    private string _stamp = "";

    public UnitCatalog(AppPaths paths, GameUnits game)
    {
        _paths = paths;
        _game = game;
    }

    public string Problem { get; private set; } = "";

    public IReadOnlyCollection<Unit> All { get { Refresh(); return _units.Values; } }

    public Unit? Get(string id) { Refresh(); return _units.GetValueOrDefault(id); }

    // The units whose name is that text ("Templar", as written above an enemy), in the given places first.
    public List<Unit> Named(string text, IReadOnlyCollection<string> places)
    {
        Refresh();
        if (!_byName.TryGetValue(Places.Fold(text), out var ids)) return [];
        var units = ids.Select(id => _units[id]).Where(u => u.Kind != "scenery").ToList();
        var here = units.Where(u => u.Places.Any(places.Contains)).ToList();
        return here.Count > 0 ? here : units;
    }

    // The game's unit table on this PC (health, speed and guns of every unit), else null.
    public string? TableFile => First(Path.Combine(_paths.TestCopy, "server", "data", "units_config.txt"), Path.Combine(_paths.Project, "Server", "data", "units_config.txt"),
        Path.Combine(GameUnits.PicturesFolder(_paths), "units_config.txt"));

    public string PictureFile(string art) => Path.Combine(GameUnits.PicturesFolder(_paths), "units", art.ToLowerInvariant() + ".png");

    public string PictureUrl(string art) => "https://" + GameUnits.PictureHost + "/units/" + Uri.EscapeDataString(art.ToLowerInvariant() + ".png");

    private long _looked;
    private readonly object _looking = new();

    // Asked by the window and by the drawing of the photo sheets, which runs beside it: one rebuild at a time.
    private void Refresh()
    {
        lock (_looking) Reload();
    }

    private void Reload()
    {
        // The screens ask for units one by one, hundreds of times in a row: the files are looked at only now and then.
        if (_stamp.Length > 0 && Environment.TickCount64 - _looked < 2000) return;
        _looked = Environment.TickCount64;

        var table = TableFile;
        var origins = Path.Combine(_paths.Project, "Server", "unit-origins.json");
        var brains = Path.Combine(_paths.Project, "Server", "ai", "brains");
        var formations = Path.Combine(_paths.Project, "Server", "ai", "formations");
        var thumbs = Path.Combine(GameUnits.PicturesFolder(_paths), "thumbs.json");

        var stamp = string.Join("|", new[] { table ?? "", origins, thumbs }.Select(Stamp)) + "|" + FolderStamp(brains) + "|" + FolderStamp(formations);
        if (stamp == _stamp) return;

        _game.Refresh();
        if (table == null)
        {
            Problem = AppInfo.Analyser
                ? "The unit table of the game (units_config.txt) is not on this PC yet: open Steambirds Launcher and finish its first-time setup, which takes the files from your game, and then open this program again."
                : "The unit table of the game (units_config.txt) is not on this PC yet: build the testing copy and run the game files step once.";
            _units = new(StringComparer.OrdinalIgnoreCase);
            _byName = new(StringComparer.OrdinalIgnoreCase);
            _stamp = stamp;
            return;
        }

        var places = ReadOrigins(origins);
        var sizes = ReadSizes(thumbs);
        var ai = ReadAi(brains);
        var with = ReadFormations(formations);

        var rows = new List<string[]>();
        var guns = new Dictionary<string, (int Count, bool Armed)>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var line in File.ReadLines(table))
            {
                var f = line.Split('\t');
                if (f[0] == "unit" && f.Length > 19) rows.Add(f);
                else if (f[0] == "gun" && f.Length > 11)
                {
                    var (count, armed) = guns.GetValueOrDefault(f[1]);
                    var heals = f[3].Equals("heal", StringComparison.OrdinalIgnoreCase);
                    guns[f[1]] = (count + (heals ? 0 : 1), armed || Number(f[11]) > 0);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Problem = ex.Message;
            return;
        }

        var units = new Dictionary<string, Unit>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in rows)
        {
            var id = f[1];
            var art = f[19].Length > 0 ? f[19] : id;
            if (f[14] == "1" || !places.TryGetValue(id, out var where) || !File.Exists(PictureFile(art))) continue;
            var gun = guns.GetValueOrDefault(id);
            var kind = f[15] == "1" ? "boss" : f[13] == "1" ? "scenery" : gun.Armed ? "armed" : "unarmed";
            var made = ai.GetValueOrDefault(id);
            units[id] = new Unit(id, _game.Name(id), kind, where, art, sizes.GetValueOrDefault(art.ToLowerInvariant(), 1.5),
                (int)Number(f[3]), Number(f[4]), Number(f[6]), Number(f[7]), gun.Count, made.MadeBy ?? "", made.File ?? "",
                with.TryGetValue(id, out var others) ? others.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList() : []);
        }

        _units = units;
        _byName = units.Values.Where(u => u.Name.Length > 0)
            .GroupBy(u => Places.Fold(u.Name), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(u => u.Id).ToList(), StringComparer.OrdinalIgnoreCase);
        _stamp = stamp;
        Problem = "";
    }

    private static Dictionary<string, List<string>> ReadOrigins(string file)
    {
        var result = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        using var doc = Parse(file);
        if (doc == null || !doc.RootElement.TryGetProperty("units", out var units)) return result;
        foreach (var unit in units.EnumerateObject())
        {
            var places = new List<string>();
            foreach (var zone in Texts(unit.Value, "world")) places.Add(zone == "tutorial" ? "d:tutorial" : "z:" + zone);
            foreach (var dungeon in Texts(unit.Value, "dungeons")) places.Add("d:" + dungeon);
            if (places.Count > 0) result[unit.Name] = places.Distinct().ToList();
        }
        return result;
    }

    private static Dictionary<string, double> ReadSizes(string file)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        using var doc = Parse(file);
        if (doc == null || !doc.RootElement.TryGetProperty("units", out var units)) return result;
        foreach (var unit in units.EnumerateObject())
            if (unit.Value.TryGetProperty("half", out var half) && half.TryGetDouble(out var size)) result[unit.Name] = size;
        return result;
    }

    // The best AI made for each unit: by hand over assisted over batch over the game's original ones.
    private static Dictionary<string, (string? MadeBy, string? File)> ReadAi(string folder)
    {
        var rank = new Dictionary<string, int> { ["hand"] = 4, ["assisted"] = 3, ["batch"] = 2, ["original"] = 1 };
        var result = new Dictionary<string, (string? MadeBy, string? File)>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder)) return result;
        var generic = Path.Combine(folder, "generic") + Path.DirectorySeparatorChar;
        foreach (var file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
        {
            if (file.StartsWith(generic, StringComparison.OrdinalIgnoreCase)) continue;
            using var doc = Parse(file);
            if (doc == null) continue;
            var madeBy = doc.RootElement.TryGetProperty("madeBy", out var m) ? m.GetString() ?? "" : "";
            foreach (var unit in Texts(doc.RootElement, "units"))
                if (!result.TryGetValue(unit, out var old) || rank.GetValueOrDefault(old.MadeBy ?? "") < rank.GetValueOrDefault(madeBy))
                    result[unit] = (madeBy, Path.GetFileNameWithoutExtension(file));
        }
        return result;
    }

    private static Dictionary<string, HashSet<string>> ReadFormations(string folder)
    {
        var result = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(folder)) return result;
        foreach (var file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
        {
            using var doc = Parse(file);
            if (doc == null) continue;
            var units = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (doc.RootElement.TryGetProperty("leader", out var leader) && leader.ValueKind == JsonValueKind.Object &&
                leader.TryGetProperty("unit", out var lead) && lead.GetString() is { Length: > 0 } l) units.Add(l);
            if (doc.RootElement.TryGetProperty("members", out var members) && members.ValueKind == JsonValueKind.Array)
                foreach (var member in members.EnumerateArray())
                    if (member.TryGetProperty("unit", out var u) && u.GetString() is { Length: > 0 } name) units.Add(name);
            foreach (var unit in units)
            {
                if (!result.TryGetValue(unit, out var others)) result[unit] = others = new(StringComparer.OrdinalIgnoreCase);
                others.UnionWith(units.Where(x => !x.Equals(unit, StringComparison.OrdinalIgnoreCase)));
            }
        }
        return result;
    }

    private static IEnumerable<string> Texts(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var list) || list.ValueKind != JsonValueKind.Array) yield break;
        foreach (var item in list.EnumerateArray())
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } text) yield return text;
    }

    private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static string? First(params string[] files) => files.FirstOrDefault(File.Exists);

    private static string Stamp(string file) => File.Exists(file) ? File.GetLastWriteTimeUtc(file).Ticks.ToString() : "-";

    private static string FolderStamp(string folder) => Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories)
            .Aggregate((0, 0L), (sum, file) => (sum.Item1 + 1, Math.Max(sum.Item2, File.GetLastWriteTimeUtc(file).Ticks))).ToString()
        : "-";

    private static JsonDocument? Parse(string file)
    {
        try { return File.Exists(file) ? JsonDocument.Parse(TextFiles.ReadShared(file), JsoncFile.ParseOptions) : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }
}
