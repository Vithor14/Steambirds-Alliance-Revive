using Lidgren.Network;

// The doors of a boss room ("closesOnEnter" of the map, "lockBossRooms" of dungeons.json): they close behind the players
// and open when the room is clear, or when nobody alive is left inside.
public static partial class DungeonServer
{
    private const double ReopenEmptyAfter = 3;   // seconds, so a plane on the doorstep does not make the doors flap

    // Doors of a boss room close behind the player until the room is clear.
    private static void CloseBehind(Session s, RoomState room, double now, Action<string, string> log)
    {
        room.Closed = true;
        room.EmptySince = -1;
        int closed = 0;
        foreach (GateState gate in s.Gates)
        {
            if (!gate.Open || !string.Equals(gate.Def.Room, room.Name, StringComparison.OrdinalIgnoreCase)) continue;
            SpawnGate(s, gate, true, now, log);
            gate.ClosedBehind = true;
            gate.ReopenRoom = room.Name;
            closed++;
        }
        if (closed > 0)
        {
            Chat(s, "The doors closed behind you!");
            log("DUNGEON", "[dungeon] room '" + room.Name + "': " + closed + " gate(s) closed behind the player");
        }
    }

    // Everybody inside a closed room died or left: the doors open, so the others (and the fallen, with a new plane) can get
    // to the boss. Stepping in closes them again.
    private static void ReopenEmptyRooms(Session s, double now, Action<string, string> log)
    {
        foreach (RoomState room in s.Rooms)
        {
            if (!room.Closed || room.Cleared) continue;
            if (AnyoneInside(s, room))
            {
                room.EmptySince = -1;
                continue;
            }
            if (room.EmptySince < 0) room.EmptySince = now;
            if (now - room.EmptySince < ReopenEmptyAfter) continue;
            room.Closed = false;
            room.EmptySince = -1;
            int opened = 0;
            foreach (GateState gate in s.Gates)
            {
                if (!gate.ClosedBehind || !string.Equals(gate.ReopenRoom, room.Name, StringComparison.OrdinalIgnoreCase)) continue;
                OpenGate(s, gate, true, now);
                opened++;
            }
            if (opened == 0) continue;
            Chat(s, "The doors opened again.");
            log("DUNGEON", "[dungeon] room '" + room.Name + "': nobody left inside, " + opened + " gate(s) opened again");
        }
    }

    private static bool AnyoneInside(Session s, RoomState room)
    {
        foreach (NetConnection member in s.Members)
        {
            if (!Game.GetPlane(member.RemoteUniqueIdentifier, out float px, out float py, out bool alive, out _) || !alive) continue;
            Ground.ToGrid(px, py, out float pa, out float pb);
            if (room.Area.Contains(pa, pb, 0f)) return true;
        }
        return false;
    }
}
