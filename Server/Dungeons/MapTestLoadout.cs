using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

// The loadout of the map test pilot (the "Test loadout" window of the map editor, Launcher\Editor\MapTestLoadoutForm.cs).
//
// Two files, both in the server folder:
//   catalog\maptest_loadout_options.json   what the window offers, written by "SteambirdsServer.exe --test-loadout-options"
//                                          (one run that reads the configBinary and exits; no ports, no accounts). Format 2:
//                                            - "items": every item any plane can wear in the four slots, once each (name, tier, type, element,
//                                              damage per second, stat lines, lore text),
//                                            - "classes": per plane class and equipment slot the ids of EVERY item that class can wear
//                                              (strongest first) and the id of the one called the strongest; "alternateSlots" lists the
//                                              slots that have a second (swap) slot, which is the main gun for every plane.
//                                          The window filters and searches this list; nothing is cut down here.
//   maptest\loadout.json                   what the window saved: plane and equipment for the test server, plus client-only
//                                          godMode and speedMultiplier settings (read by the launcher when it opens the game),
//                                          and godItems / maxUpgrades (the server applies both at every login).
//                                          A missing file, or a file that does not say, means god items and max plane upgrades are on.
//                                          The server reads plane and equipment at every login; a slot left out keeps the
//                                          default (tier 10 equipment, and no alternate gun), unless god items replace the engine and armor.
//                                          The key of an alternate item is the slot name behind "Alternate" ("AlternateMainGun").
//
// "Strongest" is an estimate: the highest tier first (obsolete items, cosmetic trails and the tier 999 engines never count), then the
// damage per second of the guns, plus the size of the stat mods for items that are not weapons.
public static class MapTestLoadout
{
    public const string ExportArgument = "--test-loadout-options";
    public const string OptionsFileName = "maptest_loadout_options.json";
    public const string LoadoutFileName = "loadout.json";
    public const int OptionsFormat = 2;

    // The key of the item of a slot's second (swap) place in the loadout file: "AlternateMainGun".
    public const string AlternatePrefix = "Alternate";

    // Debug equipment the game ships and then marks obsolete (engine_god, armor_god) or as a nameless upgrade (upgrade_god).
    // The same ids are in Launcher\Core\MapTestLoadoutFile.cs, which only uses them to show the choice.
    public const string GodEngineId = "engine_god";
    public const string GodArmorId = "armor_god";
    public const string GodUpgradeId = "upgrade_god";

    private static readonly string[] Elements = { "fire", "ice", "lightning", "poison", "water" };
    private const int HighestNormalTier = 10;
    private const int HighestSpecialTier = 100;
    private const int MaximumStatLines = 8;
    private const int MaximumStatLineLength = 240;

    public static string OptionsPath => Path.Combine(ItemCatalogExport.FolderPath, OptionsFileName);
    public static string LoadoutPath => Path.Combine(Directory.GetCurrentDirectory(), MapTest.FolderName, LoadoutFileName);

    // What the pilot of the test asked for. Plane = "" and no items = the default test pilot.
    public sealed class Choice
    {
        public string Plane = "";
        public Dictionary<string, string> Items = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Missing in the file: on. God items wear engine_god and armor_god and stack upgrade_god to the class cap.
        public bool GodItems = true;
        // Missing in the file: on. Every other plane upgrade is stacked to the class cap.
        public bool MaxUpgrades = true;
    }

    // The items of a loadout the plane can really wear, by slot name: the ones in the slots and the ones in the alternate (swap) places.
    public sealed class WornItems
    {
        public Dictionary<string, ItemDef> Equipped = new Dictionary<string, ItemDef>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ItemDef> Alternate = new Dictionary<string, ItemDef>(StringComparer.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------ the options file (one run of the server)

    // True when the arguments asked for the options file (it was written, or the reason was logged): Main stops there.
    public static bool HandleExportCommand(string[] args, Action<string, string> log)
    {
        if (!args.Any(a => string.Equals(a, ExportArgument, StringComparison.OrdinalIgnoreCase))) return false;

        if (!ConfigBinary.Loaded) ConfigBinary.Load(log);
        if (!ConfigBinary.Loaded || !ItemCatalog.Load(log))
        {
            log("MAPTEST", "ERROR: the configBinary of the game was not found, so there is no item list for the loadout");
            Environment.ExitCode = 2;
            return true;
        }
        try
        {
            Directory.CreateDirectory(ItemCatalogExport.FolderPath);
            File.WriteAllText(OptionsPath, BuildOptions().ToJsonString(new JsonSerializerOptions { WriteIndented = true }),
                new System.Text.UTF8Encoding(false));
            log("MAPTEST", "loadout options written: " + OptionsPath);
        }
        catch (Exception e)
        {
            log("MAPTEST", "ERROR: could not write " + OptionsPath + ": " + e.Message);
            Environment.ExitCode = 2;
        }
        return true;
    }

    private static JsonObject BuildOptions()
    {
        var table = new JsonObject();
        var scored = new Dictionary<string, Scored>(StringComparer.Ordinal);
        var classes = new JsonArray();
        foreach (PlaneClassInfo info in ItemCatalog.Classes.Values.Where(c => !c.PreRelease).OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
        {
            var slots = new JsonObject();
            var alternateSlots = new JsonArray();
            foreach (int slot in ItemCatalog.EquipSlotsInWireOrder)
            {
                List<Scored> ordered = SlotItems(info, slot, scored, out Scored? strongest);
                var ids = new JsonArray();
                foreach (Scored item in ordered)
                {
                    ids.Add(JsonValue.Create(item.Def.Id));
                    if (!table.ContainsKey(item.Def.Id)) table[item.Def.Id] = ItemEntry(item);
                }
                var node = new JsonObject { ["items"] = ids };
                if (strongest != null) node["strongest"] = strongest.Def.Id;
                slots[ItemCatalog.SlotName(slot)] = node;
                if (ItemCatalog.HasAlternativeSlot(slot)) alternateSlots.Add(JsonValue.Create(ItemCatalog.SlotName(slot)));
            }
            classes.Add(new JsonObject { ["id"] = info.Id, ["name"] = info.Name, ["alternateSlots"] = alternateSlots, ["slots"] = slots });
        }
        return new JsonObject
        {
            ["format"] = OptionsFormat,
            ["build"] = ConfigBinary.BuildId,
            ["items"] = table,
            ["classes"] = classes
        };
    }

    private sealed class Scored
    {
        public ItemDef Def = null!;
        public double Dps;
        public double Mods;
        public int Grade;                         // "armor_fire_10" -> 10, "armor_fire" -> 0
        public double Score => Dps + Mods;
    }

    // Every item of the slot the class can wear, strongest first, and the one that counts as the strongest. Obsolete and pre-release
    // items are not offered (the game does not give them out either), except the god equipment (engine_god, armor_god), which is
    // listed first; everything else is offered, special tiers and cosmetic pieces included.
    private static List<Scored> SlotItems(PlaneClassInfo info, int slot, Dictionary<string, Scored> cache, out Scored? strongest)
    {
        List<Scored> usable = ItemCatalog.All
            .Where(d => d.SlotValue == slot && !d.PreRelease && info.AllowsTag(d.Tag) && (!d.Obsolete || IsGodEquipment(d)))
            .Select(d => Score(d, cache)).ToList();

        // Strongest: the guns can come from the special tier 100 (the Apache of the walker); engines and armor only from the normal tiers,
        // where the special ones are odd pieces (an engine that only turns faster). The tier 999 pieces are cosmetic trails and speed engines.
        bool gunSlot = slot == ItemCatalog.SlotMainGun || slot == ItemCatalog.SlotSecondaryAttack;
        int highestTier = gunSlot ? HighestSpecialTier : HighestNormalTier;
        Func<Scored, int> rank = s => s.Def.Tier >= 0 && s.Def.Tier <= highestTier ? s.Def.Tier : -1;

        // An item with no name in the game's texts (its name is its id: "wasp_forward_10", an unfinished piece with a clip of a million shots)
        // is still offered, but comes after the named ones and is never the strongest.
        List<Scored> ordered = usable.OrderByDescending(s => IsGodEquipment(s.Def)).ThenByDescending(s => HasGameName(s.Def))
            .ThenByDescending(rank).ThenByDescending(s => s.Score)
            .ThenByDescending(s => s.Grade).ThenBy(s => s.Def.Tier).ThenBy(s => s.Def.Id, StringComparer.Ordinal).ToList();
        strongest = ordered.FirstOrDefault(s => rank(s) >= 0 && HasGameName(s.Def));
        return ordered;
    }

    private static bool HasGameName(ItemDef def) => !string.Equals(ItemCatalog.Name(def.Id), def.Id, StringComparison.Ordinal);

    private static JsonObject ItemEntry(Scored item)
    {
        ItemCatalogExport.Entry record = ItemCatalogExport.Describe(item.Def);
        var entry = new JsonObject
        {
            ["name"] = ItemCatalog.Name(item.Def.Id),
            ["tier"] = item.Def.Tier
        };
        if (item.Def.Tag.Length > 0) entry["type"] = item.Def.Tag;
        string element = ElementOf(item.Def);
        if (element.Length > 0) entry["element"] = element;
        if (item.Dps > 0) entry["dps"] = Math.Round(item.Dps, 1);
        if (item.Mods > 0) entry["power"] = Math.Round(item.Mods, 1);
        string description = record.Description.Replace("\r", " ").Replace("\n", " ").Trim();
        if (description.Length > 0) entry["description"] = description;
        var stats = new JsonArray();
        foreach (string line in record.Stats.Take(MaximumStatLines))
            stats.Add(JsonValue.Create(line.Length > MaximumStatLineLength ? line.Substring(0, MaximumStatLineLength - 3) + "..." : line));
        if (stats.Count > 0) entry["stats"] = stats;
        return entry;
    }

    private static Scored Score(ItemDef def, Dictionary<string, Scored> cache)
    {
        if (cache.TryGetValue(def.Id, out Scored? known)) return known;
        double mods = 0;
        foreach (ItemStatMod mod in def.StatMods)
        {
            // Add: the amount itself (Armor +30). Multiply: how far from x1, ten times (Damage x1.7). Others are not counted.
            if (mod.Math == ItemStatMod.StatModMathAdd) mods += Math.Max(0, mod.Amount);
            else if (mod.Math == ItemStatMod.StatModMathMultiply) mods += Math.Max(0, mod.Amount - 1f) * 10;
        }
        var scored = new Scored { Def = def, Dps = ItemCatalogExport.WeaponDps(def), Mods = Math.Min(mods, 1000), Grade = GradeOf(def.Id) };
        cache[def.Id] = scored;
        return scored;
    }

    private static int GradeOf(string id)
    {
        int at = id.LastIndexOf('_');
        return at >= 0 && int.TryParse(id.AsSpan(at + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int grade) ? grade : 0;
    }

    // The element of an item: a part of its id that names one ("laser_fire_10", "armor_ice_10"). "" when it has none.
    private static string ElementOf(ItemDef def) => Elements.FirstOrDefault(element => HasElement(def.Id, element)) ?? "";

    private static bool HasElement(string id, string element) =>
        id.Split('_').Any(part => string.Equals(part, element, StringComparison.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ the saved choice (read at each login)

    public static Choice Read(Action<string, string> log)
    {
        var choice = new Choice();
        try
        {
            if (!File.Exists(LoadoutPath)) return choice;
            if (JsonNode.Parse(File.ReadAllText(LoadoutPath), null, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip }) is not JsonObject root)
                return choice;
            choice.Plane = root["plane"]?.GetValue<string>()?.Trim() ?? "";
            if (root["godItems"] is JsonValue godItems && godItems.TryGetValue(out bool godOn)) choice.GodItems = godOn;
            if (root["maxUpgrades"] is JsonValue maxUpgrades && maxUpgrades.TryGetValue(out bool upgradesOn)) choice.MaxUpgrades = upgradesOn;
            if (root["items"] is JsonObject items)
            {
                foreach (KeyValuePair<string, JsonNode?> pair in items)
                {
                    string id = pair.Value is JsonValue v && v.TryGetValue(out string? text) ? text?.Trim() ?? "" : "";
                    if (id.Length > 0) choice.Items[pair.Key] = id;
                }
            }
        }
        catch (Exception e)
        {
            log("MAPTEST", "the loadout file " + LoadoutPath + " could not be read (" + e.Message + "): the default test pilot is used");
        }
        return choice;
    }

    // The plane class the test pilot flies: the one of the loadout when the game has it, else "" (the default walker).
    public static string ChosenClass(Choice choice) =>
        choice.Plane.Length > 0 && ItemCatalog.GetClass(choice.Plane) is { PreRelease: false } info ? info.Id : "";

    // The items of the loadout the class can really wear. What does not exist, does not fit the slot of its key or is not usable by the
    // class is skipped and logged. An "Alternate<Slot>" key is the second place of that slot (only the main gun has one).
    public static WornItems ItemsFor(Choice choice, string planeClass, Action<string, string> log)
    {
        var result = new WornItems();
        PlaneClassInfo? info = ItemCatalog.GetClass(planeClass);
        foreach (KeyValuePair<string, string> pair in choice.Items)
        {
            bool alternate = pair.Key.StartsWith(AlternatePrefix, StringComparison.OrdinalIgnoreCase);
            int slot = ItemCatalog.ParseSlot(alternate ? pair.Key.Substring(AlternatePrefix.Length) : pair.Key);
            ItemDef? def = ItemCatalog.Get(pair.Value);
            if (def == null || !def.IsEquippable || info == null || !info.AllowsTag(def.Tag) || slot < 0 || def.SlotValue != slot ||
                (alternate && !ItemCatalog.HasAlternativeSlot(slot)))
            {
                log("MAPTEST", "loadout: '" + pair.Value + "' is not an item " + planeClass + " can wear in " + pair.Key + ": skipped");
                continue;
            }
            (alternate ? result.Alternate : result.Equipped)[def.Slot] = def;
        }
        return result;
    }

    // engine_god and armor_god. upgrade_god is a plane upgrade, not a worn item.
    public static bool IsGodEquipment(ItemDef def) =>
        string.Equals(def.Id, GodEngineId, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(def.Id, GodArmorId, StringComparison.OrdinalIgnoreCase);

    public static bool IsGodItem(ItemDef def) =>
        IsGodEquipment(def) || string.Equals(def.Id, GodUpgradeId, StringComparison.OrdinalIgnoreCase);

    // How many of each plane upgrade the test pilot holds. Empty when both switches are off (the caller clears what was there).
    // upgrade_god, when asked for, is stacked to the cap of its stats and fills those stats by itself: a weaker upgrade of the
    // same stat is left out, so dictionary order cannot spend the cap before the god bonus. Every other upgrade is stacked to
    // the cap of its own stat. The client (GameStatModifiers.ResolveUpgradesForStat) stops at that cap.
    public static Dictionary<string, int> UpgradeCounts(string planeClass, bool godItems, bool maxUpgrades)
    {
        var result = new Dictionary<string, int>(StringComparer.Ordinal);
        if (!godItems && !maxUpgrades) return result;

        PlaneClassInfo? info = ItemCatalog.GetClass(planeClass);
        int Cap(string stat) => info != null ? info.UpgradeCap(stat) : PlaneClassInfo.DefaultUpgradeCapValue;

        ItemDef? god = null;
        var godStats = new HashSet<string>(StringComparer.Ordinal);
        if (godItems && ItemCatalog.Get(GodUpgradeId) is ItemDef found && found.SlotValue == ItemCatalog.SlotUpgrade)
        {
            god = found;
            foreach (ItemStatMod mod in god.StatMods)
                if (mod.Name.Length > 0) godStats.Add(mod.Name);
            int count = CountFor(god, Cap);
            if (count > 0) result[god.Id] = count;
        }

        if (!maxUpgrades) return result;
        foreach (ItemDef def in ItemCatalog.All
            .Where(d => d.SlotValue == ItemCatalog.SlotUpgrade && !d.Obsolete && !d.PreRelease && !IsGodItem(d))
            .OrderBy(d => d.Id, StringComparer.Ordinal))
        {
            if (godStats.Count > 0 && def.StatMods.Any(m => m.Name.Length > 0 && godStats.Contains(m.Name))) continue;
            int count = CountFor(def, Cap);
            if (count > 0) result[def.Id] = count;
        }
        return result;
    }

    // The most copies that still fit every stat this upgrade changes. An upgrade with no stat still counts as one.
    private static int CountFor(ItemDef def, Func<string, int> cap)
    {
        int count = int.MaxValue;
        bool any = false;
        foreach (string stat in def.StatMods.Select(m => m.Name).Where(n => n.Length > 0).Distinct(StringComparer.Ordinal))
        {
            any = true;
            count = Math.Min(count, Math.Max(0, cap(stat)));
        }
        return any ? count : 1;
    }
}
