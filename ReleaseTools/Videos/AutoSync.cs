using System.Numerics;

namespace SteambirdsReleaseTools.Videos;

// By how much a recording and the truth file are apart, found from the movement of the ground. The camera of the game follows
// your plane, so the picture slides the opposite way of the places the truth says it looked at. A few stretches of the
// recording, the ones where the truth says you moved most, are read small and in grey, the slide from one frame to the next is
// measured (phase correlation), and the offset under which both move together is the answer.

// Offset: seconds to add to a second of the video to reach the truth's moment. Strength: how much the two move together (0 to
// 1). Rival: the best of the offsets far from it. Agree: the stretches that give the same answer on their own.
internal sealed record SyncResult(double Offset, double Strength, double Rival, int Agree, int Windows)
{
    public bool Sure => Strength >= 0.2 && Strength >= 1.5 * Rival && Agree * 3 >= Windows * 2;
}

internal static class AutoSync
{
    private const int Fps = 8;
    private const int Wide = 256, High = 128;       // the size the pictures are padded to: powers of two, for the transform
    private const double Seconds = 30;              // of one stretch
    private const int Stretches = 6;
    private const int AtOnce = 3;
    private const double Reach = 30;                // how far past the offset there is (and past none) it is looked for
    private const double Step = 0.05;
    private const double Jump = 30;                 // units a second: faster than that is a teleport or another map
    private const double LeastPath = 15;            // units of movement in a stretch for it to say something
    // The part of the screen that is read: no corners with the HUD, no chat.
    private const double CropX = 0.12, CropY = 0.10, CropW = 0.68, CropH = 0.54;

    // Null when the recording cannot say: the truth does not cover it, or you barely moved.
    public static async Task<SyncResult?> Find(string video, int videoWidth, int videoHeight, double duration, TruthFile truth, long start,
        double around, IProgress<double>? progress, CancellationToken stop)
    {
        var path = new CameraPath(truth, start);
        var length = Math.Min(Seconds, duration);
        var stretches = Choose(path, duration, length, around);
        if (stretches.Count == 0) return null;

        var aspect = videoWidth > 0 && videoHeight > 0 ? (double)videoWidth / videoHeight : 16.0 / 9;
        var scale = Math.Min(Wide / (CropW * aspect), High / CropH);
        var width = (int)Math.Round(CropW * aspect * scale) & ~1;
        var height = (int)Math.Round(CropH * scale) & ~1;
        var filter = Ffmpeg.Every($"{Fps}") + FormattableString.Invariant($",crop=iw*{CropW}:ih*{CropH}:iw*{CropX}:ih*{CropY},scale={width}:{height},format=gray");

        // A few at a time: each is its own ffmpeg, and the decoding is what takes the time.
        var moves = new (double From, (double X, double Y)[] Move)[stretches.Count];
        var finished = 0;
        await Parallel.ForEachAsync(Enumerable.Range(0, stretches.Count), new ParallelOptions { MaxDegreeOfParallelism = AtOnce, CancellationToken = stop }, async (k, token) =>
        {
            var pixels = await Ffmpeg.Gray(video, stretches[k], length, filter, token);
            moves[k] = (stretches[k], Motion(pixels, width, height, token));
            progress?.Report((double)Interlocked.Increment(ref finished) / stretches.Count);
        });
        return await Task.Run(() => Fit(path, [.. moves], around, stop), stop);
    }

    // The stretches where the truth says the camera moved most, none over another.
    private static List<double> Choose(CameraPath path, double duration, double length, double around)
    {
        var candidates = new List<(double From, double Moved)>();
        for (var from = 0.0; from <= Math.Max(0, duration - length); from += 10)
            candidates.Add((from, path.Length(from + around, from + around + length)));
        var chosen = new List<double>();
        foreach (var (from, moved) in candidates.OrderByDescending(c => c.Moved))
        {
            if (moved < LeastPath || chosen.Count >= Stretches) break;
            if (chosen.All(c => Math.Abs(c - from) >= length)) chosen.Add(from);
        }
        chosen.Sort();
        return chosen;
    }

    // How far the picture slid from each frame to the next, in pixels (right, down).
    private static (double X, double Y)[] Motion(byte[] pixels, int width, int height, CancellationToken stop)
    {
        var count = pixels.Length / (width * height);
        if (count < 2) return [];
        // Edges, not colours: the clouds and the glow of shots count less, the drawing of the ground more.
        var edges = new float[count][];
        Parallel.For(0, count, new ParallelOptions { CancellationToken = stop }, i => edges[i] = Edges(pixels, i * width * height, width, height));
        // What stays in place for the whole stretch (the HUD, your own plane) is taken out: it would hold the answer at zero.
        Parallel.For(0, width * height, new ParallelOptions { CancellationToken = stop }, () => new float[count], (p, _, values) =>
        {
            for (var i = 0; i < count; i++) values[i] = edges[i][p];
            Array.Sort(values);
            var median = count % 2 == 1 ? values[count / 2] : (values[count / 2 - 1] + values[count / 2]) / 2;
            for (var i = 0; i < count; i++) edges[i][p] -= median;
            return values;
        }, _ => { });

        var across = Hanning(width);
        var down = Hanning(height);
        var spectra = new Complex[count][];
        Parallel.For(0, count, new ParallelOptions { CancellationToken = stop }, i =>
        {
            var frame = edges[i];
            var mean = 0.0;
            foreach (var value in frame) mean += value;
            mean /= frame.Length;
            var data = new Complex[Wide * High];
            for (var y = 0; y < height; y++)
                for (var x = 0; x < width; x++)
                    data[y * Wide + x] = (frame[y * width + x] - mean) * across[x] * down[y];
            Transform(data, inverse: false);
            spectra[i] = data;
        });

        var move = new (double X, double Y)[count - 1];
        Parallel.For(1, count, new ParallelOptions { CancellationToken = stop }, i =>
        {
            var cross = new Complex[Wide * High];
            var now = spectra[i];
            var before = spectra[i - 1];
            for (var k = 0; k < cross.Length; k++)
            {
                var value = now[k] * Complex.Conjugate(before[k]);
                cross[k] = value / (value.Magnitude + 1e-3);
            }
            Transform(cross, inverse: true);
            var best = 0;
            for (var k = 1; k < cross.Length; k++)
                if (cross[k].Real > cross[best].Real) best = k;
            var px = best % Wide;
            var py = best / Wide;
            move[i - 1] = (px > Wide / 2 ? px - Wide : px, py > High / 2 ? py - High : py);
        });
        return move;
    }

    // The offset under which the measured slide and the movement of the truth's camera go together best.
    private static SyncResult? Fit(CameraPath path, List<(double From, (double X, double Y)[] Move)> moves, double around, CancellationToken stop)
    {
        var low = Math.Min(0, around) - Reach;
        var steps = (int)Math.Round((Math.Max(0, around) + Reach - low) / Step) + 1;
        var all = new double[steps];
        var each = moves.Select(_ => new double[steps]).ToArray();
        Parallel.For(0, steps, new ParallelOptions { CancellationToken = stop }, s =>
        {
            var offset = low + s * Step;
            var total = new Correlation();
            for (var k = 0; k < moves.Count; k++)
            {
                var one = new Correlation();
                var (from, move) = moves[k];
                for (var i = 0; i < move.Length; i++)
                {
                    var a = from + (double)i / Fps + offset;
                    var b = a + 1.0 / Fps;
                    if (!path.Move(a, b, out var dx, out var dy) || Math.Sqrt(dx * dx + dy * dy) >= Jump / Fps) continue;
                    // The camera going right slides the picture left; going up (+Y in the game) slides it down (+Y here).
                    one.Add(move[i].X, -dx);
                    one.Add(move[i].Y, dy);
                }
                each[k][s] = one.Value;
                total.Add(one);
            }
            all[s] = total.Value;
        });

        var best = IndexOfMax(all);
        if (all[best] <= 0) return null;
        // The truth comes twice a second, so the top of the curve is flat: the middle of that top is the answer.
        var top = all[best] * 0.99;
        var (left, right) = (best, best);
        while (left > 0 && all[left - 1] >= top) left--;
        while (right < steps - 1 && all[right + 1] >= top) right++;
        var found = low + (left + right) / 2.0 * Step;
        var far = (int)Math.Round(3 / Step);
        var rival = 0.0;
        for (var s = 0; s < steps; s++)
            if (Math.Abs(s - best) > far) rival = Math.Max(rival, all[s]);
        var agree = each.Count(values =>
        {
            var own = IndexOfMax(values);
            return values[own] > 0.1 && Math.Abs(low + own * Step - found) <= 0.3;
        });
        return new SyncResult(Math.Round(found, 2), Math.Round(all[best], 3), Math.Round(rival, 3), agree, moves.Count);
    }

    private static int IndexOfMax(double[] values)
    {
        var best = 0;
        for (var i = 1; i < values.Length; i++)
            if (values[i] > values[best]) best = i;
        return best;
    }

    // How hard the grey changes around each pixel.
    private static float[] Edges(byte[] pixels, int at, int width, int height)
    {
        var result = new float[width * height];
        for (var y = 0; y < height; y++)
        {
            var row = at + y * width;
            var up = y > 0 ? row - width : row;
            var under = y < height - 1 ? row + width : row;
            float spanY = y > 0 && y < height - 1 ? 2 : 1;
            for (var x = 0; x < width; x++)
            {
                var left = x > 0 ? x - 1 : x;
                var right = x < width - 1 ? x + 1 : x;
                var gx = (pixels[row + right] - pixels[row + left]) / (float)(right - left);
                var gy = (pixels[under + x] - pixels[up + x]) / spanY;
                result[y * width + x] = MathF.Sqrt(gx * gx + gy * gy);
            }
        }
        return result;
    }

    private static double[] Hanning(int size) =>
        Enumerable.Range(0, size).Select(i => size < 2 ? 1 : 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (size - 1))).ToArray();

    // The 2D Fourier transform of a Wide x High picture, in place (the inverse is not scaled: only its peak is used).
    private static void Transform(Complex[] data, bool inverse)
    {
        for (var y = 0; y < High; y++) Line(data, y * Wide, 1, Wide, inverse);
        for (var x = 0; x < Wide; x++) Line(data, x, Wide, High, inverse);
    }

    // Radix-2 over "count" values (a power of two), one every "stride" from "first".
    private static void Line(Complex[] data, int first, int stride, int count, bool inverse)
    {
        for (int i = 1, j = 0; i < count; i++)
        {
            var bit = count >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (data[first + i * stride], data[first + j * stride]) = (data[first + j * stride], data[first + i * stride]);
        }
        for (var length = 2; length <= count; length <<= 1)
        {
            var angle = (inverse ? 2 : -2) * Math.PI / length;
            var turn = new Complex(Math.Cos(angle), Math.Sin(angle));
            for (var i = 0; i < count; i += length)
            {
                var factor = Complex.One;
                for (var k = 0; k < length / 2; k++)
                {
                    var a = first + (i + k) * stride;
                    var b = a + length / 2 * stride;
                    var u = data[a];
                    var v = data[b] * factor;
                    data[a] = u + v;
                    data[b] = u - v;
                    factor *= turn;
                }
            }
        }
    }

    // A Pearson correlation put together value by value.
    private struct Correlation
    {
        private int _count;
        private double _a, _b, _aa, _bb, _ab;

        public void Add(double a, double b)
        {
            _count++;
            _a += a;
            _b += b;
            _aa += a * a;
            _bb += b * b;
            _ab += a * b;
        }

        public void Add(Correlation other)
        {
            _count += other._count;
            _a += other._a;
            _b += other._b;
            _aa += other._aa;
            _bb += other._bb;
            _ab += other._ab;
        }

        public readonly double Value
        {
            get
            {
                if (_count < 40) return 0;
                var va = _aa - _a * _a / _count;
                var vb = _bb - _b * _b / _count;
                return va > 1e-9 && vb > 1e-9 ? (_ab - _a * _b / _count) / Math.Sqrt(va * vb) : 0;
            }
        }
    }

    // Where the camera of the truth was at any second of the video (at offset 0), between the half-second samples.
    private sealed class CameraPath
    {
        private readonly double[] _t, _x, _y;
        private readonly bool[] _dead;

        public CameraPath(TruthFile truth, long start)
        {
            var count = truth.Samples.Count;
            _t = new double[count];
            _x = new double[count];
            _y = new double[count];
            _dead = new bool[count];
            for (var i = 0; i < count; i++)
            {
                var sample = truth.Samples[i];
                (_t[i], _x[i], _y[i], _dead[i]) = ((sample.At - start) / 1000.0, sample.X, sample.Y, sample.Dead);
            }
        }

        // How far it went between two moments; false outside the truth and while the plane is down.
        public bool Move(double a, double b, out double dx, out double dy)
        {
            dx = dy = 0;
            if (_t.Length < 2 || a < _t[0] || b > _t[^1] || !At(a, out var x1, out var y1) || !At(b, out var x2, out var y2)) return false;
            (dx, dy) = (x2 - x1, y2 - y1);
            return true;
        }

        // The length of the way between two moments, jumps and the time down left out.
        public double Length(double a, double b)
        {
            var sum = 0.0;
            for (var i = 1; i < _t.Length; i++)
            {
                if (_t[i - 1] < a || _t[i] >= b || _dead[i - 1] || _dead[i]) continue;
                var step = Math.Sqrt((_x[i] - _x[i - 1]) * (_x[i] - _x[i - 1]) + (_y[i] - _y[i - 1]) * (_y[i] - _y[i - 1]));
                if (step < Jump * (_t[i] - _t[i - 1])) sum += step;
            }
            return sum;
        }

        private bool At(double when, out double x, out double y)
        {
            var high = Array.BinarySearch(_t, when);
            if (high < 0) high = ~high;
            high = Math.Clamp(high, 1, _t.Length - 1);
            var low = high - 1;
            var part = _t[high] > _t[low] ? (when - _t[low]) / (_t[high] - _t[low]) : 0;
            part = Math.Clamp(part, 0, 1);
            x = _x[low] + (_x[high] - _x[low]) * part;
            y = _y[low] + (_y[high] - _y[low]) * part;
            return !_dead[low] && !_dead[high];
        }
    }
}
