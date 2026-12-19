using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;

// 1.41.0: The Dig's mission panel. Build 201219 kept the quest id dungeon_rescue_01 but cut it to one goal and, in English,
// renamed it "The Dig". The older client (and the Spanish, French and Chinese texts of this build) still has the five goals
// of "Defend the Drill". The client draws the panel from its own quest and texts, so both are put back here. The server
// sends the quest while the run is on and the five counts (Server\Dungeons\DungeonServer.Mission.cs).
public static class DigMissionQuest
{
    public const string QuestId = "dungeon_rescue_01";

    private static ManualLogSource log;
    private static bool questDone;
    private static bool textsDone;
    private static bool warned;

    // locale -> title, goal_0 .. goal_4. From the texts of the older client builds.
    private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        { "en-US", new[] {
            "Defend the Drill",
            "Fight the <color=#FBB040>Deep Leviathans</color>",
            "Fight the <color=#FBB040>Stone Worm</color>",
            "Defeat <color=#FBB040>The Buried Guardian</color>",
            "Help the drill <color=#FBB040>reach its destination</color>",
            "Get the <color=#FBB040>Legendary Supplies</color>"
        } },
        { "es", new[] {
            "Defiende la perforadora",
            "Enfréntate a los <color=#FBB040>leviatanes de Las Profundidades</color>.",
            "Enfréntate al <color=#FBB040>gusano de piedra</color>.",
            "Derrota al <color=#FBB040>guardián enterrado</color>.",
            "Ayuda a la perforadora<color=#FBB040>a llegar a su destino</color>.",
            "Obtén los <color=#FBB040>suministros legendarios</color>."
        } },
        { "fr", new[] {
            "Protégez le trépan",
            "Affrontez les <color=#FBB040>léviathans profonds</color>",
            "Affrontez le <color=#FBB040>ver de pierre</color>",
            "Triomphez du <color=#FBB040>gardien enfoui</color>",
            "Aidez le trépan à <color=#FBB040>atteindre sa destination</color>",
            "Récupérez le <color=#FBB040>ravitaillement légendaire</color>"
        } },
        { "zh-CN", new[] {
            "保护钻机",
            "对战<color=#FBB040>深渊利维坦</color>",
            "对战<color=#FBB040>石虫</color>",
            "击败<color=#FBB040>埋藏守卫</color>",
            "帮助钻机<color=#FBB040>到达目的地</color>",
            "取得<color=#FBB040>传说物资</color>"
        } }
    };

    public static void Configure(ManualLogSource logger)
    {
        log = logger;
    }

    // Called once a second from GameConfigTweaks, until the quest and the texts are both there.
    public static void Tick()
    {
        if (questDone && textsDone) return;
        try
        {
            if (!questDone) questDone = RestoreQuest();
            if (!textsDone) textsDone = RestoreTexts();
        }
        catch (Exception e)
        {
            if (warned) return;
            warned = true;
            if (log != null) log.LogWarning("The Dig mission was not restored yet: " + e.GetType().Name + " " + e.Message);
        }
    }

    private static bool RestoreQuest()
    {
        SBConfig config = SBConfig.Instance;
        if (config == null) return false;
        QuestConfig quest = config.GetQuestConfig(QuestId);
        if (quest == null || quest.goals == null) return false;
        if (quest.goals.Length == 5 && quest.goals[4] != null && quest.goals[4].units != null &&
            quest.goals[4].units.Length == 1 && quest.goals[4].units[0] != null &&
            quest.goals[4].units[0].id == "escortdungeontreasure3")
        {
            DropStaleInstance();
            return true;
        }

        quest.goals = new[]
        {
            Encounter("escort_milestone1", 1),
            Encounter("escort_milestone2", 1),
            Encounter("escort_milestone3", 1),
            Encounter("escortmission_poop", 20),
            Kill("escortdungeontreasure3")
        };
        DropStaleInstance();
        if (log != null) log.LogInfo("The Dig mission restored: five goals.");
        return true;
    }

    private static QuestGoalConfig Encounter(string unit, int target)
    {
        return new QuestGoalConfig
        {
            type = QuestGoalType.Encounter,
            target = target,
            guidanceEnabled = false,
            units = new[] { new UnitGoalConfig { id = unit } },
            fallbackGuidanceTargets = new[] { "escortmission" }
        };
    }

    private static QuestGoalConfig Kill(string unit)
    {
        return new QuestGoalConfig
        {
            type = QuestGoalType.Kill,
            target = 1,
            units = new[] { new UnitGoalConfig { id = unit } }
        };
    }

    // A quest instance keeps the goals it was built with. One built before the restore is dropped so the next list rebuilds it.
    private static void DropStaleInstance()
    {
        QuestManager manager = QuestManager.Instance;
        if (manager == null) return;
        FieldInfo field = AccessTools.Field(typeof(QuestManager), "questInstances");
        if (field == null) return;
        IDictionary instances = field.GetValue(manager) as IDictionary;
        if (instances == null) return;
        ArrayList drop = new ArrayList();
        foreach (DictionaryEntry pair in instances)
        {
            QuestInstance quest = pair.Value as QuestInstance;
            if (quest == null || quest.config == null || quest.config.id != QuestId) continue;
            if (quest.goals == null || quest.goals.Length != 5) drop.Add(pair.Key);
        }
        for (int i = 0; i < drop.Count; i++) instances.Remove(drop[i]);
    }

    private static bool RestoreTexts()
    {
        FieldInfo field = AccessTools.Field(typeof(TextMachine), "defaultMap");
        if (field == null) return false;
        IDictionary locales = field.GetValue(null) as IDictionary;
        if (locales == null || locales.Count == 0) return false;

        Type nodeType = null;
        int patched = 0;
        foreach (DictionaryEntry locale in locales)
        {
            string id = locale.Key as string;
            IDictionary files = locale.Value as IDictionary;
            if (id == null || files == null || !files.Contains("quests")) continue;
            object quests = files["quests"];
            if (quests == null) continue;
            if (nodeType == null) nodeType = quests.GetType();
            object quest = GetChild(quests, QuestId);
            if (quest == null) continue;
            string[] lines;
            if (!Texts.TryGetValue(id, out lines)) continue;
            SetText(quest, nodeType, "title", lines[0]);
            for (int i = 0; i < 5; i++) SetText(quest, nodeType, "goal_" + i, lines[i + 1]);
            patched++;
        }
        if (patched == 0) return false;
        if (log != null) log.LogInfo("The Dig mission texts restored in " + patched + " language(s).");
        return true;
    }

    private static object GetChild(object node, string key)
    {
        PropertyInfo item = node.GetType().GetProperty("Item", new[] { typeof(string) });
        if (item == null) return null;
        MethodInfo contains = node.GetType().GetMethod("ContainsKey", new[] { typeof(string) });
        if (contains != null && !(bool)contains.Invoke(node, new object[] { key })) return null;
        return item.GetValue(node, new object[] { key });
    }

    private static void SetText(object quest, Type nodeType, string key, string text)
    {
        object existing = GetChild(quest, key);
        if (existing != null)
        {
            PropertyInfo have = existing.GetType().GetProperty("StringValue");
            if (have != null) have.SetValue(existing, text, null);
            return;
        }
        // DocNode is abstract. A missing goal is a new scalar of the same kind the quest texts already use.
        Type composed = nodeType.Assembly.GetType("DarkConfig.ComposedDocNode");
        Type kind = nodeType.Assembly.GetType("DarkConfig.DocNodeType");
        if (composed == null || kind == null) return;
        object scalar = Enum.Parse(kind, "Scalar");
        object child = Activator.CreateInstance(composed, new object[] { scalar, 0, "" });
        PropertyInfo value = composed.GetProperty("StringValue");
        if (value != null) value.SetValue(child, text, null);
        PropertyInfo item = quest.GetType().GetProperty("Item", new[] { typeof(string) });
        if (item != null) item.SetValue(quest, child, new object[] { key });
    }
}
