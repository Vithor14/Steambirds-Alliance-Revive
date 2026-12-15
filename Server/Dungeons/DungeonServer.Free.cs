using Lidgren.Network;

public static partial class DungeonServer
{
    // ================================================================== free enemies

    // "freeEnemies" of a map: units that belong to no room. They never count to clear a room, they may fly anywhere on the
    // floor (walls stop them), each is born when a live player is SpawnAheadTiles from its place and sleeps until a player
    // comes within "values.freeWakeDistance" (u) or hits it. One with "wakes": "death:<type>" appears when that type dies,
    // already fighting, like the deferred units of a room. A reconstruction for community maps (the map editor makes them):
    // the rooms of the dungeons of the game held every enemy.
    //
    // Each one has a "room" of its own that is not in Session.Rooms: that gives it an enemy group of its own (so one waking
    // does not wake the others, and each is hidden from far away by itself) and a place for what it summons or leaves.

    private const float DefaultFreeWakeDistance = 24f;   // u (two tiles)
    private const float FreeViewTiles = SpawnAheadTiles; // a player's client knows a free unit this close (in tiles)

    private sealed class FreeSpawn
    {
        public RoomState Room = null!;
        public DungeonMapData.PlacedUnits Units = null!;
        public DungeonMapData.PosDef Pos = null!;
    }

    private static void SetupFreeUnits(Session s)
    {
        if (s.Data == null || s.Data.FreeEnemies.Count == 0) return;
        Ground.Rect floor = FloorBounds(s);
        int index = 0;
        foreach (DungeonMapData.PlacedUnits placed in s.Data.FreeEnemies)
        {
            foreach (DungeonMapData.PosDef pos in placed.Pos ?? new List<DungeonMapData.PosDef>())
            {
                index++;
                string name = "free:" + index.ToString(Inv);
                var room = new RoomState
                {
                    Name = name,
                    Index = -1,
                    Area = floor,
                    Encounter = new DungeonMapData.EncounterDef { Room = name },
                    Free = true
                };
                s.FreePending.Add(new FreeSpawn { Room = room, Units = placed, Pos = pos });
            }
        }
    }

    // The rectangle around every floor tile of the map, in tiles: the area of the free units (they go anywhere on it).
    private static Ground.Rect FloorBounds(Session s)
    {
        if (s.Plant == null || s.Plant.Count == 0) return new Ground.Rect(-60f, 60f, -60f, 60f);
        int minA = int.MaxValue, maxA = int.MinValue, minB = int.MaxValue, maxB = int.MinValue;
        foreach ((int a, int b) in s.Plant.Tiles)
        {
            minA = Math.Min(minA, a);
            maxA = Math.Max(maxA, a);
            minB = Math.Min(minB, b);
            maxB = Math.Max(maxB, b);
        }
        return new Ground.Rect(minA, maxA + 1, minB, maxB + 1);
    }

    // A live player at (pa, pb), in tiles: the free units near it are born.
    private static void UpdateFreeUnits(Session s, float pa, float pb, double now, Action<string, string> log)
    {
        for (int i = s.FreePending.Count - 1; i >= 0; i--)
        {
            FreeSpawn free = s.FreePending[i];
            bool conditional = !string.IsNullOrWhiteSpace(free.Units.Wakes);
            if (conditional)
            {
                if (!DungeonMapData.Check(free.Units.Wakes, n => RoomCleared(s, n), t => s.DeadTypes.Contains(t))) continue;
            }
            else
            {
                float da = free.Pos.U / Ground.CellSize - pa;
                float db = free.Pos.V / Ground.CellSize - pb;
                if (da * da + db * db > SpawnAheadTiles * SpawnAheadTiles) continue;
            }
            s.FreePending.RemoveAt(i);
            if (free.Pos.Delay > 0f)
            {
                PlaceLater(s, free.Room, free.Units.Type, free.Pos, false, now, log);
                continue;
            }
            int id = Place(s, free.Units.Type, free.Pos, free.Room, !conditional, false, now, log);
            if (id != 0 && !conditional) Enemies.SetAsleep(s.Connection, id, true, FreeWakeDistance(s));
        }
    }

    private static float FreeWakeDistance(Session s)
    {
        if (s.Data?.File.Values != null && s.Data.File.Values.TryGetValue("freeWakeDistance", out float distance) && distance > 0f)
            return distance;
        return DefaultFreeWakeDistance;
    }

    // The part of UpdateEnemyView for free units: a player's client knows one while the plane is close to it (and half a tile
    // further once it knows it), so the arrows at the edge of the screen do not point at every free unit of the dungeon.
    private static void HideFreeUnits(Session s, float pa, float pb, HashSet<RoomState> seen, HashSet<string> hidden)
    {
        var near = new HashSet<RoomState>();
        var all = new HashSet<RoomState>();
        foreach (Tracked t in s.Units.Values)
        {
            if (!t.Room.Free || t.Gone) continue;
            all.Add(t.Room);
            Ground.ToGrid(t.X, t.Y, out float a, out float b);
            float reach = seen.Contains(t.Room) ? FreeViewTiles + 0.5f : FreeViewTiles;
            if ((a - pa) * (a - pa) + (b - pb) * (b - pb) <= reach * reach) near.Add(t.Room);
        }
        foreach (RoomState room in all)
        {
            if (near.Contains(room))
            {
                seen.Add(room);
                continue;
            }
            seen.Remove(room);
            hidden.Add(room.Group);
            hidden.Add(room.Extra);
        }
    }

    // A player who joins a running dungeon knows none of them until the plane has a position.
    private static void HideAllFreeUnits(Session s, HashSet<string> hidden)
    {
        foreach (Tracked t in s.Units.Values)
        {
            if (!t.Room.Free || t.Gone) continue;
            hidden.Add(t.Room.Group);
            hidden.Add(t.Room.Extra);
        }
    }
}
