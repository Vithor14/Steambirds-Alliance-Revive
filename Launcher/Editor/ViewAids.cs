using System.Text.Json;
using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

// What the lines of the grid cover, how they are drawn and their color.
internal enum GridCoverage { Everywhere, Floor, OpenFloor }

internal enum GridLineStyle { Lines, Dashes, Dots }

internal enum GridColor { Auto, White, Black, Cyan, Amber, Magenta }

// The grids, guides and snapping of the map editor. These are view settings of the editor only: they never reach a map
// file. The panel behind the bar over the map (and View > Grids and guides) changes them; they are kept in
// map-editor-view.json in the launcher's data folder. The guides the user draws are kept apart (MapGuides.cs).
internal sealed class ViewAids
{
    public static readonly double[] SnapSteps = { 0, 0.25, 0.5, 1, 3, 6, 12 };
    public static readonly int[] HeavyEvery = { 0, 2, 4, 5, 10 };
    public static readonly double[] WallMargins = { 0, 1.5, 3, 4.5, 6 };

    // ------------------------------------------------------------------ grid

    public bool GridOn { get; set; } = true;
    public bool TileLines { get; set; } = true;       // 12 u
    public bool HalfLines { get; set; }               // 6 u (floor pieces)
    public bool CellLines { get; set; }               // 3 u (walls and gates); the wall tools show them in any case
    public bool SnapLines { get; set; }               // the snap step
    public GridCoverage Coverage { get; set; } = GridCoverage.Everywhere;
    public GridLineStyle Style { get; set; } = GridLineStyle.Lines;
    public GridColor Color { get; set; } = GridColor.Auto;
    public int Strength { get; set; } = 30;           // 5..100 percent
    public int Heavy { get; set; }                    // a heavier line every so many tiles (0 = none)
    public bool TileNumbers { get; set; }

    // ------------------------------------------------------------------ guides

    public bool Rulers { get; set; } = true;
    public bool UserGuides { get; set; } = true;
    public bool LockGuides { get; set; }
    public bool WallOutline { get; set; }
    public double WallMargin { get; set; }            // u kept clear of the walls, drawn as a band (0 = none)
    public bool CenterLines { get; set; }
    public bool Crosshair { get; set; }

    // ------------------------------------------------------------------ snapping

    public bool SnapOn { get; set; } = true;
    public double SnapStep { get; set; } = 0.5;       // 0 = free
    public bool SnapToGuides { get; set; } = true;
    public bool SnapToObjects { get; set; } = true;
    public bool SnapToWalls { get; set; }
    public bool SnapToMiddle { get; set; }            // the middle of the step cells instead of their corners

    // A setting changed: the map and the controls that show it are drawn again.
    public event Action? Changed;

    public void Touch() => Changed?.Invoke();

    // Changed, and worth remembering.
    public void Commit()
    {
        Save();
        Changed?.Invoke();
    }

    private static ViewAids? shared;
    public static ViewAids Shared => shared ??= Load();

    // ------------------------------------------------------------------ presets

    public enum Preset { Default, Walls, Precise, Clean }

    // A preset sets what is drawn and how things snap. It leaves the user's guides, color and strength alone.
    public void Apply(Preset preset)
    {
        var from = new ViewAids();
        switch (preset)
        {
            case Preset.Walls:
                from.CellLines = true;
                from.Coverage = GridCoverage.Floor;
                from.WallOutline = true;
                from.SnapToWalls = true;
                from.SnapStep = 3;
                break;
            case Preset.Precise:
                from.SnapLines = true;
                from.CellLines = true;
                from.Crosshair = true;
                from.SnapStep = 1;
                break;
            case Preset.Clean:
                from.GridOn = false;
                from.Rulers = false;
                from.UserGuides = false;
                break;
        }

        GridOn = from.GridOn;
        TileLines = from.TileLines;
        HalfLines = from.HalfLines;
        CellLines = from.CellLines;
        SnapLines = from.SnapLines;
        Coverage = from.Coverage;
        Style = from.Style;
        Heavy = from.Heavy;
        TileNumbers = from.TileNumbers;
        Rulers = from.Rulers;
        UserGuides = from.UserGuides;
        WallOutline = from.WallOutline;
        WallMargin = from.WallMargin;
        CenterLines = from.CenterLines;
        Crosshair = from.Crosshair;
        SnapOn = from.SnapOn;
        SnapStep = from.SnapStep;
        SnapToGuides = from.SnapToGuides;
        SnapToObjects = from.SnapToObjects;
        SnapToWalls = from.SnapToWalls;
        SnapToMiddle = from.SnapToMiddle;
        Commit();
    }

    // ------------------------------------------------------------------ file

    private static string FilePath => Path.Combine(LauncherPaths.DataFolder, "map-editor-view.json");

    private static ViewAids Load()
    {
        var aids = new ViewAids();
        try
        {
            if (!File.Exists(FilePath)) return aids;
            if (JsonNode.Parse(File.ReadAllText(FilePath)) is not JsonObject root) return aids;

            aids.GridOn = Flag(root, "grid", aids.GridOn);
            aids.TileLines = Flag(root, "tileLines", aids.TileLines);
            aids.HalfLines = Flag(root, "halfLines", aids.HalfLines);
            aids.CellLines = Flag(root, "cellLines", aids.CellLines);
            aids.SnapLines = Flag(root, "snapLines", aids.SnapLines);
            aids.Coverage = Choice(root, "coverage", aids.Coverage);
            aids.Style = Choice(root, "style", aids.Style);
            aids.Color = Choice(root, "color", aids.Color);
            aids.Strength = (int)Math.Clamp(Number(root, "strength", aids.Strength), 5, 100);
            int heavy = (int)Number(root, "heavy", aids.Heavy);
            aids.Heavy = HeavyEvery.Contains(heavy) ? heavy : 0;
            aids.TileNumbers = Flag(root, "tileNumbers", aids.TileNumbers);

            aids.Rulers = Flag(root, "rulers", aids.Rulers);
            aids.UserGuides = Flag(root, "guides", aids.UserGuides);
            aids.LockGuides = Flag(root, "lockGuides", aids.LockGuides);
            aids.WallOutline = Flag(root, "wallOutline", aids.WallOutline);
            double margin = Number(root, "wallMargin", aids.WallMargin);
            aids.WallMargin = WallMargins.Contains(margin) ? margin : 0;
            aids.CenterLines = Flag(root, "centerLines", aids.CenterLines);
            aids.Crosshair = Flag(root, "crosshair", aids.Crosshair);

            aids.SnapOn = Flag(root, "snap", aids.SnapOn);
            double step = Number(root, "snapStep", aids.SnapStep);
            aids.SnapStep = SnapSteps.Contains(step) ? step : 0.5;
            aids.SnapToGuides = Flag(root, "snapGuides", aids.SnapToGuides);
            aids.SnapToObjects = Flag(root, "snapObjects", aids.SnapToObjects);
            aids.SnapToWalls = Flag(root, "snapWalls", aids.SnapToWalls);
            aids.SnapToMiddle = Flag(root, "snapMiddle", aids.SnapToMiddle);
        }
        catch (Exception)
        {
            // A file nobody can read is a file with the defaults.
            return new ViewAids();
        }
        return aids;
    }

    public void Save()
    {
        try
        {
            var root = new JsonObject
            {
                ["grid"] = GridOn,
                ["tileLines"] = TileLines,
                ["halfLines"] = HalfLines,
                ["cellLines"] = CellLines,
                ["snapLines"] = SnapLines,
                ["coverage"] = Coverage.ToString(),
                ["style"] = Style.ToString(),
                ["color"] = Color.ToString(),
                ["strength"] = Strength,
                ["heavy"] = Heavy,
                ["tileNumbers"] = TileNumbers,
                ["rulers"] = Rulers,
                ["guides"] = UserGuides,
                ["lockGuides"] = LockGuides,
                ["wallOutline"] = WallOutline,
                ["wallMargin"] = WallMargin,
                ["centerLines"] = CenterLines,
                ["crosshair"] = Crosshair,
                ["snap"] = SnapOn,
                ["snapStep"] = SnapStep,
                ["snapGuides"] = SnapToGuides,
                ["snapObjects"] = SnapToObjects,
                ["snapWalls"] = SnapToWalls,
                ["snapMiddle"] = SnapToMiddle
            };
            TextFiles.WriteAtomic(FilePath, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }), withBom: false);
        }
        catch (Exception)
        {
            // A convenience: a folder that cannot be written only means it is not remembered.
        }
    }

    private static bool Flag(JsonObject root, string key, bool fallback) =>
        root[key] is JsonValue value && value.TryGetValue(out bool flag) ? flag : fallback;

    private static double Number(JsonObject root, string key, double fallback) =>
        root[key] is JsonValue value && value.TryGetValue(out double number) ? number : fallback;

    private static T Choice<T>(JsonObject root, string key, T fallback) where T : struct, Enum =>
        root[key] is JsonValue value && value.TryGetValue(out string? text) && Enum.TryParse(text, true, out T choice) && Enum.IsDefined(choice)
            ? choice
            : fallback;
}
