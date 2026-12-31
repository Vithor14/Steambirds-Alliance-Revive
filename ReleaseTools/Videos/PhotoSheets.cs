using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Security.Cryptography;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools.Videos;

// One numbered picture of a sheet: the units that look like that (several units can share the same art).
internal sealed record Look(int No, List<string> Units);

internal sealed record Sheet(string Place, byte[] Png, List<Look> Looks, string Legend);

// The numbered photo sheets the AI reads: one per place, made with the editor's unit pictures. The AI only answers the number;
// the program knows which units it stands for. A copy of each sheet goes to data\cache\sheets\ with its numbers.
internal sealed class PhotoSheets
{
    private const int Columns = 6, CellWidth = 200, CellHeight = 250, Picture = 172, TitleHeight = 40;

    private readonly AppPaths _paths;
    private readonly UnitCatalog _units;
    private readonly Places _places;

    public PhotoSheets(AppPaths paths, UnitCatalog units, Places places)
    {
        _paths = paths;
        _units = units;
        _places = places;
    }

    private static readonly string[] Order = ["boss", "armed", "unarmed"];

    private readonly SemaphoreSlim _drawing = new(1, 1);

    // Draws off the window, one at a time: several AIs may be starting to read at once.
    public async Task<T> OneAtATime<T>(Func<T> draw, CancellationToken stop = default)
    {
        await _drawing.WaitAsync(stop);
        try { return await Task.Run(draw, stop); }
        finally { _drawing.Release(); }
    }

    // The sheets of these places, with numbers that keep counting from one sheet to the next.
    public List<Sheet> For(IReadOnlyList<string> places)
    {
        var sheets = new List<Sheet>();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var next = 1;
        foreach (var place in places)
        {
            var looks = LooksOf(place, used);
            if (looks.Count == 0) continue;
            foreach (var unit in looks.SelectMany(l => l)) used.Add(unit.Id);

            var numbered = looks.Select((units, i) => new Look(next + i, units.Select(u => u.Id).ToList())).ToList();
            next += looks.Count;
            var sheet = new Sheet(place, Draw(place, looks, numbered), numbered, Legend(looks, numbered));
            Keep(sheet);
            sheets.Add(sheet);
        }
        return sheets;
    }

    // One whole sheet for every place, for someone who opens only the ones that matter (the package for Claude Code): a
    // picture keeps its number on every sheet it is on.
    public List<Sheet> Each(IReadOnlyList<string> places)
    {
        var sheets = new List<Sheet>();
        var numbers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var place in places)
        {
            var looks = LooksOf(place, null);
            if (looks.Count == 0) continue;
            var numbered = looks.Select(units =>
            {
                if (!numbers.TryGetValue(units[0].Art, out var no)) numbers[units[0].Art] = no = numbers.Count + 1;
                return new Look(no, units.Select(u => u.Id).ToList());
            }).ToList();
            sheets.Add(new Sheet(place, Draw(place, looks, numbered), numbered, Legend(looks, numbered)));
        }
        return sheets;
    }

    // The units of a place grouped by their picture, bosses and big ones first.
    private List<List<Unit>> LooksOf(string place, HashSet<string>? used) =>
        _units.All.Where(u => u.Kind != "scenery" && u.Places.Contains(place) && used?.Contains(u.Id) != true)
            .GroupBy(u => u.Art, StringComparer.OrdinalIgnoreCase)
            .OrderBy(g => Array.IndexOf(Order, g.First().Kind))
            .ThenByDescending(g => g.Max(u => u.Size))
            .ThenBy(g => g.Key, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderBy(u => u.Id, StringComparer.OrdinalIgnoreCase).ToList())
            .ToList();

    // The loot as it lies on the ground, without numbers so that none can be answered: an AI takes these small glowing icons
    // for small enemies. Null when this PC has no pictures of them (game files made with an export older than 1.48.0).
    public byte[]? Loot()
    {
        var folder = new[] { GameUnits.PicturesFolder(_paths), Path.Combine(_paths.TestCopy, "editor-assets") }
            .Select(f => Path.Combine(f, "items")).FirstOrDefault(Directory.Exists);
        var files = folder == null ? [] : Directory.GetFiles(folder, "*.png").Order(StringComparer.OrdinalIgnoreCase).ToArray();
        if (files.Length == 0) return null;

        const int columns = 12, cell = 80;
        using var image = new Bitmap(columns * cell, TitleHeight + (files.Length + columns - 1) / columns * cell, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(image);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(58, 74, 94));
        using var font = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel);
        using var red = new SolidBrush(Color.FromArgb(255, 150, 130));
        g.DrawString("LOOT on the ground: NOT enemies. Never list any of these.", font, red, 8, 8);
        for (int i = 0; i < files.Length; i++)
        {
            using var picture = System.Drawing.Image.FromFile(files[i]);
            var scale = Math.Min((cell - 4f) / picture.Width, (cell - 4f) / picture.Height);
            var (w, h) = (picture.Width * scale, picture.Height * scale);
            g.DrawImage(picture, i % columns * cell + (cell - w) / 2, TitleHeight + i / columns * cell + (cell - h) / 2, w, h);
        }

        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        var png = stream.ToArray();
        try
        {
            var cache = Path.Combine(_paths.Data, "cache", "sheets");
            Directory.CreateDirectory(cache);
            File.WriteAllBytes(Path.Combine(cache, "loot.png"), png);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return png;
    }

    // The floor of each open world zone, numbered: what tells the zone when its name is not on screen.
    public byte[] Ground(IReadOnlyList<(string Name, string File)> zones)
    {
        const int width = 300, height = 188, label = 24, columns = 4;
        var rows = (zones.Count + columns - 1) / columns;
        using var image = new Bitmap(columns * width, rows * (height + label), PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(image);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(58, 74, 94));
        using var font = new Font("Segoe UI", 16, FontStyle.Bold, GraphicsUnit.Pixel);
        using var white = new SolidBrush(Color.FromArgb(238, 232, 221));
        for (int i = 0; i < zones.Count; i++)
        {
            int x = i % columns * width, y = i / columns * (height + label);
            g.DrawString($"#{i + 1} {zones[i].Name}", font, white, x + 4, y + 2);
            using var picture = System.Drawing.Image.FromFile(zones[i].File);
            // The middle of the drawing: floor, without the walls of its border.
            var middle = new Rectangle(picture.Width / 4, picture.Height / 4, picture.Width / 2, picture.Height / 2);
            g.DrawImage(picture, new Rectangle(x, y + label, width, height), middle, GraphicsUnit.Pixel);
        }
        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        var png = stream.ToArray();
        try
        {
            var folder = Path.Combine(_paths.Data, "cache", "sheets");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "ground.png"), png);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return png;
    }

    // What the numbers carry besides the picture: how big it is, who it flies with, and the names the game writes above it.
    private static string Legend(List<List<Unit>> looks, List<Look> numbered)
    {
        var numberOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < looks.Count; i++)
            foreach (var unit in looks[i]) numberOf[unit.Id] = numbered[i].No;

        var lines = new List<string>();
        for (int i = 0; i < looks.Count; i++)
        {
            var units = looks[i];
            var names = units.Select(u => u.Name).Where(n => n.Length > 0).Distinct().ToList();
            var with = units.SelectMany(u => u.With).Select(u => numberOf.GetValueOrDefault(u))
                .Where(n => n > 0 && n != numbered[i].No).Distinct().OrderBy(n => n).ToList();
            var line = $"{numbered[i].No}: {(names.Count > 0 ? string.Join(" / ", names) : "no name")}, about {Pixels(units[0].Size)} px wide";
            if (units[0].Kind == "boss") line += ", a boss";
            if (with.Count > 0) line += ", flies with " + string.Join(" ", with.Select(n => "#" + n));
            lines.Add(line);
        }
        return string.Join("\n", lines);
    }

    // One game unit of distance is about 52 px of a video 1280 wide.
    private static int Pixels(double half) => (int)Math.Round(Math.Clamp(half * 2 * 52, 30, 300));

    private byte[] Draw(string place, List<List<Unit>> looks, List<Look> numbered)
    {
        var rows = (looks.Count + Columns - 1) / Columns;
        using var image = new Bitmap(Columns * CellWidth, TitleHeight + rows * CellHeight, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(image);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(58, 74, 94));

        using var title = new Font("Segoe UI", 15, FontStyle.Bold, GraphicsUnit.Pixel);
        using var number = new Font("Segoe UI", 19, FontStyle.Bold, GraphicsUnit.Pixel);
        using var text = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel);
        using var yellow = new SolidBrush(Color.FromArgb(255, 221, 87));
        using var white = new SolidBrush(Color.FromArgb(238, 232, 221));
        using var grey = new SolidBrush(Color.FromArgb(190, 200, 215));
        using var line = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

        g.DrawString($"{_places.Get(place).Name} ({looks.Count} looks)", title, white, 8, 10);
        for (int i = 0; i < looks.Count; i++)
        {
            var x = i % Columns * CellWidth;
            var y = TitleHeight + i / Columns * CellHeight;
            var units = looks[i];
            g.DrawString("#" + numbered[i].No, number, yellow, x + 6, y);

            using (var picture = System.Drawing.Image.FromFile(_units.PictureFile(units[0].Art)))
            {
                var scale = Math.Min((float)Picture / picture.Width, (float)Picture / picture.Height);
                var (w, h) = (picture.Width * scale, picture.Height * scale);
                g.DrawImage(picture, x + (CellWidth - w) / 2, y + 26 + (Picture - h) / 2, w, h);
            }

            var names = units.Select(u => u.Name).Where(n => n.Length > 0).Distinct().ToList();
            g.DrawString(names.Count > 0 ? string.Join(" / ", names) : "(no name)", text, white,
                new RectangleF(x + 6, y + 202, CellWidth - 10, 19), line);
            var tier = units.Max(u => u.Tier);
            g.DrawString($"{(tier > 0 ? "L" + tier + "  " : "")}size {units[0].Size * 2:0.0}{(units.Count > 1 ? "  x" + units.Count : "")}", text, grey,
                new RectangleF(x + 6, y + 222, CellWidth - 10, 19), line);
        }

        using var stream = new MemoryStream();
        image.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }

    private void Keep(Sheet sheet)
    {
        try
        {
            var folder = Path.Combine(_paths.Data, "cache", "sheets");
            Directory.CreateDirectory(folder);
            var name = Convert.ToHexString(SHA256.HashData(sheet.Png))[..16].ToLowerInvariant();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.Png);
            TextFiles.WriteAtomic(Path.Combine(folder, name + ".json"),
                JsonSerializer.Serialize(new { place = sheet.Place, looks = sheet.Looks.Select(l => new { no = l.No, units = l.Units }) }), withBom: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
}
