using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;

namespace SteambirdsLauncher.Editor;

internal enum FieldShape
{
    // "name": { ... } (unit types, points, areas, values...).
    Dictionary,

    // [ { ... }, ... ] (gates, checkpoints, decoration, rules...).
    List,

    // A few named keys of an object (the stages and the objective of the script).
    Keys
}

// One kind of field of the map that the right side of the editor lists: where it lives in the file and how a copy of it is merged.
internal sealed class TransferSection
{
    // Name in the copied text.
    public string Id { get; init; } = "";

    // English title (it goes through L.T where it is shown).
    public string Title { get; init; } = "";

    // Where the dictionary or the list is in the map; for Keys, the object that holds the keys.
    public string[] Path { get; init; } = Array.Empty<string>();

    public FieldShape Shape { get; init; }

    // Lists: the field that names an entry. An entry whose name the map already uses is not added again ("" = entries have no name to
    // tell apart).
    public string NameField { get; init; } = "";

    // Lists whose names count together (the two kinds of gates share their names).
    public string NameGroup { get; init; } = "";

    public string[] Keys { get; init; } = Array.Empty<string>();
}

// What was read from the clipboard: the sections the text holds and the map they came from.
internal sealed class CopiedFields
{
    public string From { get; init; } = "";
    public List<(TransferSection Section, JsonNode Node)> Sections { get; } = new List<(TransferSection, JsonNode)>();
}

// Tools > Export fields to the clipboard / Import fields from the clipboard: every list of the right side of the map editor (unit types, rooms, gates, points and the rest,
// the script) goes to the clipboard as text and can be pasted into another map. The text is JSON:
// { "format": "steambirds-map-fields", "version": 1, "from": "<map id>", "fields": { "types": { ... }, "points": { ... }, ... } }.
// The settings of the Map tab (name, id, terrain, floor, entrance, exit) are not part of it: they are what makes the map that map.
internal static class MapFieldTransfer
{
    public const string FormatName = "steambirds-map-fields";
    public const int FormatVersion = 1;

    private static TransferSection Dict(string id, string title, params string[] path) =>
        new TransferSection { Id = id, Title = title, Path = path, Shape = FieldShape.Dictionary };

    private static TransferSection Rows(string id, string title, string nameField, string[] path, string nameGroup = "") =>
        new TransferSection { Id = id, Title = title, Path = path, Shape = FieldShape.List, NameField = nameField, NameGroup = nameGroup.Length > 0 ? nameGroup : id };

    public static readonly IReadOnlyList<TransferSection> Sections = new[]
    {
        Dict("types", "Unit types", "types"),
        Rows("encounters", "Rooms", "room", new[] { "encounters" }),
        Rows("freeEnemies", "Free enemies", "", new[] { "freeEnemies" }),
        Rows("gates", "Gates", "name", new[] { "gates" }, "gates"),
        Rows("sideGates", "Side-corridor gates", "name", new[] { "sideGates" }, "gates"),
        Dict("points", "Points", "points"),
        Dict("groups", "Groups of points", "groups"),
        Dict("areas", "Areas", "areas"),
        Rows("collisions", "Invisible walls", "", new[] { "collisions" }),
        Dict("lines", "Lines (v)", "lines"),
        Dict("values", "Variables", "values"),
        Dict("routes", "Routes", "routes"),
        Rows("checkpoints", "Checkpoints", "name", new[] { "checkpoints" }),
        Rows("signs", "Signs", "", new[] { "signs" }),
        Rows("decor", "Decoration", "", new[] { "decor" }),
        Rows("buildings", "Buildings", "", new[] { "buildings" }),
        Rows("floorPieces", "Floor pieces", "", new[] { "floor", "pieces" }),
        Rows("scriptSpawns", "Script: spawns", "", new[] { "script", "spawns" }),
        Rows("scriptRules", "Script: rules", "id", new[] { "script", "rules" }),
        Dict("scriptSteps", "Script: steps", "script", "steps"),
        Dict("scriptSpeakers", "Script: speakers", "script", "speakers"),
        new TransferSection
        {
            Id = "scriptGeneral",
            Title = "Script: stages and objective",
            Path = new[] { "script" },
            Shape = FieldShape.Keys,
            Keys = new[] { "stages", "completeWhen" }
        }
    };

    // ------------------------------------------------------------------ reading a map

    // The dictionary, the list or the keys of this section in a map (a copy), null when the map has nothing there.
    public static JsonNode? Read(JsonObject root, TransferSection section)
    {
        JsonNode? node = root;
        foreach (string key in section.Path) node = (node as JsonObject)?[key];

        if (section.Shape == FieldShape.Keys)
        {
            if (node is not JsonObject owner) return null;
            var found = new JsonObject();
            foreach (string key in section.Keys)
            {
                if (owner[key] is JsonNode value) found[key] = value.DeepClone();
            }
            return found.Count > 0 ? found : null;
        }

        if (section.Shape == FieldShape.List) return node is JsonArray { Count: > 0 } ? node.DeepClone() : null;
        return node is JsonObject { Count: > 0 } ? node.DeepClone() : null;
    }

    public static int Count(JsonNode? node) => node switch
    {
        JsonArray array => array.Count,
        JsonObject obj => obj.Count,
        _ => 0
    };

    // The text that goes to the clipboard: every section the map has something in. Empty when the map has no field at all.
    public static string Export(MapDocument document, out int sectionCount, out int entryCount)
    {
        var fields = new JsonObject();
        sectionCount = 0;
        entryCount = 0;
        foreach (TransferSection section in Sections)
        {
            JsonNode? node = Read(document.Root, section);
            if (node == null) continue;
            fields[section.Id] = node;
            sectionCount++;
            entryCount += Count(node);
        }
        if (sectionCount == 0) return "";

        var root = new JsonObject
        {
            ["format"] = FormatName,
            ["version"] = FormatVersion,
            ["from"] = document.Id,
            ["fields"] = fields
        };
        return CompactJson.Write(root);
    }

    // ------------------------------------------------------------------ reading the clipboard

    // The sections of a copied text. Null, with the reason, when the text is not fields copied from the editor.
    public static CopiedFields? Parse(string text, out string error)
    {
        error = "";
        JsonNode? node;
        try
        {
            node = JsonNode.Parse(text, null, JsoncFile.ParseOptions);
        }
        catch (Exception)
        {
            error = L.T("The clipboard does not hold fields copied from the map editor (it is not JSON).");
            return null;
        }
        if (node is not JsonObject root || !string.Equals(Json.Str(root, "format"), FormatName, StringComparison.Ordinal) || root["fields"] is not JsonObject fields)
        {
            error = L.T("The clipboard does not hold fields copied from the map editor. Use Tools > Export fields to the clipboard in the map you copy from.");
            return null;
        }
        int version = Json.Int(root, "version");
        if (version < 1 || version > FormatVersion)
        {
            error = L.F("These fields were copied by another version of the editor (format version {0}; this one reads up to {1}).", version, FormatVersion);
            return null;
        }

        var copied = new CopiedFields { From = Json.Str(root, "from") };
        foreach (TransferSection section in Sections)
        {
            JsonNode? value = fields[section.Id];
            bool right = section.Shape == FieldShape.List ? value is JsonArray : value is JsonObject;
            if (right && Count(value) > 0) copied.Sections.Add((section, value!));
        }
        if (copied.Sections.Count == 0)
        {
            error = L.T("There is nothing in the copied fields.");
            return null;
        }
        return copied;
    }

    // ------------------------------------------------------------------ writing into a map

    // Puts the chosen sections of the copy into the map. replace: the map's own dictionary or list is dropped and the copy takes its place;
    // otherwise what the map has stays and only what it lacks is added. Returns one line per section for the user. The caller makes the
    // undo point first and tells the editor the map changed.
    public static List<string> Apply(MapDocument document, CopiedFields copied, ISet<string> chosen, bool replace)
    {
        var report = new List<string>();
        foreach ((TransferSection section, JsonNode node) in copied.Sections)
        {
            if (!chosen.Contains(section.Id)) continue;
            string title = L.T(section.Title);
            if (replace)
            {
                Replace(document.Root, section, node);
                report.Add(L.F("{0}: replaced by the {1} copied.", title, Count(node)));
                continue;
            }
            Merge(document.Root, section, node, out int added, out int skipped);
            report.Add(skipped == 0
                ? L.F("{0}: {1} added.", title, added)
                : L.F("{0}: {1} added, {2} left out (the map already has them).", title, added, skipped));
        }
        return report;
    }

    // The object that holds the dictionary, the list or the keys of the section, made when the map has none.
    private static JsonObject Owner(JsonObject root, TransferSection section)
    {
        JsonObject owner = root;
        int depth = section.Shape == FieldShape.Keys ? section.Path.Length : section.Path.Length - 1;
        for (int i = 0; i < depth; i++) owner = Json.Obj(owner, section.Path[i]);
        return owner;
    }

    private static string LastKey(TransferSection section) => section.Path[section.Path.Length - 1];

    private static void Replace(JsonObject root, TransferSection section, JsonNode copy)
    {
        JsonObject owner = Owner(root, section);
        if (section.Shape == FieldShape.Keys)
        {
            foreach (KeyValuePair<string, JsonNode?> pair in (JsonObject)copy) owner[pair.Key] = pair.Value?.DeepClone();
            return;
        }
        owner[LastKey(section)] = copy.DeepClone();
    }

    private static void Merge(JsonObject root, TransferSection section, JsonNode copy, out int added, out int skipped)
    {
        added = 0;
        skipped = 0;
        JsonObject owner = Owner(root, section);

        if (section.Shape == FieldShape.Keys)
        {
            foreach (KeyValuePair<string, JsonNode?> pair in (JsonObject)copy)
            {
                if (owner[pair.Key] != null) skipped++;
                else
                {
                    owner[pair.Key] = pair.Value?.DeepClone();
                    added++;
                }
            }
            return;
        }

        if (section.Shape == FieldShape.Dictionary)
        {
            JsonObject target = Json.Obj(owner, LastKey(section));
            foreach (KeyValuePair<string, JsonNode?> pair in (JsonObject)copy)
            {
                if (target.ContainsKey(pair.Key)) skipped++;
                else
                {
                    target[pair.Key] = pair.Value?.DeepClone();
                    added++;
                }
            }
            return;
        }

        JsonArray list = Json.Arr(owner, LastKey(section));
        HashSet<string> names = NamesInUse(root, section);
        foreach (JsonNode? entry in (JsonArray)copy)
        {
            if (entry == null) continue;
            string name = section.NameField.Length > 0 && entry is JsonObject obj ? Json.Str(obj, section.NameField) : "";
            // The same name, or exactly the same entry (pasting twice does not double the decoration).
            if ((name.Length > 0 && names.Contains(name)) || list.Any(existing => JsonNode.DeepEquals(existing, entry)))
            {
                skipped++;
                continue;
            }
            list.Add(entry.DeepClone());
            if (name.Length > 0) names.Add(name);
            added++;
        }
    }

    // The names the lists of this section's group already use in the map.
    private static HashSet<string> NamesInUse(JsonObject root, TransferSection section)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (section.NameField.Length == 0) return names;
        foreach (TransferSection other in Sections.Where(s => s.Shape == FieldShape.List && s.NameGroup == section.NameGroup))
        {
            JsonNode? node = root;
            foreach (string key in other.Path) node = (node as JsonObject)?[key];
            foreach (JsonObject entry in Json.Objects(node as JsonArray))
            {
                string name = Json.Str(entry, other.NameField);
                if (name.Length > 0) names.Add(name);
            }
        }
        return names;
    }
}
