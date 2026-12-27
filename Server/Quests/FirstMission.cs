using Lidgren.Network;

// The game's first mission, quest tut_01 ("First Mission") from Quests/quests_tutorial.
//
// What is from the game: after the walker tutorial the mission is "Find and destroy the Scavenger Convoys in the City Ruins"
// (kill 3 of trainA01, the unit the texts name Scavenger Convoy). It is a permanent mission quest (type mission, source Mission)
// whose requirement is finishedTutorial. The sergeant's talks are the conversations tut_01_start and tut_01_complete. The last
// line of tut_01_complete tells the pilot to teleport to Rebel City. The missions list puts tut_01 on the open world
// (serverRole World, scenario Basic, type Tutorial). City Ruins keeps trains and replaces one as soon as it dies
// (Shared\Maps\WorldBiomeMinimum.cs), so the third kill is a convoy that came back.
//
// What is rebuilt: the original server assigned the quest and chose the server. Here, leaving the tutorial with this mission
// still open goes to the open world with tut_01 active (the quest pointer on the nearest convoy). Killing the third one
// completes it, plays tut_01_complete, and then sends the pilot to the Nexus. The mission does not hold the pilot: Rebel
// City can be reached before the third kill (the menu, a death, a new login), and the mission stays open with its count.
// Accounts that already finished the walker before this mission existed are left as they are: the chain still counts as
// done. Playing the tutorial again (or /reset_tutorial) starts the mission. The later tutorial missions (tut_02 to tut_05)
// are in TutorialCampaign.cs; unless the host says otherwise (quests.json "campaignLocksPub"), finishing this one already
// opens the Pub.
public static class FirstMission
{
    public const string QuestId = "tut_01";
    public const string StartConversation = "tut_01_start";
    public const string CompleteConversation = "tut_01_complete";
    private const string Active = "active";
    private const string Done = "done";

    private static readonly object gate = new object();
    private static readonly Dictionary<long, DateTime> briefAt = new Dictionary<long, DateTime>();
    private static readonly Dictionary<long, DateTime> nexusAt = new Dictionary<long, DateTime>();
    private static Action<string, string> log = (_, _) => { };

    // Program.cs: the same switch the other ways back to the Nexus use.
    public static Action<NetServer, NetConnection, string>? GoToNexus;

    public static void Start(Action<string, string> log) => FirstMission.log = log;

    public static bool IsQuest(string? questId)
    {
        if (string.IsNullOrEmpty(questId)) return false;
        if (string.Equals(questId, QuestId, StringComparison.Ordinal)) return true;
        return QuestCatalog.Parse(questId).ConfigId == QuestId;
    }

    // The mission is on this account and not finished. Needs the account scope.
    public static bool IsActive() => State() == Active;

    // Leaving the tutorial should open the world (the mission is not finished, and the game still has the quest).
    // Needs the account scope.
    public static bool ShouldEnterWorld()
    {
        if (QuestCatalog.Get(QuestId) == null) return false;
        return State() != Done;
    }

    // Gives tut_01 and makes it the tracked quest. A mission already in progress keeps its kills. Needs the account scope.
    public static void Begin()
    {
        if (QuestCatalog.Get(QuestId) == null) return;
        bool added = Accounts.Change(d =>
        {
            d.Quests.FirstMission = Active;
            bool fresh = !d.Quests.Active.ContainsKey(QuestId);
            if (fresh)
            {
                d.Quests.Done.Remove(QuestId);
                d.Quests.Active[QuestId] = new ActiveQuest
                {
                    ConfigId = QuestId,
                    Seed = 0,
                    AcceptedTicks = DateTime.UtcNow.Ticks,
                    EndTicks = DateTime.MaxValue.Ticks,
                    Progress = new List<float> { 0f }
                };
                d.Quests.FirstMissionBriefed = false;
            }
            else
            {
                d.Quests.Active[QuestId].EndTicks = DateTime.MaxValue.Ticks;
            }
            d.Quests.ActiveQuestId = QuestId;
            return fresh;
        });
        if (added) log("QUEST", Accounts.Name + ": first mission " + QuestId + " (" + Target() + " " + Unit() + ")");
    }

    // /reset_tutorial: the next time the tutorial is finished, the mission starts again. Needs the account scope.
    public static void Reset()
    {
        Accounts.Change(d =>
        {
            d.Quests.FirstMission = "";
            d.Quests.FirstMissionBriefed = false;
            d.Quests.Active.Remove(QuestId);
            d.Quests.Done.Remove(QuestId);
            if (IsQuest(d.Quests.ActiveQuestId)) d.Quests.ActiveQuestId = null;
            return 0;
        });
    }

    // The open world was joined with the mission open. The sergeant speaks once the plane is in the air. Needs the account scope.
    public static void QueueBriefing(NetConnection connection)
    {
        if (!IsActive()) return;
        if (Accounts.Read(d => d.Quests.FirstMissionBriefed)) return;
        lock (gate) briefAt[connection.RemoteUniqueIdentifier] = DateTime.UtcNow.AddSeconds(1.5);
    }

    // One line for the world greeting, or null when this pilot is not on the mission. Needs the account scope.
    public static string? ArrivalLine()
    {
        if (!IsActive()) return null;
        int n = Target();
        return "First mission: destroy " + n + " Scavenger Convoy" + (n == 1 ? "" : "s") +
            " in the City Ruins. The way back is the menu's Return to Rebel City.";
    }

    // A kill was counted (or was already full). True when this call finished the mission: the caller must not send the
    // quest list again. Needs the account scope.
    public static bool TryComplete(NetServer server, NetConnection connection)
    {
        if (!IsActive()) return false;
        QuestDef? def = QuestCatalog.Get(QuestId);
        if (def == null || def.Goals.Count == 0) return false;
        bool ready = Accounts.Read(d =>
        {
            if (!d.Quests.Active.TryGetValue(QuestId, out ActiveQuest? quest)) return false;
            for (int i = 0; i < def.Goals.Count; i++)
            {
                float progress = i < quest.Progress.Count ? quest.Progress[i] : 0f;
                if (progress < def.Goals[i].Target) return false;
            }
            return true;
        });
        if (!ready) return false;

        Accounts.Change(d =>
        {
            d.Quests.Active.Remove(QuestId);
            d.Quests.Done[QuestId] = DateTime.UtcNow.Ticks;
            d.Quests.Completed++;
            d.Quests.FirstMission = Done;
            d.Quests.Campaign = Math.Max(d.Quests.Campaign, 1);
            return 0;
        });

        if (connection.Status == NetConnectionStatus.Connected)
        {
            NetOutgoingMessage splash = server.CreateMessage();
            CraftingWire.WriteQuestCompletion(splash, QuestId, new QuestReward(), Array.Empty<string>());
            server.SendMessage(splash, connection, NetDeliveryMethod.ReliableOrdered, 0);
        }
        PlayerQuests.Send(server, connection, new[] { QuestId });
        Accounts.Change(d =>
        {
            // PlayerQuests.Send cleared the tracked quest to "" (the client was told). Null means "never chosen",
            // so the next visit to the world starts on the island mission.
            if (string.IsNullOrEmpty(d.Quests.ActiveQuestId)) d.Quests.ActiveQuestId = null;
            return 0;
        });

        bool started = connection.Status == NetConnectionStatus.Connected &&
            Conversations.Start(server, connection, CompleteConversation, log);
        lock (gate)
            nexusAt[connection.RemoteUniqueIdentifier] = DateTime.UtcNow.AddSeconds(started ? 120 : 4);
        log("QUEST", PlayerSessions.NameOf(connection) + " finished " + QuestId +
            (started ? " (" + CompleteConversation + ", then Rebel City)" : " (no completion talk; Rebel City shortly)"));
        return true;
    }

    // The client closed a conversation. tut_01_complete is the cue to open Rebel City, instead of waiting out the timer.
    public static void ConversationClosed(NetServer server, NetConnection connection, string id)
    {
        if (!string.Equals(id, CompleteConversation, StringComparison.Ordinal)) return;
        bool pending;
        lock (gate) pending = nexusAt.Remove(connection.RemoteUniqueIdentifier);
        if (pending) SendHome(server, connection);
    }

    // World tick, outside the world lock: speaks the briefing and sends pilots whose mission just ended.
    public static void CollectDue(NetServer server, IReadOnlyList<NetConnection> members, List<Action> due)
    {
        DateTime now = DateTime.UtcNow;
        var here = new HashSet<long>();
        lock (gate)
        {
            foreach (NetConnection connection in members)
            {
                if (connection.Status != NetConnectionStatus.Connected) continue;
                long id = connection.RemoteUniqueIdentifier;
                here.Add(id);
                if (briefAt.TryGetValue(id, out DateTime brief) && now >= brief)
                {
                    briefAt.Remove(id);
                    NetConnection who = connection;
                    due.Add(() => PlayBriefing(server, who));
                }
                if (nexusAt.TryGetValue(id, out DateTime go) && now >= go)
                {
                    nexusAt.Remove(id);
                    NetConnection who = connection;
                    due.Add(() => SendHome(server, who));
                }
            }
            foreach (long id in briefAt.Keys.Where(id => !here.Contains(id)).ToList()) briefAt.Remove(id);
            foreach (long id in nexusAt.Keys.Where(id => !here.Contains(id)).ToList()) nexusAt.Remove(id);
        }
    }

    public static void Forget(long peer)
    {
        lock (gate)
        {
            briefAt.Remove(peer);
            nexusAt.Remove(peer);
        }
    }

    // The unit the quest counts, from the game's goal (trainA01 when the file is the one shipped with the client).
    public static string Unit()
    {
        QuestDef? quest = QuestCatalog.Get(QuestId);
        if (quest != null && quest.Goals.Count > 0 && quest.Goals[0].Units.Count > 0) return quest.Goals[0].Units[0];
        return "trainA01";
    }

    private static int Target()
    {
        QuestDef? quest = QuestCatalog.Get(QuestId);
        if (quest == null || quest.Goals.Count == 0) return 3;
        return quest.Goals[0].Target;
    }

    private static string State() => Accounts.Read(d => d.Quests.FirstMission ?? "");

    private static void PlayBriefing(NetServer server, NetConnection connection)
    {
        if (connection.Status != NetConnectionStatus.Connected) return;
        using Accounts.Scope scope = Accounts.UseFor(connection);
        if (!IsActive() || Accounts.Read(d => d.Quests.FirstMissionBriefed)) return;
        Accounts.Change(d =>
        {
            d.Quests.FirstMissionBriefed = true;
            return 0;
        });
        if (!Conversations.Start(server, connection, StartConversation, log))
            log("QUEST", PlayerSessions.NameOf(connection) + ": " + StartConversation + " is not in the game, not played");
    }

    private static void SendHome(NetServer server, NetConnection connection)
    {
        if (connection.Status != NetConnectionStatus.Connected) return;
        if (GoToNexus == null)
        {
            log("QUEST", PlayerSessions.NameOf(connection) + " finished the first mission but there is no link to the Nexus");
            return;
        }
        GoToNexus(server, connection, "[world] first mission done");
    }
}
