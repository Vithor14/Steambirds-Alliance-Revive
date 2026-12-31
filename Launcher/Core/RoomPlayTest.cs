using SteambirdsProcedural;

namespace SteambirdsLauncher.Core;

// "Play test" of a room: a small dungeon laid by hand with the same builder and assembler the server uses, to be opened in the game through the map test
// server:
//   - the plane starts in the middle of an entrance room: a start room of the dungeon, or a blank one (RoomModel.BlankEntrance) when there is none to use
//     (none besides the room under test, or none that fits beside it);
//   - the room under test is beside it, turned as it is drawn;
//   - a copy of the room under test hangs on each of its other doors where one fits. A door with no place for a copy stays a wall, as in a dungeon.
// No gates. Only the room under test has the exit, when it is a boss room.
internal static class RoomPlayTest
{
    // A test map is not held to the extent limit of the dungeon: the client keeps 54 tiles on each side of the origin of a map.
    private const int MaxExtentTiles = 100;
    // The search for the most copies: how many places are considered for each door, and how many are tried before the best so far is kept.
    private const int PlacesPerDoor = 8;
    private const int CopyTrials = 100;
    private const int SearchMillis = 1500;     // for a room with very many doors: the best found by then is taken

    // The map as text, how many copies of the room it holds, and how many doors the room has besides the one it is entered by.
    internal sealed record TestMap(string Text, int Copies, int Exits);

    // Throws InvalidOperationException with the reason when the map cannot be made.
    public static TestMap Make(string dungeon, RoomFile room)
    {
        string? path = ProceduralPreview.PathOf(dungeon);
        if (path == null) throw new InvalidOperationException(L.F("there is no folder procedural_dungeons\\{0}", dungeon));
        ProceduralFolder folder = ProceduralFolder.Load(path);
        if (folder.Errors.Count > 0) throw new InvalidOperationException(string.Join("; ", folder.Errors));

        IEnumerable<RoomFile> starts = folder.Rooms(RoomType.Start)
            .Where(r => r.Weight > 0 && !string.Equals(r.Id, room.Id, StringComparison.Ordinal))
            .OrderByDescending(r => r.Weight);
        LayoutBuilder builder = Lay(folder, starts, room) ?? Lay(folder, new[] { BlankEntrance() }, room)
            ?? throw new InvalidOperationException(L.T("no entrance room can be joined to a door of this room"));

        var layout = new GeneratedLayout
        {
            Builder = builder,
            Roles = builder.Rooms.Select(r => RoleOf(r.Index, room.Type)).ToArray(),
            Seed = 1,
            RouteLength = 2,
            Gated = new bool[builder.Rooms.Count]
        };
        string text = DungeonAssembler.Assemble(layout, folder, "room_test_" + room.Id).ToText();
        return new TestMap(text, builder.Rooms.Count - 2, builder.Rooms[1].Doors.Count - 1);
    }

    // Where the map of a room test is saved (a private folder, outside the release).
    public static string FileOf(string dungeon, string roomId)
    {
        string directory = Path.Combine(LauncherPaths.ServerFolder, "maptest", "layouts");
        Directory.CreateDirectory(directory);
        return Path.Combine(directory, dungeon + "_room_" + roomId + ".json");
    }

    // Room 0 is the entrance, room 1 the room under test (the end of the route, so the exit is its own), the others are its copies, one branch each.
    private static RoomRole RoleOf(int index, RoomType type) => index switch
    {
        0 => new RoomRole { RoomIndex = 0, Type = RoomType.Start, RouteIndex = 0 },
        1 => new RoomRole { RoomIndex = 1, Type = type, RouteIndex = 1, Parent = 0 },
        _ => new RoomRole { RoomIndex = index, Type = type, BranchAt = 1, BranchStep = 1, Parent = 1 }
    };

    private static RoomFile BlankEntrance()
    {
        RoomModel model = RoomModel.BlankEntrance();
        return RoomFile.Parse(model.ToJson(), model.Id, model.Type, new RoomLimits()).Room!;
    }

    // The entrance, the room and its copies, with the entrance and the door of the room that give the most copies (then the shortest corridors, then the
    // first door of the room). Null when no entrance can be joined to the room.
    private static LayoutBuilder? Lay(ProceduralFolder folder, IEnumerable<RoomFile> entrances, RoomFile room)
    {
        LayoutBuilder? best = null;
        (int Copies, int Tiles, int Door) score = default;
        LayoutBuilder NewBuilder() => new LayoutBuilder(folder.Settings.ToConnectorLimits(), folder.Settings.ToLoopLimits(), MaxExtentTiles);
        // one copy for each tile with a door, but for the tile the room is entered by (one exit per tile)
        int most = room.Doors.Select(d => d.Boundary).Distinct().Count() - 1;
        var clock = System.Diagnostics.Stopwatch.StartNew();

        foreach (RoomFile entrance in entrances)
        {
            for (int turn = 0; turn < 4; turn++)
            {
                LayoutBuilder probe = NewBuilder();
                PlacedRoom first = probe.AddFirst(entrance, turn);
                foreach (PlacedDoor door in first.Doors)
                {
                    // the room is not turned, and each of its doors is joined the shortest way
                    List<Attachment> ways = Places(probe, door, room, folder.Settings).Where(a => a.Rot == 0)
                        .GroupBy(a => a.DoorIndex).Select(g => g.First()).ToList();
                    foreach (Attachment way in ways)
                    {
                        LayoutBuilder builder = NewBuilder();
                        PlacedRoom start = builder.AddFirst(entrance, turn);
                        AddCopies(builder, builder.Attach(start.Doors[door.Index], way), room, folder.Settings);
                        (int Copies, int Tiles, int Door) found = (builder.Rooms.Count - 2, builder.Connections.Sum(c => c.Connector.Tiles.Length), way.DoorIndex);
                        if (best == null || (-found.Copies, found.Tiles, found.Door).CompareTo((-score.Copies, score.Tiles, score.Door)) < 0)
                        {
                            best = builder;
                            score = found;
                        }
                        if (score.Copies == most || clock.ElapsedMilliseconds > SearchMillis) return best;
                    }
                }
            }
        }
        return best;
    }

    // Where a room can hang on a door: touching first, then the shortest corridors, not turned before turned.
    private static IEnumerable<Attachment> Places(LayoutBuilder builder, PlacedDoor door, RoomFile room, DungeonSettings settings) =>
        builder.Attachments(door, room)
            .Where(a => !settings.Generator.OneTile || a.Connector.Tiles.Length == 1)
            .OrderBy(a => a.Connector.Tiles.Length)
            .ThenBy(a => a.Rot);

    // Hangs as many copies of the room as fit on the other doors of `tested`: the first place of each door, and other places when that one is in the way
    // of a later door.
    private static void AddCopies(LayoutBuilder builder, PlacedRoom tested, RoomFile room, DungeonSettings settings)
    {
        var chosen = new List<(PlacedDoor Door, Attachment Place)>();
        var best = new List<(PlacedDoor Door, Attachment Place)>();
        int trials = CopyTrials;
        // where a copy could hang on each door before there is any copy (found once: it is the slow part)
        List<Attachment>[] places = tested.Doors.Select(d => Places(builder, d, room, settings).ToList()).ToArray();

        void Fill(int index)
        {
            if (chosen.Count > best.Count) best = new List<(PlacedDoor, Attachment)>(chosen);
            if (index >= tested.Doors.Count || chosen.Count + tested.Doors.Count - index <= best.Count || trials <= 0) return;
            PlacedDoor door = tested.Doors[index];
            if (door.Available)
            {
                foreach (Attachment place in places[index].Where(builder.StillFits).Take(PlacesPerDoor).ToList())
                {
                    if (trials-- <= 0) break;
                    builder.Attach(door, place);
                    chosen.Add((door, place));
                    Fill(index + 1);
                    chosen.RemoveAt(chosen.Count - 1);
                    builder.Undo();
                }
            }
            Fill(index + 1);
        }

        Fill(0);
        foreach ((PlacedDoor door, Attachment place) in best) builder.Attach(door, place);
    }
}
