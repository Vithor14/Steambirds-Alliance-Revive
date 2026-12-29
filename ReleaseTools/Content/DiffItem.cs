using System.Text.Json.Serialization;

namespace SteambirdsReleaseTools;

// One row of the Differences screen. Texts meant for people are built by the page (it does the translating); here only
// codes and data.
internal sealed class DiffItem
{
    public string Rel { get; set; } = "";               // relative to Server\, with backslashes: the key of the row
    public string Status { get; set; } = "";            // onlyProject, stale, onlyTest, testEdited, both, removed, deletedInTest, comments; release side: added, changed, gone
    public string Type { get; set; } = "";              // ai, map, room, loot, config, text
    public string Kind { get; set; } = "";              // AI, formation, behavior, map, room, dungeon settings, loot table, settings file, text
    public string Name { get; set; } = "";
    public string Sub { get; set; } = "";               // the file's id, shown when two rows have the same name
    public string Desc { get; set; } = "";
    public string Author { get; set; } = "";
    public string MadeBy { get; set; } = "";
    public int? States { get; set; }
    public string? Picture { get; set; }
    public string Family { get; set; } = "";            // boss:<name>, dungeon:<name>, rooms:<name>, world, generic, original, maps, loot, settings, texts
    public Dictionary<string, string> Lights { get; set; } = new();   // project, test, release -> yes, old, edited, no
    public List<string> Actions { get; set; } = [];     // the first is the main one
    public bool Update { get; set; }                    // part of "Update my testing copy"
    public List<DiffWarning> Warnings { get; set; } = [];
    public List<string?[]>? Keys { get; set; }          // settings: key, value before, value in the project
    public DiffTwin? Twin { get; set; }
    public bool Kept { get; set; }                      // set aside: "leave it as it is"

    [JsonIgnore] public List<string> Units { get; set; } = [];
    [JsonIgnore] public EngineItem? Engine { get; set; }
    [JsonIgnore] public string Signature { get; set; } = "";
}

internal sealed class DiffWarning
{
    public string Code { get; set; } = "";              // conflict, needs, alsoNew, uses, dungeonsUses, noMadeBy, invalid, editedSince, settings
    public string? Rel { get; set; }
    public string? Why { get; set; }
    public string? Detail { get; set; }
    public List<string>? List { get; set; }
}

// Two files for the same unit, one on each side.
internal sealed class DiffTwin
{
    public DiffTwinFile Test { get; set; } = new();
    public DiffTwinFile Project { get; set; } = new();
    public string Newer { get; set; } = "";             // test or project
}

internal sealed class DiffTwinFile
{
    public string Id { get; set; } = "";
    public DateTime? When { get; set; }
    public string MadeBy { get; set; } = "";
}

// Two world AIs for one unit: the server gives it neither and it runs the generic one.
internal sealed class DiffDouble
{
    public string Unit { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Picture { get; set; }
    public Dictionary<string, List<string>> Sides { get; set; } = new();
    public bool Picked { get; set; }                    // world-enemies.json picks one in the testing copy
}
