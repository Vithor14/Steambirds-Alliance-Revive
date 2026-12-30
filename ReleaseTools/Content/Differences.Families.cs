using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.RegularExpressions;
using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsReleaseTools;

// Which fight an AI belongs to (to group the rows), and the units two world AI files name at once.
internal sealed partial class Differences
{
    private sealed record Brain(string Rel, string Id, List<string> Units, List<string> Names);

    // Every brain of the three sides is looked at on each comparison, so what one says is kept.
    private readonly FileCache<Brain> _brainFiles = new();
    private readonly ConcurrentDictionary<string, Brain> _brainBlobs = new(StringComparer.OrdinalIgnoreCase);

    private static readonly Regex Reference = new("\"(?:ai|becomesAi|summonAi|leaderAi)\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private static Brain BrainOf(string rel, string text)
    {
        var meta = Read(rel, text);
        return new Brain(rel, meta.Id, meta.Units, Reference.Matches(text).Select(m => m.Groups[1].Value).ToList());
    }

    private Brain? BrainAt(string rel, string file)
    {
        try { return _brainFiles.Get(file, f => BrainOf(rel, TextFiles.ReadShared(f))); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    private Brain? BrainOfBlob(string rel, string blob) =>
        _blobTexts.TryGetValue(blob, out var text) ? _brainBlobs.GetOrAdd(rel + "|" + blob, _ => BrainOf(rel, text)) : null;

    private sealed partial class Context
    {
        private readonly Dictionary<string, List<Brain>> _brains = new();
        private readonly Dictionary<string, List<string>> _unitsOfAi = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, HashSet<string>> _namedBy = new(StringComparer.OrdinalIgnoreCase);
        private List<(string Map, string Name)> _dungeons = [];

        private void ReadBrains(bool noTestCopy)
        {
            _brains["project"] = _current.Where(r => Kind(r) == "AI").Select(r => _owner.BrainAt(r, Project(r))).OfType<Brain>().ToList();
            var testBrains = Path.Combine(_owner.TestFolder, "ai", "brains");
            _brains["test"] = noTestCopy || !Directory.Exists(testBrains) ? []
                : Directory.EnumerateFiles(testBrains, "*.json", SearchOption.AllDirectories)
                    .Select(f => Path.GetRelativePath(_owner.TestFolder, f))
                    .Where(r => !r.Contains(@"\_backup\"))
                    .Select(r => _owner.BrainAt(r, Test(r))).OfType<Brain>().ToList();
            _brains["release"] = _owner._atTag.Where(p => Kind(p.Key) == "AI")
                .Select(p => _owner.BrainOfBlob(p.Key, p.Value)).OfType<Brain>().ToList();

            foreach (var brain in _brains.Values.SelectMany(b => b))
            {
                if (!_unitsOfAi.ContainsKey(brain.Id)) _unitsOfAi[brain.Id] = brain.Units;
                foreach (var name in brain.Names.Where(n => !n.Equals(brain.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    if (!_namedBy.TryGetValue(name, out var by)) _namedBy[name] = by = new(StringComparer.OrdinalIgnoreCase);
                    by.Add(brain.Id);
                }
            }
        }

        // The boss whose fight an AI is part of: its own unit, or the closest AI that calls it in or turns into it.
        private string? BossOf(string id, List<string> units)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { id };
            var queue = new Queue<(string Id, List<string> Units)>();
            queue.Enqueue((id, units));
            while (queue.Count > 0)
            {
                var (at, atUnits) = queue.Dequeue();
                var boss = atUnits.FirstOrDefault(UnitRoleLists.Bosses.Contains);
                if (boss != null)
                {
                    var name = _owner._units.Name(boss);
                    return name.Length > 0 ? name : boss;
                }
                if (!_namedBy.TryGetValue(at, out var callers)) continue;
                foreach (var caller in callers)
                    if (seen.Add(caller)) queue.Enqueue((caller, _unitsOfAi.GetValueOrDefault(caller) ?? []));
            }
            return null;
        }

        private string Family(string rel, string kind, Meta meta)
        {
            var parts = rel.Split('\\');
            switch (kind)
            {
                case "map": return "maps";
                case "room" or "dungeon settings": return "rooms:" + DungeonName(parts.Length > 1 ? parts[1] : "");
                case "loot table": return "loot";
                case "settings file": return "settings";
                case "text": return "texts";
            }
            var boss = BossOf(meta.Id, meta.Units);
            if (boss != null) return "boss:" + boss;
            // ai\<brains|formations|behaviors>\<world|generic|original|dungeons\name>\file
            if (parts.Length > 4 && parts[2].Equals("dungeons", StringComparison.OrdinalIgnoreCase)) return "dungeon:" + DungeonName(parts[3]);
            return parts.Length > 3 ? parts[2].ToLowerInvariant() switch { "world" => "world", "generic" => "generic", "original" => "original", _ => "other" } : "other";
        }

        private void ReadDungeonNames()
        {
            using var document = Jsonc.Parse(ReadFile(Path.Combine(_owner.ServerFolder, "dungeons.json")));
            if (document == null || !document.RootElement.TryGetProperty("dungeons", out var list) || list.ValueKind != JsonValueKind.Array) return;
            _dungeons = list.EnumerateArray()
                .Where(d => d.ValueKind == JsonValueKind.Object && d.TryGetProperty("map", out _) && d.TryGetProperty("name", out _))
                .Select(d => (d.GetProperty("map").GetString() ?? "", d.GetProperty("name").GetString() ?? ""))
                .ToList();
        }

        // "bomb" or "dungeon_bomb" -> the dungeon's name in dungeons.json.
        private string DungeonName(string folder)
        {
            var map = folder.StartsWith("dungeon_", StringComparison.OrdinalIgnoreCase) ? folder : "dungeon_" + folder;
            var found = _dungeons.FirstOrDefault(d => d.Map.Equals(map, StringComparison.OrdinalIgnoreCase));
            if (found.Name == null) found = _dungeons.FirstOrDefault(d => d.Map.StartsWith(map + "_", StringComparison.OrdinalIgnoreCase));
            return found.Name ?? Pretty(folder);
        }

        // Two world AI files that name one unit: the server gives it neither. Parts of a boss and summoned units, and AIs
        // that are all called by name from other AIs, are given by name and are fine.
        public List<DiffDouble> Doubles()
        {
            var found = new Dictionary<string, DiffDouble>(StringComparer.OrdinalIgnoreCase);
            foreach (var (side, brains) in _brains)
            {
                var named = new HashSet<string>(brains.SelectMany(b => b.Names.Where(n => !n.Equals(b.Id, StringComparison.OrdinalIgnoreCase))), StringComparer.OrdinalIgnoreCase);
                var byUnit = brains.Where(b => b.Rel.StartsWith(@"ai\brains\world\", StringComparison.OrdinalIgnoreCase))
                    .SelectMany(b => b.Units.Select(u => (Unit: u, b.Id)))
                    .GroupBy(x => x.Unit, x => x.Id, StringComparer.OrdinalIgnoreCase);
                foreach (var group in byUnit)
                {
                    var ids = group.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(i => i).ToList();
                    if (ids.Count < 2 || UnitRoleLists.BossParts.Contains(group.Key) || UnitRoleLists.Spawns.Contains(group.Key) || ids.All(named.Contains)) continue;
                    if (!found.TryGetValue(group.Key, out var entry))
                    {
                        var name = _owner._units.Name(group.Key);
                        found[group.Key] = entry = new DiffDouble { Unit = group.Key, Name = name.Length > 0 ? name : group.Key, Picture = _owner._units.Picture(group.Key) };
                    }
                    entry.Sides[side] = ids;
                }
            }
            var picks = WorldPicks();
            foreach (var entry in found.Values) entry.Picked = picks.Contains(entry.Unit);
            return found.Values.OrderBy(d => d.Name).ToList();
        }

        // The units world-enemies.json of the testing copy gives an AI to (Server > Open world > Enemies).
        private HashSet<string> WorldPicks()
        {
            var units = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using var document = Jsonc.Parse(ReadFile(Test("world-enemies.json")));
            if (document == null || !document.RootElement.TryGetProperty("regions", out var regions) || regions.ValueKind != JsonValueKind.Object) return units;
            foreach (var region in regions.EnumerateObject())
                if (region.Value.ValueKind == JsonValueKind.Object && region.Value.TryGetProperty("ai", out var ai) && ai.ValueKind == JsonValueKind.Object)
                    foreach (var unit in ai.EnumerateObject()) units.Add(unit.Name);
            return units;
        }
    }
}
