namespace SteambirdsReleaseTools.Videos.Outline;

// The game draws its radar (MiniRadar.cs) as a picture of the wall grid around the plane, turned 45 degrees (the world's
// orientation) with the plane in the middle; in a dungeon it shows walls and floor and no enemies. This reads one frame of it
// back into that grid: sub-cells of 3 units (those of a map's "floor.drawing"), k along u and l along v, from the plane.
// A frame is exact to the sub-cell, so frames can be fitted together by whole cells, without any drift.

// One frame as cells of the grid around the plane.
internal sealed record RadarCells(IReadOnlyList<(int K, int L, bool Wall)> Cells, int Walls, double Quality);

internal sealed class RadarReader
{
    // Where the wall sub-cell falls, as a share of the circle's radius (measured: 2.85 px at a radius of 80 px, 1080p).
    public const double PeriodShare = 2.85 / 80;

    private const byte Unknown = 0, Floor = 1, Wall = 2;
    private const double Step = 0.5;                // the rotated grid is sampled every half pixel
    private static readonly double Root2 = Math.Sqrt(2);

    private readonly int _width, _height;
    private readonly double _cx, _cy, _radius;
    private readonly byte[] _classes;
    // Every sample of the rotated grid inside the circle: its u and v index and the pixel it falls on.
    private readonly (int I, int J, int Pixel)[] _samples;
    private readonly int _span;                     // samples from the middle to the rim

    // cx, cy and radius: the radar's circle inside the frames given to Read (crops of width × height).
    public RadarReader(int width, int height, double cx, double cy, double radius)
    {
        _width = width;
        _height = height;
        _cx = cx;
        _cy = cy;
        _radius = radius;
        _classes = new byte[width * height];
        _span = (int)(radius * 0.94 / Step);
        var samples = new List<(int, int, int)>();
        for (int j = -_span; j <= _span; j++)
            for (int i = -_span; i <= _span; i++)
            {
                double u = i * Step, v = j * Step;
                if (u * u + v * v > radius * radius * 0.94 * 0.94) continue;
                if (PixelOf(u, v) is var pixel && pixel >= 0) samples.Add((i, j, pixel));
            }
        _samples = [.. samples];
    }

    // The pixel of the crop at (u, v) pixels from the plane along the grid's axes: the radar shows the world's x to the right
    // and y up, and x = (u - v) / √2, y = (u + v) / √2.
    private int PixelOf(double u, double v)
    {
        var x = (int)Math.Round(_cx + (u - v) / Root2);
        var y = (int)Math.Round(_cy - (u + v) / Root2);
        return x < 0 || y < 0 || x >= _width || y >= _height ? -1 : y * _width + x;
    }

    // What each pixel of an rgb24 frame is: the floor's color (the most common one inside the circle), the walls' gray, or
    // something else (the plane's mark, an icon), which counts for nothing.
    private bool Classify(ReadOnlySpan<byte> rgb)
    {
        Span<int> histogram = stackalloc int[3 * 32];
        var inside = 0;
        for (int s = 0; s < _samples.Length; s += 7)
        {
            var at = _samples[s].Pixel * 3;
            histogram[rgb[at] >> 3]++;
            histogram[32 + (rgb[at + 1] >> 3)]++;
            histogram[64 + (rgb[at + 2] >> 3)]++;
            inside++;
        }
        if (inside == 0) return false;
        Span<double> floor = stackalloc double[3];
        for (int c = 0; c < 3; c++)
        {
            int half = inside / 2, seen = 0, bin = 0;
            while (bin < 31 && seen + histogram[c * 32 + bin] < half) seen += histogram[c * 32 + bin++];
            floor[c] = bin * 8 + 4;
        }
        // The walls are a gray of 160 in the game; the video turns it a little.
        ReadOnlySpan<double> wall = [170, 162, 170];
        double dr = wall[0] - floor[0], dg = wall[1] - floor[1], db = wall[2] - floor[2];
        var length = dr * dr + dg * dg + db * db;
        if (length < 3600) return false;            // a floor as light as the walls: nothing can be told apart

        var mark = _radius * 0.14;                   // the plane's dot and the start of its heading line
        foreach (var (_, _, pixel) in _samples)
        {
            var x = pixel % _width - _cx;
            var y = pixel / _width - _cy;
            if (x * x + y * y < mark * mark)
            {
                _classes[pixel] = Unknown;
                continue;
            }
            double r = rgb[pixel * 3] - floor[0], g = rgb[pixel * 3 + 1] - floor[1], b = rgb[pixel * 3 + 2] - floor[2];
            var along = (r * dr + g * dg + b * db) / length;
            double er = r - along * dr, eg = g - along * dg, eb = b - along * db;
            _classes[pixel] = er * er + eg * eg + eb * eb > 45 * 45 || along > 1.4 ? Unknown : along > 0.5 ? Wall : Floor;
        }
        return true;
    }

    // Where the edges between wall and floor fall along u (axis 0) or v, on a grid of that period: the phase, how well they
    // agree on it (0 to 1) and how many there are.
    private (double Phase, double Quality, int Edges) Phase(int axis, double period, byte[] grid, int side)
    {
        double re = 0, im = 0;
        var edges = 0;
        for (int b = 0; b < side; b++)
            for (int a = 0; a + 1 < side; a++)
            {
                var here = axis == 0 ? grid[b * side + a] : grid[a * side + b];
                var next = axis == 0 ? grid[b * side + a + 1] : grid[(a + 1) * side + b];
                if (here == Unknown || next == Unknown || here == next) continue;
                var at = (a - _span + 0.5) * Step;
                var angle = 2 * Math.PI * at / period;
                re += Math.Cos(angle);
                im += Math.Sin(angle);
                edges++;
            }
        if (edges == 0) return (0, 0, 0);
        var phase = Math.Atan2(im, re) / (2 * Math.PI) * period;
        return (phase < 0 ? phase + period : phase, Math.Sqrt(re * re + im * im) / edges, edges);
    }

    private byte[] Grid(out int side)
    {
        side = _span * 2 + 1;
        var grid = new byte[side * side];
        foreach (var (i, j, pixel) in _samples) grid[(j + _span) * side + i + _span] = _classes[pixel];
        return grid;
    }

    // How well the walls of a frame sit on a grid of that period, 0 when the frame is no radar with walls.
    public double Sharpness(ReadOnlySpan<byte> rgb, double period)
    {
        if (!Classify(rgb)) return 0;
        var grid = Grid(out var side);
        var u = Phase(0, period, grid, side);
        var v = Phase(1, period, grid, side);
        return u.Edges < 40 || v.Edges < 40 ? 0 : (u.Quality + v.Quality) / 2;
    }

    // The frame as cells of the game's wall grid, null when it shows no walls (the open world, a menu, a loading screen).
    public RadarCells? Read(ReadOnlySpan<byte> rgb, double period)
    {
        if (!Classify(rgb)) return null;
        var grid = Grid(out var side);
        var u = Phase(0, period, grid, side);
        var v = Phase(1, period, grid, side);
        var quality = (u.Quality + v.Quality) / 2;
        if (u.Edges < 30 || v.Edges < 30 || quality < 0.3) return null;

        var cells = new List<(int, int, bool)>();
        var walls = 0;
        var reach = (int)(_radius / period) + 1;
        var rim = _radius * 0.92;
        for (int l = -reach; l <= reach; l++)
            for (int k = -reach; k <= reach; k++)
            {
                double cu = u.Phase + (k + 0.5) * period, cv = v.Phase + (l + 0.5) * period;
                if (cu * cu + cv * cv > rim * rim) continue;
                int wall = 0, floor = 0;
                for (int a = -1; a <= 1; a++)
                    for (int b = -1; b <= 1; b++)
                    {
                        var pixel = PixelOf(cu + a * period * 0.22, cv + b * period * 0.22);
                        if (pixel < 0) continue;
                        if (_classes[pixel] == Wall) wall++;
                        else if (_classes[pixel] == Floor) floor++;
                    }
                if (wall + floor < 5 || (wall * 2 < floor * 3 && floor * 2 < wall * 3)) continue;
                cells.Add((k, l, wall > floor));
                if (wall > floor) walls++;
            }
        return walls < 12 ? null : new RadarCells(cells, walls, quality);
    }

    // The period that the walls of these frames agree on best, around the one of a circle of this size.
    public static double FindPeriod(RadarReader reader, IReadOnlyList<byte[]> frames, double radius)
    {
        var expected = radius * PeriodShare;
        double best = expected, score = 0;
        for (var period = expected * 0.85; period <= expected * 1.15; period += expected * 0.004)
        {
            var sum = frames.Sum(f => reader.Sharpness(f, period));
            if (sum > score) (best, score) = (period, sum);
        }
        return best;
    }
}
