namespace SteambirdsReleaseTools.Videos.Outline;

// Fits the frames of the radar together (RadarReader.cs) on the game's wall grid: each new frame is slid by whole cells until
// its walls fall on the ones already seen. A frame that fits nowhere (another floor, a teleport, a death) starts a new piece;
// at the end, pieces that are parts of one place are joined.

// One piece of a map: how often each cell was seen, and how often as wall.
internal sealed class OutlinePiece
{
    private readonly Dictionary<(int I, int J), (int Seen, int Wall)> _cells = [];
    private readonly HashSet<(int I, int J)> _path = [];     // where the plane was: floor

    public int Frames { get; private set; }
    public List<(double From, double To)> Times { get; } = [];
    public int Cells => _cells.Count;
    public int Walls => _cells.Values.Count(IsWall);

    private static bool IsWall((int Seen, int Wall) c) => c.Wall * 2 > c.Seen;

    // 0 never seen, 1 floor, 2 wall.
    public int At(int i, int j) => _cells.TryGetValue((i, j), out var c) ? IsWall(c) ? 2 : 1 : 0;

    public IEnumerable<(int I, int J, bool Wall)> All => _cells.Select(p => (p.Key.I, p.Key.J, IsWall(p.Value)));

    // The floor the plane could reach from where it flew: the rest of what the radar saw around is the void outside. It is
    // spread by blocks of 2 by 2 cells, so that it does not slip through an opening one cell wide (a gate the radar does not
    // draw) and paint everything outside.
    public HashSet<(int I, int J)> Floor()
    {
        bool Free((int I, int J) b) => At(b.I, b.J) != 2 && At(b.I + 1, b.J) != 2 && At(b.I, b.J + 1) != 2 && At(b.I + 1, b.J + 1) != 2;
        bool Known((int I, int J) b) => At(b.I, b.J) + At(b.I + 1, b.J) + At(b.I, b.J + 1) + At(b.I + 1, b.J + 1) == 4;

        var reached = new HashSet<(int I, int J)>();
        var open = new Stack<(int I, int J)>(_path.Where(Free));
        while (open.Count > 0)
        {
            var (i, j) = open.Pop();
            if (!reached.Add((i, j))) continue;
            foreach (var next in new[] { (i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1) })
                if (!reached.Contains(next) && Free(next) && Known(next)) open.Push(next);
        }
        return reached.SelectMany(b => new[] { (b.I, b.J), (b.I + 1, b.J), (b.I, b.J + 1), (b.I + 1, b.J + 1) }).Where(c => At(c.Item1, c.Item2) != 2).ToHashSet();
    }

    private void Add(int i, int j, int seen, int wall)
    {
        _cells.TryGetValue((i, j), out var c);
        _cells[(i, j)] = (c.Seen + seen, c.Wall + wall);
    }

    public void Put(RadarCells frame, int di, int dj, double t)
    {
        foreach (var (k, l, wall) in frame.Cells) Add(k + di, l + dj, 1, wall ? 1 : 0);
        // The plane is at the middle of the radar, on the corner of the four cells around it.
        _path.UnionWith([(di, dj), (di - 1, dj), (di, dj - 1), (di - 1, dj - 1)]);
        Frames++;
        Seen(t, t);
    }

    private void Seen(double from, double to)
    {
        for (int n = 0; n < Times.Count; n++)
            if (from <= Times[n].To + 3 && to >= Times[n].From - 3)
            {
                Times[n] = (Math.Min(Times[n].From, from), Math.Max(Times[n].To, to));
                return;
            }
        Times.Add((from, to));
    }

    public void Join(OutlinePiece other, int di, int dj)
    {
        foreach (var (key, c) in other._cells) Add(key.I + di, key.J + dj, c.Seen, c.Wall);
        _path.UnionWith(other._path.Select(c => (c.I + di, c.J + dj)));
        Frames += other.Frames;
        foreach (var (from, to) in other.Times) Seen(from, to);
        Times.Sort();
    }
}

internal sealed class OutlineBuilder
{
    private const double Good = 0.6;                // share of the walls that agree for a frame to be taken
    private readonly List<OutlinePiece> _pieces = [];
    private OutlinePiece? _piece;
    private int _di, _dj, _vi, _vj, _lost;

    public int Taken { get; private set; }
    public int Pieces => _pieces.Count;

    // How well a frame's walls fall on the piece's at that offset: agreeing walls over all of them, 0 with too little overlap.
    private static double Fit(OutlinePiece piece, RadarCells frame, int di, int dj)
    {
        int agree = 0, differ = 0, known = 0;
        foreach (var (k, l, wall) in frame.Cells)
        {
            var there = piece.At(k + di, l + dj);
            if (there == 0) continue;
            known++;
            if (wall) { if (there == 2) agree++; else differ++; }
            else if (there == 2) differ++;
        }
        return agree + differ < 16 || known < 80 ? 0 : agree / (double)(agree + differ);
    }

    private (double Fit, int I, int J) Search(OutlinePiece piece, RadarCells frame, int i0, int j0, int reach)
    {
        var best = (Fit: 0.0, I: i0, J: j0);
        for (int dj = -reach; dj <= reach; dj++)
            for (int di = -reach; di <= reach; di++)
            {
                var fit = Fit(piece, frame, i0 + di, j0 + dj);
                // Of two that fit the same, the smaller step wins: along a straight corridor many offsets look alike.
                if (fit > best.Fit + 1e-9) best = (fit, i0 + di, j0 + dj);
                else if (fit > best.Fit - 1e-9 && Math.Abs(di) + Math.Abs(dj) < Math.Abs(best.I - i0) + Math.Abs(best.J - j0)) best = (fit, i0 + di, j0 + dj);
            }
        return best;
    }

    public void Add(RadarCells? frame, double t)
    {
        if (frame == null)
        {
            _lost++;
            return;
        }
        if (_piece != null)
        {
            var found = Search(_piece, frame, _di + _vi, _dj + _vj, 8);
            if (found.Fit < Good) found = Search(_piece, frame, _di, _dj, 24);
            if (found.Fit >= Good)
            {
                (_vi, _vj) = _lost == 0 ? (found.I - _di, found.J - _dj) : (0, 0);
                (_di, _dj, _lost) = (found.I, found.J, 0);
                _piece.Put(frame, _di, _dj, t);
                Taken++;
                return;
            }
            // One bad frame (an explosion over the radar, a flash) is left out; a change that lasts starts a new piece.
            if (++_lost < 4) return;
        }
        _piece = new OutlinePiece();
        _pieces.Add(_piece);
        (_di, _dj, _vi, _vj, _lost) = (0, 0, 0, 0, 0);
        _piece.Put(frame, 0, 0, t);
        Taken++;
    }

    // The offset that puts the small piece's walls on the big one's, when one clearly does.
    private static (int I, int J)? Place(OutlinePiece big, OutlinePiece small)
    {
        var walls = small.All.Where(c => c.Wall).Select(c => (c.I, c.J)).ToList();
        if (walls.Count < 40 || big.Walls < 40) return null;
        var there = big.All.Where(c => c.Wall).Select(c => (c.I, c.J)).ToList();
        // Every offset that puts some wall of one on some wall of the other gets a vote for each such pair.
        var votes = new Dictionary<(int, int), int>();
        var every = Math.Max(1, walls.Count / 400);
        for (int n = 0; n < walls.Count; n += every)
            foreach (var (bi, bj) in there)
            {
                var offset = (bi - walls[n].I, bj - walls[n].J);
                votes[offset] = votes.GetValueOrDefault(offset) + 1;
            }
        var all = small.All.ToList();
        (double Fit, int I, int J) best = (0, 0, 0);
        foreach (var ((di, dj), _) in votes.OrderByDescending(v => v.Value).Take(60))
        {
            int agree = 0, differ = 0;
            foreach (var (i, j, wall) in all)
            {
                var other = big.At(i + di, j + dj);
                if (other == 0) continue;
                if (wall) { if (other == 2) agree++; else differ++; }
                else if (other == 2) differ++;
            }
            if (agree < 60) continue;
            var fit = agree / (double)(agree + differ);
            if (fit > best.Fit) best = (fit, di, dj);
        }
        return best.Fit >= 0.82 ? (best.I, best.J) : null;
    }

    // The pieces worth keeping, the biggest first: parts of one place joined, scraps of a few frames dropped.
    public List<OutlinePiece> Finish()
    {
        var pieces = _pieces.OrderByDescending(p => p.Walls).ToList();
        for (bool joined = true; joined;)
        {
            joined = false;
            for (int a = 0; a < pieces.Count && !joined; a++)
                for (int b = a + 1; b < pieces.Count && !joined; b++)
                    if (Place(pieces[a], pieces[b]) is var (di, dj))
                    {
                        pieces[a].Join(pieces[b], di, dj);
                        pieces.RemoveAt(b);
                        joined = true;
                    }
        }
        return pieces.Where(p => p.Frames >= 6 && p.Walls >= 60).OrderByDescending(p => p.Walls).ToList();
    }
}
