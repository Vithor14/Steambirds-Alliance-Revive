using Lidgren.Network;

// The Dig's mission panel (quest dungeon_rescue_01). It appears when a pilot enters the dungeon and leaves when the drill
// is destroyed or when every goal is done. The five goals are the older client's "Defend the Drill": the Deep Leviathans,
// the Stone Worm, the Buried Guardian, the drill reaching the end, and the Legendary Supplies. Build 201219 cut that quest
// to one goal; Steambirds Quieter puts the five back so the panel can draw them. The client reads the counts from
// goalProgress. See docs/the-dig.md.
public static partial class DungeonServer
{
    public const string DigQuestId = "dungeon_rescue_01";
    public const string DigQuestKey = "Q-dungeon_rescue_01-i-0";
    private const string DigTerrain = "DungeonRescue";
    private const float DigArriveTarget = 20f;   // the old goal: encounter escortmission_poop, target 20

    // The counts to send with the quest list, or null when this player should not see the mission.
    public static float[]? DigMissionProgress(NetConnection? connection)
    {
        if (connection == null) return null;
        lock (Game.Lock)
        {
            if (!sessions.TryGetValue(connection.RemoteUniqueIdentifier, out Session? s)) return null;
            return ProgressOf(s);
        }
    }

    public static bool IsDigQuest(string? questId)
    {
        if (string.IsNullOrEmpty(questId)) return false;
        return questId == DigQuestKey || questId == DigQuestId;
    }

    // After the dungeon tick: if the mission appeared, advanced or ended, the players get the quest list again.
    private static void CollectDigMission(Session s, List<Action> due)
    {
        if (!string.Equals(s.Entry.Type, DigTerrain, StringComparison.OrdinalIgnoreCase)) return;
        string stamp = StampOf(s);
        if (stamp == s.DigMissionStamp) return;
        s.DigMissionStamp = stamp;
        List<NetConnection> members = s.Members.ToList();
        NetServer server = s.Server;
        due.Add(() =>
        {
            foreach (NetConnection member in members)
            {
                if (member.Status != NetConnectionStatus.Connected) continue;
                using Accounts.Scope scope = Accounts.UseFor(member);
                PlayerQuests.Send(server, member, null);
            }
        });
    }

    // Called at the end of ClientReceivePlayerQuests. The mission is the tracked quest while it is on screen.
    // The account's own choice is left as it was, so the Nexus gets it back.
    public static void SyncDigMission(NetServer server, NetConnection connection)
    {
        float[]? progress = DigMissionProgress(connection);
        long peer = connection.RemoteUniqueIdentifier;
        if (progress != null)
        {
            digShown.Add(peer);
            ActiveQuests.Send(server, connection, DigQuestKey);
            return;
        }
        if (!digShown.Remove(peer)) return;
        string saved = "";
        try
        {
            saved = ActiveQuests.ForWelcome("");
        }
        catch (Exception)
        {
            saved = "";
        }
        if (IsDigQuest(saved)) saved = "";
        ActiveQuests.Send(server, connection, saved);
    }

    private static readonly HashSet<long> digShown = new HashSet<long>();

    private static float[]? ProgressOf(Session s)
    {
        if (s.Left || s.Drill is { Failed: true }) return null;
        if (!string.Equals(s.Entry.Type, DigTerrain, StringComparison.OrdinalIgnoreCase)) return null;
        float[] progress = GoalsOf(s);
        if (progress[0] >= 1f && progress[1] >= 1f && progress[2] >= 1f && progress[3] >= DigArriveTarget && progress[4] >= 1f)
            return null;
        return progress;
    }

    private static string StampOf(Session s)
    {
        float[]? progress = ProgressOf(s);
        if (progress == null) return "off";
        return string.Join(",", progress.Select(v => v.ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static float[] GoalsOf(Session s)
    {
        return new[]
        {
            FightDone(s, "escortgoliath") ? 1f : 0f,
            FightDone(s, "escorttrain1") ? 1f : 0f,
            FightDone(s, "escortevilorb") ? 1f : 0f,
            s.Drill is { Arrived: true, Failed: false } ? DigArriveTarget : 0f,
            s.DeadTypes.Contains("escortdungeontreasure3") || s.Finished ? 1f : 0f
        };
    }

    // The fight is over when every unit of that type the map places has appeared and none is still alive.
    // A room a jump left behind counts as done.
    private static bool FightDone(Session s, string type)
    {
        if (s.Data == null) return false;
        int placed = 0;
        bool waiting = false;
        foreach (RoomState room in s.Rooms)
        {
            int here = PlacedCount(room, type);
            if (here == 0) continue;
            placed += here;
            if (room.Skipped) continue;
            if (!room.Awake) waiting = true;
            foreach ((string laterType, _) in room.Later)
            {
                if (string.Equals(laterType, type, StringComparison.OrdinalIgnoreCase)) waiting = true;
            }
        }
        if (placed == 0 || waiting) return false;
        if (s.DigPending.TryGetValue(type, out int pending) && pending > 0) return false;
        bool anyOpen = false;
        foreach (RoomState room in s.Rooms)
        {
            if (PlacedCount(room, type) == 0 || room.Skipped) continue;
            anyOpen = true;
            break;
        }
        if (!anyOpen) return true;
        if (!s.DigSeen.Contains(type)) return false;
        foreach (Tracked unit in s.Units.Values)
        {
            if (!unit.Gone && string.Equals(unit.Type, type, StringComparison.OrdinalIgnoreCase)) return false;
        }
        return true;
    }

    private static int PlacedCount(RoomState room, string type)
    {
        int count = 0;
        foreach (DungeonMapData.PlacedUnits placed in DungeonMapData.AllUnits(room.Encounter))
        {
            if (!string.Equals(placed.Type, type, StringComparison.OrdinalIgnoreCase)) continue;
            count += placed.Pos?.Count ?? 0;
        }
        return count;
    }

    private static void NoteDigSpawn(Session s, string type)
    {
        s.DigSeen.Add(type);
    }

    private static void NoteDigDelay(Session s, string type, int delta)
    {
        s.DigPending.TryGetValue(type, out int pending);
        pending += delta;
        if (pending <= 0) s.DigPending.Remove(type);
        else s.DigPending[type] = pending;
    }
}
