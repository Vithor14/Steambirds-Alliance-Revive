using System.Globalization;

// The units a map places one by one, and what one position may add to its group (docs/map-format.md):
//   "delay": the unit appears this many seconds after the trigger of its room (the room wakes: the player comes in, the drill
//            gets there, a wave arrives, a condition is met);
//   "maxBulletsPerSecond": this unit's own bullet limit;
//   "also": another unit on the same spot (the stone tower of a turret), from the start of the dungeon or together with it.
public static partial class DungeonServer
{
    // Creates the unit of one position and the "also" unit that comes with it. Returns the shortId of the unit (0 = none).
    private static int Place(Session s, string type, DungeonMapData.PosDef pos, RoomState room, bool waiting, bool forceRoomGroup,
        double now, Action<string, string> log)
    {
        SpawnAlsoWithUnit(s, pos, room, waiting, now, log);
        int id = SpawnAtGrid(s, type, pos.U, pos.V, pos.Rot, room, waiting, forceRoomGroup, 0, now, log);
        LimitBullets(s, id, pos);
        return id;
    }

    private static void SpawnAlsoWithUnit(Session s, DungeonMapData.PosDef pos, RoomState room, bool waiting, double now,
        Action<string, string> log)
    {
        if (pos.Also is { AtStart: false } also && also.Type.Length > 0)
            SpawnAtGrid(s, also.Type, pos.U, pos.V, also.Rot, room, waiting, false, 0, now, log);
    }

    private static void LimitBullets(Session s, int id, DungeonMapData.PosDef pos)
    {
        if (id != 0 && pos.MaxBulletsPerSecond != 0f) Enemies.SetUnitBulletLimit(s.Connection, id, pos.MaxBulletsPerSecond);
    }

    // A position with a "delay": the unit is created that long after its room's trigger. The room is not clear before it came.
    private static void PlaceLater(Session s, RoomState room, string type, DungeonMapData.PosDef pos, bool forceRoomGroup, double now,
        Action<string, string> log)
    {
        room.Delayed++;
        NoteDigDelay(s, type, 1);
        Schedule(s, now + pos.Delay, "delayed unit", time =>
        {
            room.Delayed--;
            NoteDigDelay(s, type, -1);
            if (room.Skipped) return;   // a jump left the room behind
            int id = Place(s, type, pos, room, false, forceRoomGroup, time, log);
            if (id == 0) return;
            Bark(s, id, type, "onWake");
            if (Enemies.GetEnemyType(s.Data!.Key(type)) is { Boss: true } boss) Chat(s, boss.Name + "!");
            log("DUNGEON", "[dungeon] '" + type + "' appeared in room '" + room.Name + "' after " +
                pos.Delay.ToString("0.##", CultureInfo.InvariantCulture) + " s");
        });
    }

    // The "also" units that are in the world from the start ("atStart"): the stone towers wait for their turrets.
    private static void SpawnAlsoAtStart(Session s, double now, Action<string, string> log)
    {
        if (s.Data == null) return;
        int made = 0;
        foreach (DungeonMapData.EncounterDef enc in s.Data.Encounters)
        {
            if (!s.RoomsByName.TryGetValue(enc.Room, out RoomState? room)) continue;
            foreach (DungeonMapData.PlacedUnits placed in DungeonMapData.AllUnits(enc))
                made += SpawnAtStart(s, placed, room, now, log);
        }
        // A unit of "freeEnemies" has a room of its own, made before this runs.
        foreach (FreeSpawn free in s.FreePending)
        {
            if (free.Pos.Also is { AtStart: true } also && also.Type.Length > 0 &&
                SpawnAtGrid(s, also.Type, free.Pos.U, free.Pos.V, also.Rot, free.Room, true, false, 0, now, log) != 0) made++;
        }
        if (made > 0) log("DUNGEON", "[dungeon] " + made + " unit(s) in place from the start");
    }

    private static int SpawnAtStart(Session s, DungeonMapData.PlacedUnits placed, RoomState room, double now, Action<string, string> log)
    {
        int made = 0;
        foreach (DungeonMapData.PosDef pos in placed.Pos ?? new List<DungeonMapData.PosDef>())
        {
            if (pos.Also is { AtStart: true } also && also.Type.Length > 0 &&
                SpawnAtGrid(s, also.Type, pos.U, pos.V, also.Rot, room, true, false, 0, now, log) != 0) made++;
        }
        return made;
    }
}
