using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core.GameData;

namespace SteambirdsReleaseTools.Videos;

// The ground of each place for the redrawn scene: the editor's floor and wall pieces laid out as the game lays them, with
// the light and fog of the place's territory. Drawn once into data\cache\bg\ from this PC's own pictures.
internal sealed class Backgrounds
{
    public const string Host = "cache.releasetools.example";
    private const int Width = 1200, Height = 750, Tile = 118;

    private readonly AppPaths _paths;
    private readonly GameUnits _game;
    private readonly Dictionary<string, double> _halves = new(StringComparer.OrdinalIgnoreCase);
    private List<string>? _pieces;

    public Backgrounds(AppPaths paths, GameUnits game)
    {
        _paths = paths;
        _game = game;
    }

    public static string Folder(AppPaths paths) => Path.Combine(paths.Data, "cache", "bg");

    // The address of the place's picture, or null without the pictures or the game data.
    public string? Url(Place place) => FileOf(place) is { } file ? "https://" + Host + "/" + Path.GetFileName(file) : null;

    // The place's picture on disk, drawn when it is not there yet.
    public string? FileOf(Place place)
    {
        var file = Path.Combine(Folder(_paths), Regex.Replace(place.Key, @"[^a-z0-9]+", "-", RegexOptions.IgnoreCase) + ".jpg");
        if (File.Exists(file)) return file;
        try { return Draw(place, file) ? file : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Runtime.InteropServices.ExternalException)
        {
            return null;
        }
    }

    private bool Draw(Place place, string file)
    {
        var pictures = Path.Combine(GameUnits.PicturesFolder(_paths), "ground");
        _game.Refresh();
        if (!Directory.Exists(pictures) || !_game.Config.TryGetValue("territoryTiles", out var tiles)) return false;
        _pieces ??= Directory.EnumerateFiles(pictures, "*.png").Select(f => Path.GetFileNameWithoutExtension(f)).OrderBy(n => n, StringComparer.Ordinal).ToList();
        if (_halves.Count == 0) ReadHalves();

        ConfigNode Value(string tile, string key)
        {
            var current = tile;
            for (int depth = 0; depth < 12 && current.Length > 0; depth++)
            {
                var node = tiles[current];
                if (node.IsMissing) break;
                if (node.Has(key)) return node[key];
                current = node["basedOn"].AsString("");
            }
            return tiles["default"][key];
        }

        var territory = tiles[place.Territory].IsMissing ? "beach" : place.Territory;
        var groundTag = Value(territory, "groundTag").AsString("beach");
        var wallTag = Value(territory, "wallTag").AsString("");
        var floor = Pieces("^" + Regex.Escape(groundTag) + "_center_");
        if (floor.Count == 0) floor = Pieces("^lowlands_center_");
        if (floor.Count == 0) return false;
        var walls = Pieces("^" + Regex.Escape(wallTag.Length > 0 ? wallTag : groundTag) + "_wall_");
        var decor = place.Decor.Length > 0 ? Pieces(place.Decor) : [];
        var fog = Hex(Value(territory, "fogColor").AsString("404860"));
        var key = Hex(Value(territory, "keyColor").AsString("AE8460"));
        var ambient = Hex(Value(territory, "ambientColor").AsString("7F5443"));
        var intensity = Value(territory, "keyIntensity").AsFloat(0.9f);
        var random = new Random(StableSeed(place.Key));

        using var image = new Bitmap(Width, Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(image))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.Clear(Color.FromArgb((int)(fog.R * .3), (int)(fog.G * .3), (int)(fog.B * .3)));
            var cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
            Bitmap Piece(string name)
            {
                if (!cache.TryGetValue(name, out var bitmap)) cache[name] = bitmap = new Bitmap(Path.Combine(pictures, name + ".png")) { Tag = name };
                return bitmap;
            }

            // The floor: an isometric lattice, the back rows first.
            var cells = new List<(double Y, double X, int I, int J)>();
            var q = Tile / Math.Sqrt(2);
            var n = (Width + Height) / Tile + 3;
            for (int i = -n; i < n; i++)
                for (int j = -n; j < n; j++)
                {
                    var x = Width / 2.0 + (i - j) * q;
                    var y = Height / 2.0 + (i + j) * q;
                    if (x > -Tile && x < Width + Tile && y > -Tile && y < Height + Tile) cells.Add((y, x, i, j));
                }
            cells.Sort();
            var edge = new List<(double Y, double X)>();
            var (a, b) = (random.NextDouble() * 6, random.NextDouble() * 6);
            foreach (var (y, x, i, j) in cells)
            {
                Put(g, Piece(floor[random.Next(floor.Count)]), x, y, Tile * 1.02, 45 + 90 * random.Next(4), null);
                // Walls keep to the border so the middle stays readable.
                var away = Math.Sqrt(Math.Pow((x - Width / 2.0) / (Width / 2.0), 2) + Math.Pow((y - Height / 2.0) / (Height / 2.0), 2));
                var lump = Math.Sin(i * 1.3 + a) + Math.Cos(j * 1.1 + b);
                if (away > .62 && (away - .62) * 1.5 + lump * .18 > 1 - place.Walls * 2.4) edge.Add((y, x));
            }

            using var shadow = Shade(0.45f);
            var standing = new List<(string Name, double X, double Y, double Size, int Turn)>();
            if (walls.Count > 0)
                foreach (var (y, x) in edge) standing.Add((walls[random.Next(walls.Count)], x, y - 6, Tile, 45 + 90 * random.Next(4)));
            if (decor.Count > 0)
                for (int k = 0; k < 3; k++)
                {
                    var x = k % 2 == 0 ? 60 + random.NextDouble() * (Width * .3 - 60) : Width * .7 + random.NextDouble() * (Width * .3 - 60);
                    standing.Add((decor[random.Next(decor.Count)], x, 60 + random.NextDouble() * (Height - 120), Tile * .9, 45 + 90 * random.Next(4)));
                }
            foreach (var s in standing) Put(g, Piece(s.Name), s.X + 10, s.Y + 14, s.Size, s.Turn, shadow);
            foreach (var s in standing) Put(g, Piece(s.Name), s.X, s.Y, s.Size, s.Turn, null);
            foreach (var bitmap in cache.Values) bitmap.Dispose();
        }

        using var lit = new Bitmap(Width, Height, PixelFormat.Format24bppRgb);
        using (var g = Graphics.FromImage(lit))
        {
            // The territory's light: each channel of the floor scaled against the Ruins' light, then some fog on top.
            float Factor(int k, int am, int k0, int a0) => (float)Math.Clamp((k * intensity + am) / (k0 * .9 + a0), .45, 1.9) * 1.12f;
            var color = new ColorMatrix
            {
                Matrix00 = Factor(key.R, ambient.R, 0xAE, 0x7F),
                Matrix11 = Factor(key.G, ambient.G, 0x84, 0x54),
                Matrix22 = Factor(key.B, ambient.B, 0x60, 0x43),
            };
            using var attributes = new ImageAttributes();
            attributes.SetColorMatrix(color);
            g.DrawImage(image, new Rectangle(0, 0, Width, Height), 0, 0, Width, Height, GraphicsUnit.Pixel, attributes);
            using (var mist = new SolidBrush(Color.FromArgb(51, fog))) g.FillRectangle(mist, 0, 0, Width, Height);
            using var around = new GraphicsPath();
            around.AddEllipse(-Width * .25f, -Height * .25f, Width * 1.5f, Height * 1.5f);
            using var vignette = new PathGradientBrush(around)
            {
                CenterColor = Color.FromArgb(0, 0, 0, 0),
                SurroundColors = [Color.FromArgb(150, 0, 0, 0)],
                FocusScales = new PointF(.45f, .45f),
            };
            g.FillRectangle(vignette, 0, 0, Width, Height);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
        using var quality = new EncoderParameters(1);
        quality.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
        lit.Save(file, jpeg, quality);
        return true;
    }

    // Draws a piece centred on (x, y), turned; size is the width of a whole floor piece (6 units) in pixels.
    private void Put(Graphics g, Bitmap piece, double x, double y, double size, int turn, ImageAttributes? attributes)
    {
        var name = piece.Tag as string;
        var half = name != null && _halves.TryGetValue(name, out var value) ? value : 3.12;
        var side = (float)Math.Max(8, 2 * half / 6 * size);
        var state = g.Save();
        g.TranslateTransform((float)x, (float)y);
        g.RotateTransform(-turn);
        var into = new RectangleF(-side / 2, -side / 2, side, side);
        if (attributes == null) g.DrawImage(piece, into);
        else g.DrawImage(piece, [new PointF(into.Left, into.Top), new PointF(into.Right, into.Top), new PointF(into.Left, into.Bottom)],
            new RectangleF(0, 0, piece.Width, piece.Height), GraphicsUnit.Pixel, attributes);
        g.Restore(state);
    }

    private static ImageAttributes Shade(float alpha)
    {
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix { Matrix00 = 0, Matrix11 = 0, Matrix22 = 0, Matrix33 = alpha });
        return attributes;
    }

    private void ReadHalves()
    {
        var file = Path.Combine(GameUnits.PicturesFolder(_paths), "thumbs.json");
        if (!File.Exists(file)) return;
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
        if (!doc.RootElement.TryGetProperty("ground", out var ground)) return;
        foreach (var piece in ground.EnumerateObject())
            if (piece.Value.TryGetProperty("half", out var half) && half.TryGetDouble(out var value)) _halves[piece.Name] = value;
    }

    private List<string> Pieces(string pattern) => _pieces!.Where(p => Regex.IsMatch(p, pattern, RegexOptions.IgnoreCase)).ToList();

    private static Color Hex(string text)
    {
        var hex = text.TrimStart('#');
        return hex.Length >= 6 && int.TryParse(hex[..6], System.Globalization.NumberStyles.HexNumber, null, out var value)
            ? Color.FromArgb((value >> 16) & 255, (value >> 8) & 255, value & 255)
            : Color.Gray;
    }

    private static int StableSeed(string text) => text.Aggregate(17, (seed, c) => unchecked(seed * 31 + c));
}
