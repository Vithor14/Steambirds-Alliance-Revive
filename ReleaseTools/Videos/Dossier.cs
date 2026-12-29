using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// What is known of one unit before anybody watches it, like the plan's dossiers: the numbers of the game's data (so that the
// AI that watches a video, and whoever writes the AI, never guess them), its lines, what it summons, and what the project
// already has for it. Read from this PC's game data and from the project each time it is asked for.
internal sealed record DossierFile(string Path, string Name, string MadeBy, bool? Ready);

internal sealed record UnitDossier(
    Unit Unit, double Turn, double Radius, List<string> GunColumns, List<List<string>> Guns, List<string> Lines,
    List<Unit> Summons, List<DossierFile> Brains, List<DossierFile> Originals, List<DossierFile> Formations);

internal sealed class Dossiers
{
    private readonly AppPaths _paths;
    private readonly UnitCatalog _units;
    private readonly Barks _barks;
    private readonly Places _places;

    public Dossiers(AppPaths paths, UnitCatalog units, Barks barks, Places places)
    {
        _paths = paths;
        _units = units;
        _barks = barks;
        _places = places;
    }

    public UnitDossier Of(string id)
    {
        var unit = _units.Get(id) ?? throw new InvalidOperationException(Strings.T("This unit is not in the game data of this PC."));
        var columns = new List<string>();
        var guns = new List<List<string>>();
        double turn = 0, radius = 0;
        if (_units.TableFile is { } table)
            foreach (var line in File.ReadLines(table))
            {
                // The header of the file names the columns, so a newer export with more of them is taken whole.
                if (line.StartsWith("# gun ", StringComparison.Ordinal))
                    columns = Regex.Matches(line, "<([^>]+)>").Select(m => m.Groups[1].Value).Skip(1).ToList();
                if (line.StartsWith('#')) continue;
                var f = line.Split('\t');
                if (f.Length < 3 || !f[1].Equals(unit.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (f[0] == "unit" && f.Length > 9) { turn = Number(f[8]); radius = Number(f[9]); }
                else if (f[0] == "gun") guns.Add(f.Skip(2).ToList());
            }

        var ai = Path.Combine(_paths.Project, "Server", "ai");
        var brains = new List<DossierFile>();
        var originals = new List<DossierFile>();
        var summons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Jsons(Path.Combine(ai, "brains")))
        {
            if (file.Contains(Path.DirectorySeparatorChar + "generic" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) continue;
            using var doc = Parse(file);
            if (doc == null || !Names(doc.RootElement, "units").Contains(unit.Id, StringComparer.OrdinalIgnoreCase)) continue;
            var entry = Entry(doc.RootElement, file);
            (file.Contains(Path.DirectorySeparatorChar + "original" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? originals : brains).Add(entry);
            Summoned(doc.RootElement, summons);
        }

        var formations = new List<DossierFile>();
        foreach (var file in Jsons(Path.Combine(ai, "formations")))
        {
            using var doc = Parse(file);
            if (doc == null) continue;
            var root = doc.RootElement;
            var units = new List<string>();
            if (root.TryGetProperty("leader", out var leader) && leader.ValueKind == JsonValueKind.Object) units.AddRange(Name(leader, "unit"));
            if (root.TryGetProperty("members", out var members) && members.ValueKind == JsonValueKind.Array)
                foreach (var member in members.EnumerateArray()) units.AddRange(Name(member, "unit"));
            if (units.Contains(unit.Id, StringComparer.OrdinalIgnoreCase)) formations.Add(Entry(root, file));
        }

        // Its parts and minions often carry its name (notraminion, notraremora).
        if (unit.Id.Length >= 4)
            foreach (var other in _units.All.Where(u => u.Id.Length > unit.Id.Length && u.Id.StartsWith(unit.Id, StringComparison.OrdinalIgnoreCase)))
                summons.Add(other.Id);
        summons.Remove(unit.Id);

        return new UnitDossier(unit, turn, radius, columns, guns, _barks.LinesOf(unit.Id),
            summons.Select(_units.Get).OfType<Unit>().OrderBy(u => u.Id, StringComparer.OrdinalIgnoreCase).ToList(),
            brains, originals.OrderByDescending(o => o.Name, StringComparer.OrdinalIgnoreCase).ToList(), formations);
    }

    // The sheet as text: for the AI that watches a video, and for the package of Claude Code.
    public string Sheet(UnitDossier d)
    {
        var u = d.Unit;
        var text = new StringBuilder();
        text.Append($"# Game sheet: {u.Label} ({u.Id})\n\nFrom the game's data: these numbers are facts.\n\n");
        text.Append($"- Kind: {u.Kind}, level {u.Tier}. Lives in: {string.Join(", ", u.Places.Select(p => $"{_places.Get(p).Name} ({p})"))}.\n");
        text.Append($"- Health {N(u.Health)}. Speed {(u.MaxSpeed == 0 && u.MinSpeed == 0 ? "0 (it stands still)" : u.MinSpeed == u.MaxSpeed ? N(u.MaxSpeed) : $"{N(u.MinSpeed)} to {N(u.MaxSpeed)}")}. ");
        text.Append($"Turns {N(d.Turn)} degrees a second. Radius {N(d.Radius)}.\n");

        text.Append("\n## Guns\n\n");
        if (d.Guns.Count == 0) text.Append("None: it does not shoot.\n");
        else
        {
            text.Append("fireMode: 0 aims inside its firing arc, 1 and 2 sweep the arc, 3 sweeps back and forth, 5 and 6 spiral without aiming, " +
                "7 shoots where the mount points (with a 360 degree arc, without facing the player). rof = shots a second, burst = shots of a charge, " +
                "cooldown = seconds of reload after a charge, multiBullets = bullets in each shot, mountAngle and firingArc in degrees.\n\n");
            var columns = d.GunColumns.Count > 0 ? d.GunColumns : Enumerable.Range(0, d.Guns.Max(g => g.Count)).Select(i => "c" + i).ToList();
            foreach (var gun in d.Guns)
                text.Append("- " + string.Join(", ", gun.Select((value, i) => $"{(i < columns.Count ? columns[i] : "c" + i)} {value}")) + "\n");
        }

        // A line shown on two rows is one line of the list.
        if (d.Lines.Count > 0) text.Append("\n## Lines it says\n\n" + string.Join("", d.Lines.Select(l => $"- \"{l.ReplaceLineEndings(" ")}\"\n")));
        if (d.Summons.Count > 0)
        {
            text.Append("\n## Units of its own (parts and minions)\n\n");
            foreach (var minion in d.Summons)
                text.Append($"- {minion.Label} ({minion.Id}): health {N(minion.Health)}, speed {N(minion.MaxSpeed)}, {minion.Guns} gun(s).\n");
        }
        return text.ToString();
    }

    // A file of the project as the request names it: relative to the project, with backslashes.
    public string Relative(string path) => Path.GetRelativePath(_paths.Project, path);

    private static DossierFile Entry(JsonElement root, string file) => new(file, Path.GetFileNameWithoutExtension(file),
        root.TryGetProperty("madeBy", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString()! : "",
        root.TryGetProperty("ready", out var r) && r.ValueKind is JsonValueKind.True or JsonValueKind.False ? r.GetBoolean() : null);

    // Every "unit" named inside "summons" or "deathSummons", at any depth of the file.
    private static void Summoned(JsonElement element, HashSet<string> units, bool inside = false)
    {
        if (element.ValueKind == JsonValueKind.Array)
            foreach (var item in element.EnumerateArray()) Summoned(item, units, inside);
        else if (element.ValueKind == JsonValueKind.Object)
        {
            if (inside) units.UnionWith(Name(element, "unit"));
            foreach (var property in element.EnumerateObject())
                Summoned(property.Value, units, inside || property.Name is "summons" or "deathSummons");
        }
    }

    private static IEnumerable<string> Name(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
        && value.GetString() is { Length: > 0 } text ? [text] : [];

    private static IEnumerable<string> Names(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!) : [];

    private static IEnumerable<string> Jsons(string folder) =>
        Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories) : [];

    private static JsonDocument? Parse(string file)
    {
        try { return JsonDocument.Parse(TextFiles.ReadShared(file), JsoncFile.ParseOptions); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    private static double Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
