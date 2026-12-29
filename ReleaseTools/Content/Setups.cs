using System.Security.Cryptography;
using System.Text.Json;
using SteambirdsLauncher.Core;

namespace SteambirdsReleaseTools;

// Named setups: a name and only the values it changes ("quick test": high XP). One at a time can be on in the testing
// copy (Launcher\dist\server); turning it off puts back what was there. Kept in ReleaseTools\data, never in the project.
internal sealed class Setups(AppPaths paths)
{
    public sealed class Setup
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public Dictionary<string, string> Values { get; set; } = new();   // "file|key.path" -> JSON literal
    }

    public sealed class Active
    {
        public string Id { get; set; } = "";
        public string Stamp { get; set; } = "";                                // copies of the files before it was turned on
        public Dictionary<string, string?> Previous { get; set; } = new();      // null: the key was not there
        public Dictionary<string, string> Applied { get; set; } = new();
        public Dictionary<string, string> Written { get; set; } = new();        // file -> SHA-1 of what was written
    }

    private sealed class Store
    {
        public List<Setup> Setups { get; set; } = new();
        public Active? Active { get; set; }
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };
    private string FileName => Path.Combine(paths.Data, "setups.json");
    private string TestFile(string file) => Path.Combine(paths.TestCopy, "server", file);
    private string Copies(string stamp) => Path.Combine(paths.Data, "setups-backup", stamp);

    private Store Load()
    {
        try
        {
            if (File.Exists(FileName)) return JsonSerializer.Deserialize<Store>(File.ReadAllText(FileName), Options) ?? new Store();
        }
        catch (Exception e) when (e is IOException or JsonException) { throw new InvalidOperationException("setups.json: " + e.Message); }
        return new Store();
    }

    private void Save(Store store)
    {
        Directory.CreateDirectory(paths.Data);
        TextFiles.WriteAtomic(FileName, JsonSerializer.Serialize(store, Options), false);
    }

    public object View()
    {
        var store = Load();
        var active = store.Active;
        return new
        {
            list = store.Setups.Select(s => new { id = s.Id, name = s.Name, values = s.Values }),
            active = active == null ? null : new { id = active.Id, name = NameOf(store, active.Id), keys = active.Applied.Keys },
        };
    }

    private static string NameOf(Store store, string id) => store.Setups.FirstOrDefault(s => s.Id == id)?.Name ?? "?";

    // The name of the setup that is on, and the settings files it changed.
    public (string Name, HashSet<string> Files)? On()
    {
        var store = Load();
        if (store.Active == null) return null;
        return (NameOf(store, store.Active.Id), store.Active.Written.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    public string Keep(string? id, string name, Dictionary<string, string> values)
    {
        var store = Load();
        var setup = store.Setups.FirstOrDefault(s => s.Id == id);
        if (setup == null)
        {
            setup = new Setup { Id = "s" + DateTime.Now.ToString("yyyyMMddHHmmssfff") };
            store.Setups.Add(setup);
        }
        if (name.Trim().Length > 0) setup.Name = name.Trim();
        if (values.Count > 0) setup.Values = values;
        Save(store);
        return setup.Id;
    }

    // Deleting returns it, so that Undo can put it back.
    public Setup Delete(string id)
    {
        var store = Load();
        if (store.Active?.Id == id) { Off(); store = Load(); }
        var setup = store.Setups.FirstOrDefault(s => s.Id == id) ?? throw new InvalidOperationException(Strings.T("That setup is gone."));
        store.Setups.Remove(setup);
        Save(store);
        return setup;
    }

    // Turns a setup on in the testing copy (another one that is on goes off first). Returns what could not be set.
    public List<string> TurnOn(string id)
    {
        var store = Load();
        var setup = store.Setups.FirstOrDefault(s => s.Id == id) ?? throw new InvalidOperationException(Strings.T("That setup is gone."));
        if (store.Active != null) { Off(); store = Load(); }

        var active = new Active { Id = id, Stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") };
        var missing = new List<string>();
        var writes = new List<(string File, string Path, string Text, bool Bom)>();
        foreach (var group in setup.Values.GroupBy(v => v.Key.Split('|')[0]))
        {
            var path = TestFile(group.Key);
            if (!File.Exists(path)) { missing.AddRange(group.Select(g => g.Key)); continue; }
            var text = TextFiles.ReadKeepingBom(path, out var bom);
            var changed = false;
            foreach (var (key, literal) in group)
            {
                var segments = key.Split('|')[1].Split('.');
                var current = JsoncEdit.Raw(text, segments);
                var next = JsoncEdit.Set(text, segments, SettingValue.Styled(literal, current));
                if (next == null) { missing.Add(key); continue; }
                active.Previous[key] = current;
                active.Applied[key] = literal;
                text = next;
                changed = true;
            }
            if (!changed) continue;
            using (var check = Jsonc.Parse(text))
                if (check == null) throw new InvalidOperationException("The result of " + group.Key + " would not be valid JSON.");
            writes.Add((group.Key, path, text, bom));
        }
        if (writes.Count == 0) throw new InvalidOperationException(Strings.T("Nothing could be set: build the testing copy first."));

        Directory.CreateDirectory(Copies(active.Stamp));
        foreach (var (file, path, text, bom) in writes)
        {
            File.Copy(path, Path.Combine(Copies(active.Stamp), file), true);
            TextFiles.WriteAtomic(path, text, bom);
            active.Written[file] = Hash(path);
        }
        store.Active = active;
        Save(store);
        return missing;
    }

    // Puts the testing copy back. A value changed since it was turned on stays as it is now; returns those.
    public List<string> Off()
    {
        var store = Load();
        var active = store.Active;
        var kept = new List<string>();
        if (active == null) return kept;
        foreach (var (file, hash) in active.Written)
        {
            var path = TestFile(file);
            if (!File.Exists(path)) continue;
            var copy = Path.Combine(Copies(active.Stamp), file);
            if (Hash(path) == hash && File.Exists(copy))
            {
                File.Copy(copy, path, true);
                continue;
            }
            var text = TextFiles.ReadKeepingBom(path, out var bom);
            foreach (var (key, applied) in active.Applied.Where(a => a.Key.StartsWith(file + "|", StringComparison.OrdinalIgnoreCase)))
            {
                var segments = key.Split('|')[1].Split('.');
                var current = JsoncEdit.Raw(text, segments);
                if (current == null) continue;
                if (!SettingValue.Same(current, applied)) { kept.Add(key); continue; }
                var previous = active.Previous.GetValueOrDefault(key);
                text = previous == null ? JsoncEdit.Remove(text, segments) : JsoncEdit.Set(text, segments, previous) ?? text;
            }
            TextFiles.WriteAtomic(path, text, bom);
        }
        store.Active = null;
        Save(store);
        return kept;
    }

    private static string Hash(string path) => Convert.ToHexString(SHA1.HashData(File.ReadAllBytes(path)));
}
