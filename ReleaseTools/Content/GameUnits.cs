using SteambirdsLauncher.Core.GameData;

namespace SteambirdsReleaseTools;

// The names the game shows for its units and their pictures, read from the game data on this PC (never part of the
// project): configBinary for the names, units_config.txt for the picture of each unit, editor-assets for the pictures.
internal sealed class GameUnits
{
    public const string PictureHost = "assets.releasetools.example";

    private Dictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, string> _art = new(StringComparer.OrdinalIgnoreCase);
    private DateTime _namesFrom, _artFrom;

    // The files of configBinary as last read; empty without the game data.
    public IReadOnlyDictionary<string, ConfigNode> Config { get; private set; } = new Dictionary<string, ConfigNode>();

    private readonly AppPaths _paths;

    public GameUnits(AppPaths paths) => _paths = paths;

    public static string PicturesFolder(AppPaths paths)
    {
        var project = Path.Combine(paths.Project, "Launcher", "editor-assets");
        return Directory.Exists(project) ? project : Path.Combine(paths.TestCopy, "editor-assets");
    }

    public void Refresh()
    {
        var config = FirstFile(Path.Combine(_paths.TestCopy, "server", "data", "configBinary"), Path.Combine(_paths.Project, "Server", "data", "configBinary"));
        if (config != null && File.GetLastWriteTimeUtc(config) != _namesFrom)
        {
            try
            {
                var files = ConfigBinaryReader.Parse(File.ReadAllBytes(config));
                Config = files;
                var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (files.TryGetValue("Texts/en-US/units", out var units))
                    foreach (var unit in units.Pairs)
                    {
                        var text = unit.Value.IsScalar ? unit.Value.AsString("") : unit.Value["name"].AsString("");
                        if (text.Length > 0) names[unit.Key] = text;
                    }
                _names = names;
                _namesFrom = File.GetLastWriteTimeUtc(config);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException)
            {
                // Without the names the files are shown by their own names.
            }
        }

        var table = FirstFile(Path.Combine(_paths.TestCopy, "server", "data", "units_config.txt"), Path.Combine(PicturesFolder(_paths), "units_config.txt"));
        if (table != null && File.GetLastWriteTimeUtc(table) != _artFrom)
        {
            try
            {
                var art = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (var line in File.ReadLines(table))
                {
                    if (!line.StartsWith("unit\t", StringComparison.Ordinal)) continue;
                    var fields = line.Split('\t');
                    if (fields.Length > 19 && fields[19].Length > 0) art[fields[1]] = fields[19];
                }
                _art = art;
                _artFrom = File.GetLastWriteTimeUtc(table);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }

    private static string? FirstFile(params string[] files) => files.FirstOrDefault(File.Exists);

    public string Name(string unit) => _names.TryGetValue(unit, out var name) ? name : "";

    public string? Picture(string unit)
    {
        if (!_art.TryGetValue(unit, out var art)) return null;
        var file = art.ToLowerInvariant() + ".png";
        return File.Exists(Path.Combine(PicturesFolder(_paths), "units", file)) ? "https://" + PictureHost + "/units/" + Uri.EscapeDataString(file) : null;
    }
}
