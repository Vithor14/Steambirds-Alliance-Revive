using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SteambirdsShared;

// The unit groups a release adds reach a host's unit-origins.json (called by SettingsDefaults.CopyMissing).
//
// unit-origins.json is a host setting: it is only created when it is missing, so the groups of new units (0.16.0: the units of the
// tutorial missions) would never show in the unit pickers of a host who already has one. A unit that defaults\unit-origins.json puts
// in one of NewPlaces and that the host's file has no entry for gets the release's entry. Each of those units is written down once in
// defaults-delivered.txt ("unit-origins.json#tut_03_fathunter"), so a host who takes it out again (Settings > Units) keeps it out.
// Entries the host's file already has are never changed.
public static class UnitOriginDefaults
{
    public const string FileName = "unit-origins.json";
    private const string RecordPrefix = FileName + "#";

    // The dungeons and pseudo biomes whose units a release introduced after hosts already had the file.
    private static readonly string[] NewPlaces = { "tutorial", "forward_base", "catipede_nest", "events" };

    private static readonly JsonDocumentOptions ReadOptions = new JsonDocumentOptions
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    // Adds the missing entries. delivered = the lines of defaults-delivered.txt (units written down are added to it and to "added").
    // Returns one short text when something was added, for the logs. Never throws.
    public static List<string> AddNew(string defaultsFolder, string serverFolder, HashSet<string> delivered, List<string> added)
    {
        var result = new List<string>();
        try
        {
            string source = Path.Combine(defaultsFolder, FileName);
            string target = Path.Combine(serverFolder, FileName);
            if (!File.Exists(source) || !File.Exists(target)) return result;

            JsonObject? release = Read(source, out _, out _);
            JsonObject? host = Read(target, out bool bom, out string newline);
            // A file of the host that does not read is left alone: the launcher says why.
            if (release?["units"] is not JsonObject releaseUnits || host?["units"] is not JsonObject hostUnits) return result;

            var have = new HashSet<string>(hostUnits.Select(p => p.Key), StringComparer.OrdinalIgnoreCase);
            var record = new List<string>();
            int count = 0;
            foreach (KeyValuePair<string, JsonNode?> unit in releaseUnits)
            {
                if (unit.Value is not JsonObject entry || !InNewPlace(entry)) continue;
                string key = RecordPrefix + unit.Key;
                if (delivered.Contains(key)) continue;
                record.Add(key);
                if (have.Contains(unit.Key)) continue;
                hostUnits[unit.Key] = entry.DeepClone();
                count++;
            }

            if (count > 0)
            {
                string text = host.ToJsonString(WriteOptions).Replace("\r\n", "\n").Replace("\n", newline) + newline;
                string temp = target + ".tmp";
                File.WriteAllText(temp, text, new UTF8Encoding(bom));
                File.Move(temp, target, overwrite: true);
                result.Add(FileName + " + " + count + " unit(s)");
            }
            foreach (string key in record)
            {
                if (delivered.Add(key)) added.Add(key);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
        catch (JsonException)
        {
        }
        catch (ArgumentException)
        {
            // The same key twice in the host's file.
        }
        return result;
    }

    private static bool InNewPlace(JsonObject entry)
    {
        foreach (string list in new[] { "dungeons", "world" })
        {
            if (entry[list] is not JsonArray places) continue;
            foreach (JsonNode? place in places)
            {
                if (place is JsonValue v && v.TryGetValue(out string? id) && NewPlaces.Contains(id, StringComparer.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }

    private static JsonObject? Read(string path, out bool bom, out string newline)
    {
        byte[] bytes = File.ReadAllBytes(path);
        bom = bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
        string text = Encoding.UTF8.GetString(bytes, bom ? 3 : 0, bytes.Length - (bom ? 3 : 0));
        newline = text.Contains("\r\n") ? "\r\n" : "\n";
        return JsonNode.Parse(text, null, ReadOptions) as JsonObject;
    }
}
