using System.Drawing;
using System.Drawing.Imaging;

namespace SteambirdsReleaseTools.Videos.Outline;

// A piece of an outline as a picture for the map editor's tracing image: the walls, the floor inside them tinted and the rest
// clear, 8 pixels to a sub-cell of 3 units, u to the right and v up (the editor's view). Lines is the same as a map's
// "floor.drawing": '#' wall, '.' floor, '-' nothing, the first line at the top.
internal sealed record OutlinePicture(byte[] Png, int Width, int Height, IReadOnlyList<string> Lines)
{
    public const int Pixels = 8;
    public const double UnitsPerPixel = 3.0 / Pixels;

    public static OutlinePicture Of(OutlinePiece piece)
    {
        var floor = piece.Floor();
        var walls = piece.All.Where(c => c.Wall).Select(c => (c.I, c.J)).ToHashSet();
        var all = walls.Concat(floor).ToList();
        if (all.Count == 0) return new OutlinePicture([], 0, 0, []);
        int i0 = all.Min(c => c.I) - 1, i1 = all.Max(c => c.I) + 1, j0 = all.Min(c => c.J) - 1, j1 = all.Max(c => c.J) + 1;

        var lines = new List<string>();
        for (int j = j1; j >= j0; j--)
            lines.Add(new string(Enumerable.Range(i0, i1 - i0 + 1).Select(i => walls.Contains((i, j)) ? '#' : floor.Contains((i, j)) ? '.' : '-').ToArray()));

        using var picture = new Bitmap(lines[0].Length * Pixels, lines.Count * Pixels, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(picture))
        using (var wall = new SolidBrush(Color.FromArgb(255, 122, 38)))
        using (var ground = new SolidBrush(Color.FromArgb(46, 255, 255, 255)))
        {
            g.Clear(Color.Transparent);
            for (int row = 0; row < lines.Count; row++)
                for (int column = 0; column < lines[row].Length; column++)
                    if (lines[row][column] != '-') g.FillRectangle(lines[row][column] == '#' ? wall : ground, column * Pixels, row * Pixels, Pixels, Pixels);
        }
        using var png = new MemoryStream();
        picture.Save(png, ImageFormat.Png);
        return new OutlinePicture(png.ToArray(), picture.Width, picture.Height, lines);
    }
}
