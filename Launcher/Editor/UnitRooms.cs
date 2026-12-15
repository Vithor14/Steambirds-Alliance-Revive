using System.Text.Json.Nodes;

namespace SteambirdsLauncher.Editor;

// One entry of a list of rooms: a room, or null for no room.
internal sealed record RoomChoice(string? Room, string Text)
{
    public override string ToString() => Text;
}

// The room a unit of a dungeon belongs to. A unit is a position of a group {"type", "pos": [...]} in the "enemies" of a room,
// in one of its waves, or in the "freeEnemies" of the map (no room). Moving it takes its position out of its group and puts it
// in a group with the same settings in the other place. The "Room" list of the Selection tab and "Auto rooms" use this.
internal static class UnitRooms
{
    public const string FreeKey = "freeEnemies";

    // A map with a tutorial or Nexus terrain is not a dungeon: it has no enemies of no room.
    public static bool IsDungeon(MapDocument document)
    {
        string terrain = Json.Str(document.Root, "terrain");
        return !terrain.Equals("Nexus", StringComparison.OrdinalIgnoreCase) && !terrain.StartsWith("DungeonTutorial", StringComparison.OrdinalIgnoreCase);
    }

    // A room of a procedural dungeon has no enemies of no room either.
    public static bool CanBeFree(MapDocument document) => document.Room == null && IsDungeon(document);

    // Units to move by where they stand (PlanByPosition).
    public sealed class Plan
    {
        // Outside their own room and inside another: the unit and that room.
        public List<(MapObject Unit, string Room)> Moves { get; } = new List<(MapObject, string)>();

        // Outside the area of every room.
        public List<MapObject> Outside { get; } = new List<MapObject>();

        // Units of a room that has no area: there is nothing to compare them with, so they stay.
        public int NoArea { get; set; }
    }

    private sealed record Area(double MinU, double MaxU, double MinV, double MaxV)
    {
        public bool Contains(double u, double v) => u >= MinU - 0.001 && u <= MaxU + 0.001 && v >= MinV - 0.001 && v <= MaxV + 0.001;
        public double Size => (MaxU - MinU) * (MaxV - MinV);
    }

    // Which units are outside the area of their room, and where each one stands. A unit inside its own area stays, even when
    // it is inside another one too; one inside several others goes to the smallest (then the first of the list). The units
    // of no room are left alone: that was a choice.
    public static Plan PlanByPosition(MapDocument document)
    {
        JsonObject root = document.Root;
        var areas = new Dictionary<string, Area>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, JsonObject> pair in Json.ObjectProperties(Json.ObjOrNull(root, "areas")))
        {
            areas[pair.Key] = new Area(Json.Num(pair.Value, "minU"), Json.Num(pair.Value, "maxU"),
                Json.Num(pair.Value, "minV"), Json.Num(pair.Value, "maxV"));
        }

        var rooms = new List<(string Name, Area? Area)>();
        foreach (JsonObject room in Json.Objects(Json.ArrOrNull(root, "encounters")))
        {
            string name = Json.Str(room, "room");
            if (name.Length == 0) continue;
            // The server takes the area named like the room when the room names none.
            string area = Json.Str(room, "area");
            rooms.Add((name, areas.GetValueOrDefault(area.Length > 0 ? area : name)));
        }

        var plan = new Plan();
        foreach (MapObject unit in MapObjects.All(document))
        {
            if (unit.Kind != ObjectKind.Unit || unit.Free) continue;
            unit.GetPosition(out double u, out double v);
            Area? own = rooms.FirstOrDefault(r => r.Name.Equals(unit.Owner, StringComparison.OrdinalIgnoreCase)).Area;
            if (own == null)
            {
                plan.NoArea++;
                continue;
            }
            if (own.Contains(u, v)) continue;
            string? target = rooms.Where(r => r.Area != null && r.Area.Contains(u, v)).OrderBy(r => r.Area!.Size).Select(r => r.Name).FirstOrDefault();
            if (target != null) plan.Moves.Add((unit, target));
            else plan.Outside.Add(unit);
        }
        return plan;
    }

    // True when moving the unit there would change something (null = no room).
    public static bool Changes(JsonObject root, MapObject unit, string? room)
    {
        if (unit.Kind != ObjectKind.Unit || unit.Group == null || unit.Container == null || unit.GroupContainer == null) return false;
        if (room == null) return !unit.Free;
        if (!unit.Free && unit.Owner.Equals(room, StringComparison.OrdinalIgnoreCase)) return false;
        return Room(root, room) != null;
    }

    // Moves the unit to the room (null = no room). A unit of a wave stays one: it goes to the wave of the same place in the
    // other room (its last one when it has fewer), or to a copy of its own wave when that room has no waves.
    public static bool Move(JsonObject root, MapObject unit, string? room)
    {
        if (!Changes(root, unit, room)) return false;
        JsonArray groups = room == null ? Json.Arr(root, FreeKey) : Destination(root, unit, Room(root, room)!);
        JsonObject? group = Json.Objects(groups).FirstOrDefault(g => SameSettings(g, unit.Group!));
        if (group == null)
        {
            group = Settings(unit.Group!);
            group["pos"] = new JsonArray();
            groups.Add(group);
        }

        JsonArray positions = Json.Arr(group, "pos");
        unit.Container!.Remove(unit.Data);
        positions.Add(unit.Data);
        if (unit.Container.Count == 0) unit.GroupContainer!.Remove(unit.Group);
        if (root[FreeKey] is JsonArray { Count: 0 }) root.Remove(FreeKey);
        return true;
    }

    private static JsonObject? Room(JsonObject root, string name) =>
        Json.Objects(Json.ArrOrNull(root, "encounters")).FirstOrDefault(r => Json.Str(r, "room").Equals(name, StringComparison.OrdinalIgnoreCase));

    private static JsonArray Destination(JsonObject root, MapObject unit, JsonObject target)
    {
        if (!unit.InWave) return Json.Arr(target, "enemies");

        JsonObject? from = null;
        int index = 0;
        foreach (JsonObject room in Json.Objects(Json.ArrOrNull(root, "encounters")))
        {
            List<JsonObject> waves = Json.Objects(Json.ArrOrNull(room, "waves")).ToList();
            int at = waves.FindIndex(w => ReferenceEquals(w["groups"], unit.GroupContainer));
            if (at < 0) continue;
            from = waves[at];
            index = at;
            break;
        }

        JsonArray list = Json.Arr(target, "waves");
        if (!Json.Objects(list).Any())
        {
            JsonObject copy = from != null ? (JsonObject)from.DeepClone() : new JsonObject { ["name"] = "wave" };
            copy["groups"] = new JsonArray();
            list.Add(copy);
        }
        List<JsonObject> there = Json.Objects(list).ToList();
        return Json.Arr(there[Math.Min(index, there.Count - 1)], "groups");
    }

    // The group without its positions: "type", "wakes", "route" and the rest.
    private static JsonObject Settings(JsonObject group)
    {
        var copy = new JsonObject();
        foreach (KeyValuePair<string, JsonNode?> pair in group)
        {
            if (pair.Key != "pos") copy[pair.Key] = pair.Value?.DeepClone();
        }
        return copy;
    }

    private static bool SameSettings(JsonObject a, JsonObject b) => JsonNode.DeepEquals(Settings(a), Settings(b));
}
