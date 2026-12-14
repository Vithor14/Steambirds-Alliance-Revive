using System.Text.Json;

// Dungeon part of a map file (maps\dungeon_*.json). Maps reads the geometry of the same file (floor, walls,
// points, areas, gates, checkpoints, signs); this class reads what only the dungeon server uses:
//   - "types": unit types of the map, with the fields of enemies.json plus the dungeon extras (onDeath, sequence,
//     barks, durationSeconds, periodicSummon, dpsChest, miniboss);
//   - "encounters": one per room (units with positions, or waves);
//   - "gates" again (for "opensWhen" and "room", which Maps does not keep) and "sideGates";
//   - "buildings" again (the storage carrier of a dungeon and its "leavesWhen" / "leavesAfter", which Maps does not keep);
//   - "routes", "exit", "nextDungeon" and the metadata (key, portalItem, quest).
// The format is described in maps\README.md.
//
// Unit types are registered in Enemies with the key "<map id>/<type>", so two maps can use the same name
// for different types and nothing collides with enemies.json.
public static class DungeonMapData
{
    // ================================================================== file (JSON)

    public sealed class DungeonFile
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Terrain { get; set; } = "";
        public string Source { get; set; } = "";
        public string Key { get; set; } = "";
        public string PortalItem { get; set; } = "";
        public string Quest { get; set; } = "";
        public ExitRule? Exit { get; set; }
        public NextDungeon? NextDungeon { get; set; }
        public Dictionary<string, float>? Values { get; set; }
        public List<GateDef>? Gates { get; set; }
        public List<GateDef>? SideGates { get; set; }
        public List<BuildingDef>? Buildings { get; set; }
        public Dictionary<string, List<RoutePoint>>? Routes { get; set; }
        public Dictionary<string, JsonElement>? Types { get; set; }
        public List<EncounterDef>? Encounters { get; set; }
        // Units that belong to no room, in the groups of a room's "enemies" (DungeonServer.Free.cs).
        public List<PlacedUnits>? FreeEnemies { get; set; }
    }

    public sealed class ExitRule
    {
        public string Point { get; set; } = "portal";
        public string When { get; set; } = "";
    }

    public sealed class NextDungeon
    {
        public string Map { get; set; } = "";
        public string Point { get; set; } = "";
        public string When { get; set; } = "";
    }

    // Gate: a row (sj, siDe..siAte) in "gates" or a column (si, sjDe..sjAte) in "sideGates".
    public sealed class GateDef
    {
        public string Name { get; set; } = "";
        public string Type { get; set; } = "";
        public int Sj { get; set; }
        public int SiFrom { get; set; }
        public int SiTo { get; set; }
        public int Si { get; set; }
        public int SjFrom { get; set; }
        public int SjTo { get; set; }
        public bool Damageable { get; set; }
        // The boxes wear the enemy shield and take no damage (the gate is locked, whatever "damageable" says).
        public bool Shielded { get; set; }
        // False: one broken box drops the gate. True: each box dies on its own, and the gate opens when the last one does.
        public bool BreakApart { get; set; }
        public string OpensWhen { get; set; } = "";
        // Degrees of each box, clockwise from +y. Null = 0 (a laser gate 315): Shared\Maps\GateFacing.cs. The row itself does not turn.
        public float? Rot { get; set; }
        // Room the gate leads into (used by "closesOnEnter").
        public string Room { get; set; } = "";
    }

    // A building of the dungeon ("buildings" of the map file): only the storage carrier (prefab 21, SteambirdsShared.DungeonBuildings).
    // It appears when the dungeon starts. "leavesWhen" (a condition, like the "opensWhen" of a gate) and "leavesAfter" (seconds
    // after the dungeon starts, 0 = never) make it go away; with neither it stays until the dungeon ends.
    public sealed class BuildingDef
    {
        public int Prefab { get; set; }
        public string Name { get; set; } = "";
        public float U { get; set; }
        public float V { get; set; }
        public float Rot { get; set; }
        public string LeavesWhen { get; set; } = "";
        public float LeavesAfter { get; set; }
    }

    public sealed class RoutePoint
    {
        public float U { get; set; }
        public float V { get; set; }
    }

    public sealed class PosDef
    {
        public float U { get; set; }
        public float V { get; set; }
        public float Rot { get; set; }
    }

    public sealed class PlacedUnits
    {
        public string Type { get; set; } = "";
        public List<PosDef>? Pos { get; set; }
        public string Note { get; set; } = "";
        public string Route { get; set; } = "";
        public string Behavior { get; set; } = "";
        public bool Miniboss { get; set; }
        // Empty = with the room. "death:<type>" = only appears when a unit of that type dies (rewards, portals).
        public string Wakes { get; set; } = "";
    }

    public sealed class WaveDef
    {
        public string Name { get; set; } = "";
        public float DelayBeforeSeconds { get; set; } = 4f;
        public string Message { get; set; } = "";
        public List<PlacedUnits>? Groups { get; set; }
    }

    public sealed class EncounterDef
    {
        public string Room { get; set; } = "";
        public string Area { get; set; } = "";
        public string Line { get; set; } = "";
        // onEnter (the player enters the room area), script / drill (scripted; for now also when entering),
        //         // death:<type> (when a unit of that type dies).
        public string Wakes { get; set; } = "onEnter";
        public bool Boss { get; set; }
        public bool Miniboss { get; set; }
        public bool ClosesOnEnter { get; set; }
        public bool AltarRoom { get; set; }
        public string Note { get; set; } = "";
        public List<string>? Controllers { get; set; }
        public List<PlacedUnits>? Enemies { get; set; }
        public List<WaveDef>? Waves { get; set; }
    }

    // Dungeon fields of a unit type (the rest goes to Enemies.EnemyType).
    public sealed class UnitExtras
    {
        public bool Miniboss { get; set; }
        // Type that appears where the unit died (wrecks "*DEATH", reward chests).
        public string OnDeath { get; set; } = "";
        // Type that appears where the unit went off by itself on a player (a mine). When set, a unit that is shot down
        // spawns "onDeath" (nothing, if empty) instead, so a mine only releases its blast when a player flies into it.
        public string OnContact { get; set; } = "";
        // Types that appear one after the other where the previous one died (Phoenix eggs, Giant Egg -> Poison God).
        public List<string>? Sequence { get; set; }
        // Bark keys (Texts/bark of the client) by moment: onWake, onDeath...
        public Dictionary<string, string>? Barks { get; set; }
        // For an invisible controller, which is never created: the portrait ("sergeant"...) that says its "onWake" line when its
        // room wakes, as a radio call.
        public string Radio { get; set; } = "";
        // > 0: the unit ends by itself after this time, as if destroyed (eggs of a sequence).
        public float DurationSeconds { get; set; }
        // true: the unit never counts to clear its room, even if it is an armed enemy (the invisible ring-firers
        // that appear when a barrel explodes live a second and must not hold the room).
        public bool ExcludeFromRoomClear { get; set; }
        public PeriodicSummon? PeriodicSummon { get; set; }
        public DpsChest? DpsChest { get; set; }
        // Bombs and barrels that set each other off (the Bomb Factory's chain reaction).
        public ChainReaction? ChainReaction { get; set; }
        public string Route { get; set; } = "";
        public string Target { get; set; } = "";
        public string Note { get; set; } = "";
    }

    // The unit calls more units while awake: "count" every "seconds", at most "max" alive at a time,
    // only below "belowHealth" (1 = from the start).
    public sealed class PeriodicSummon
    {
        public string Type { get; set; } = "";
        public float Seconds { get; set; } = 5f;
        public int Count { get; set; } = 1;
        public int Max { get; set; } = 4;
        public float BelowHealth { get; set; } = 1f;
        // false: the summoned units do not count to clear the room (mines dropped by a blimp, bombs laid by a carrier).
        public bool CountsForRoomClear { get; set; } = true;
    }

    // When a unit with this field goes off (dies), every other unit WITH this field within "radius" (world units) goes off
    // "delaySeconds" later, and so on: one bomb sets the whole cluster off.
    public sealed class ChainReaction
    {
        public float Radius { get; set; } = 14f;
        public float DelaySeconds { get; set; } = 0.25f;
    }

    // Big treasure (DPS chest of the low tier dungeons, patch of 2019): break it within "seconds" from the first hit
    // and "reward" appears; otherwise it disappears and "fail" appears.
    public sealed class DpsChest
    {
        public float Seconds { get; set; } = 20f;
        public string Reward { get; set; } = "";
        public string Fail { get; set; } = "";
    }

    // ================================================================== loaded data

    public sealed class Loaded
    {
        public string MapId = "";
        public string Path = "";
        public DungeonFile File = new DungeonFile();
        public readonly Dictionary<string, Enemies.EnemyType> Types =
            new Dictionary<string, Enemies.EnemyType>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string, UnitExtras> Extras = new Dictionary<string, UnitExtras>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Warnings = new List<string>();
        public float HealthMultiplier = 1f;

        public string Prefix => MapId + "/";
        public string Key(string localType) => Prefix + localType;

        public UnitExtras ExtrasOf(string localType)
        {
            return Extras.TryGetValue(localType, out UnitExtras? e) ? e : Empty;
        }

        public bool HasType(string localType) => Types.ContainsKey(localType);

        // The game unit of a type of the map (its name when the map says none).
        public string Template(string localType) =>
            Types.TryGetValue(localType, out Enemies.EnemyType? type) && !string.IsNullOrWhiteSpace(type.Template) ? type.Template : localType;

        public List<EncounterDef> Encounters => File.Encounters ?? new List<EncounterDef>();

        public List<PlacedUnits> FreeEnemies => File.FreeEnemies ?? new List<PlacedUnits>();
    }

    private static readonly UnitExtras Empty = new UnitExtras();

    private sealed class CacheEntry
    {
        public Loaded? Data;
        public DateTime Date;
        public float HealthMultiplier;
    }

    private static readonly Dictionary<string, CacheEntry> cache = new Dictionary<string, CacheEntry>(StringComparer.OrdinalIgnoreCase);
    private static readonly object padlock = new object();

    private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    // Dungeon data of a map, read again when the file changes. healthMultiplier (dungeons.json) multiplies the health
    // of every type. Throws InvalidOperationException when the file cannot be read and there is no older version.
    public static Loaded Get(string mapId, float healthMultiplier, Action<string, string> log)
    {
        lock (padlock)
        {
            string path = Maps.FilePath(mapId);
            DateTime date = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            cache.TryGetValue(mapId, out CacheEntry? current);
            if (current?.Data != null && current.Date == date && Math.Abs(current.HealthMultiplier - healthMultiplier) < 0.0001f)
                return current.Data;

            try
            {
                if (!File.Exists(path)) throw new FileNotFoundException("file not found", path);
                Loaded data = Read(mapId, path, healthMultiplier);
                cache[mapId] = new CacheEntry { Data = data, Date = date, HealthMultiplier = healthMultiplier };
                log("DUNGEON", "dungeon data of '" + mapId + "' " + (current?.Data == null ? "loaded" : "reloaded") + ": " +
                    data.Types.Count + " types, " + data.Encounters.Count + " rooms with an encounter, " +
                    (data.File.Gates?.Count ?? 0) + " gates + " + (data.File.SideGates?.Count ?? 0) + " side" +
                    (Math.Abs(healthMultiplier - 1f) > 0.0001f ? ", health x" + Maps.Num(healthMultiplier) : ""));
                foreach (string w in data.Warnings) log("DUNGEON", "warning in " + mapId + ": " + w);
                return data;
            }
            catch (Exception e)
            {
                string reason = e is JsonException j ? "invalid JSON: " + j.Message : e.Message;
                if (current?.Data != null)
                {
                    current.Date = date;
                    log("DUNGEON", "ERROR reloading the dungeon data of " + path + ": " + reason + " (the previous version stays)");
                    return current.Data;
                }
                throw new InvalidOperationException("dungeon data of '" + mapId + "' did not load (" + path + "): " + reason, e);
            }
        }
    }

    private static Loaded Read(string mapId, string path, float healthMultiplier) => Parse(mapId, path, File.ReadAllText(path), healthMultiplier);

    // The dungeon data of a map that is not a file (the maps of procedural dungeons): read from its text, never cached, so each
    // instance has its own. The types are registered with the map id like those of a file.
    public static Loaded FromText(string mapId, string label, string text, float healthMultiplier, Action<string, string> log)
    {
        Loaded data = Parse(mapId, label, text, healthMultiplier);
        log("DUNGEON", "dungeon data of '" + mapId + "' made: " + data.Types.Count + " types, " + data.Encounters.Count + " rooms with an encounter, " +
            (data.File.Gates?.Count ?? 0) + " gates + " + (data.File.SideGates?.Count ?? 0) + " side");
        foreach (string w in data.Warnings) log("DUNGEON", "warning in " + mapId + ": " + w);
        return data;
    }

    private static Loaded Parse(string mapId, string path, string text, float healthMultiplier)
    {
        DungeonFile? file = JsonSerializer.Deserialize<DungeonFile>(text, Options);
        if (file == null) throw new InvalidDataException("empty file");

        var data = new Loaded { MapId = mapId, Path = path, File = file, HealthMultiplier = healthMultiplier };
        Dictionary<string, JsonElement> types = file.Types ?? new Dictionary<string, JsonElement>();

        foreach (KeyValuePair<string, JsonElement> pair in types)
        {
            string raw = pair.Value.GetRawText();
            Enemies.EnemyType? type;
            UnitExtras? extras;
            try
            {
                type = JsonSerializer.Deserialize<Enemies.EnemyType>(raw, Options);
                extras = JsonSerializer.Deserialize<UnitExtras>(raw, Options);
            }
            catch (JsonException e)
            {
                data.Warnings.Add("type '" + pair.Key + "' unreadable: " + e.Message);
                continue;
            }
            if (type == null) continue;
            if (string.IsNullOrWhiteSpace(type.Name)) type.Name = pair.Key;
            if (healthMultiplier > 0f) type.HealthMultiplier = (type.HealthMultiplier > 0f ? type.HealthMultiplier : 1f) * healthMultiplier;
            data.Types[pair.Key] = type;
            data.Extras[pair.Key] = extras ?? new UnitExtras();
        }

        // Types that fly along a path ("route" = a name of "routes"): the points go to the type in world coordinates.
        foreach (KeyValuePair<string, Enemies.EnemyType> pair in data.Types)
        {
            string routeName = pair.Value.Route;
            if (string.IsNullOrWhiteSpace(routeName)) continue;
            if (file.Routes == null || !file.Routes.TryGetValue(routeName, out List<RoutePoint>? routePoints) || routePoints == null || routePoints.Count < 2)
            {
                // Only a unit that flies by the route needs it ("route" on other types is a note for later scripts).
                if (string.Equals(Enemies.TypeFlight(pair.Value), "route", StringComparison.OrdinalIgnoreCase))
                    data.Warnings.Add("type '" + pair.Key + "': the route '" + routeName + "' does not exist or has fewer than 2 points");
                continue;
            }
            var world = new List<(float X, float Y)>();
            foreach (RoutePoint rp in routePoints)
            {
                Ground.ToWorld(rp.U / Ground.CellSize, rp.V / Ground.CellSize, out float wx, out float wy);
                world.Add((wx, wy));
            }
            pair.Value.RoutePoints = world;
        }

        // References to types that do not exist: warned once, ignored when the room is built.
        foreach (KeyValuePair<string, UnitExtras> pair in data.Extras)
        {
            UnitExtras e = pair.Value;
            if (e.OnContact.Length > 0 && !data.HasType(e.OnContact)) data.Warnings.Add("'" + pair.Key + "' onContact '" + e.OnContact + "' has no type");
            if (e.OnDeath.Length > 0 && !data.HasType(e.OnDeath)) data.Warnings.Add("'" + pair.Key + "' aoMorrer '" + e.OnDeath + "' has no type");
            foreach (string s in e.Sequence ?? new List<string>())
            {
                if (!data.HasType(s)) data.Warnings.Add("'" + pair.Key + "' sequence '" + s + "' has no type");
            }
            if (e.PeriodicSummon != null && !data.HasType(e.PeriodicSummon.Type))
                data.Warnings.Add("'" + pair.Key + "' invocacaoPeriodica '" + e.PeriodicSummon.Type + "' has no type");
            if (e.DpsChest != null)
            {
                if (e.DpsChest.Reward.Length > 0 && !data.HasType(e.DpsChest.Reward))
                    data.Warnings.Add("'" + pair.Key + "' dpsChest.reward '" + e.DpsChest.Reward + "' has no type");
                if (e.DpsChest.Fail.Length > 0 && !data.HasType(e.DpsChest.Fail))
                    data.Warnings.Add("'" + pair.Key + "' dpsChest.fail '" + e.DpsChest.Fail + "' has no type");
            }
        }
        foreach (EncounterDef enc in data.Encounters)
        {
            foreach (PlacedUnits p in AllUnits(enc))
            {
                if (!data.HasType(p.Type)) data.Warnings.Add("room '" + enc.Room + "': type '" + p.Type + "' is not in \"types\"");
            }
        }
        foreach (PlacedUnits p in data.FreeEnemies)
        {
            if (!data.HasType(p.Type)) data.Warnings.Add("free enemies: type '" + p.Type + "' is not in \"types\"");
        }
        ApplyGateRules(data, file); // before the check below: it makes the types of the game walls a gate names
        foreach (GateDef g in (file.Gates ?? new List<GateDef>()).Concat(file.SideGates ?? new List<GateDef>()))
        {
            if (!data.HasType(g.Type)) data.Warnings.Add("gate '" + g.Name + "': type '" + g.Type + "' is not in \"types\"");
        }
        foreach (BuildingDef b in file.Buildings ?? new List<BuildingDef>())
        {
            if (SteambirdsShared.DungeonBuildings.IsAllowed(b.Prefab)) continue;
            data.Warnings.Add("building '" + (string.IsNullOrWhiteSpace(b.Name) ? "?" : b.Name) + "': prefab " + b.Prefab +
                " does not work in a dungeon, only " + SteambirdsShared.DungeonBuildings.StorageCarrier + " (the storage carrier); it is ignored");
        }

        ApplyDigDefaults(data);
        Register(data);
        return data;
    }

    // A shielded gate is a locked one (nothing may treat it as a barricade), and a gate may name one of the game's destroyable walls without declaring it
    // in "types" (the blocks of the editor's gate tools in a room of a procedural dungeon): it gets an idle unit made from that wall.
    private static void ApplyGateRules(Loaded data, DungeonFile file)
    {
        foreach (GateDef gate in (file.Gates ?? new List<GateDef>()).Concat(file.SideGates ?? new List<GateDef>()))
        {
            if (gate.Shielded) gate.Damageable = false;
            if (data.HasType(gate.Type) || !SteambirdsShared.DungeonWalls.IsWall(gate.Type)) continue;
            data.Types[gate.Type] = new Enemies.EnemyType
            {
                Name = SteambirdsShared.DungeonWalls.LabelOf(gate.Type),
                Template = gate.Type,
                Behavior = "idle",
                Ai = "generic_idle",
                HealthMultiplier = data.HealthMultiplier
            };
            data.Extras[gate.Type] = new UnitExtras();
        }
    }

    // The Dig is whatever map has a drill. The game data names the units; what they did lived on the original server,
    // so a map that does not say otherwise gets that behavior here (towers, mines, missiles, the green circle). Its enemies
    // are placed like any dungeon's: they wait where the map puts them. A type that names "arrive" still flies in.
    private static void ApplyDigDefaults(Loaded data)
    {
        bool dig = false;
        foreach (Enemies.EnemyType type in data.Types.Values)
        {
            if (string.Equals(Enemies.TypeFlight(type), "drill", StringComparison.OrdinalIgnoreCase)) dig = true;
        }
        if (!dig) return;

        bool turrets = false;
        foreach (Enemies.EnemyType type in data.Types.Values)
        {
            string template = (type.Template ?? "").Trim();
            if (template == "escortturret" || template == "escortturretstrong") turrets = true;
        }
        if (turrets && !data.HasType("escortturretpillar"))
        {
            data.Types["escortturretpillar"] = new Enemies.EnemyType
            {
                Name = "Stone Tower",
                Template = "escortturretpillar",
                Behavior = "idle",
                Ai = "generic_idle",
                Invulnerable = true,
                Team = 2
            };
            data.Extras["escortturretpillar"] = new UnitExtras { ExcludeFromRoomClear = true };
        }

        foreach (KeyValuePair<string, Enemies.EnemyType> pair in data.Types)
        {
            Enemies.EnemyType type = pair.Value;
            string template = (type.Template ?? "").Trim();
            if ((template == "escortturret" || template == "escortturretstrong") && data.HasType("escortturretpillar"))
            {
                if (type.Stand.Length == 0) type.Stand = "escortturretpillar";
                if (type.Missile.Length == 0 && data.HasType("escortturretmissile")) type.Missile = "escortturretmissile";
            }
            else if (template == "escortbomb")
            {
                // A mine stays where it was placed. "blast" was the old reconstruction (it chased the drill).
                if (type.DrillThreat.Length == 0 || type.DrillThreat == "blast") type.DrillThreat = "planted";
                if (type.Arrive.Length > 0) type.ArriveSpeed = DigNumber(data, "drillMineRiseSpeed", "drillPopSpeed", 14f);
                type.Behavior = "idle";
                if (type.Ai.Length == 0 || type.Ai == "generic_charge") type.Ai = "generic_idle";
                float mineRadius = DigNumber(data, "drillMineExplosionDistance", "drillMineRadius", 1.5f);
                if (mineRadius > 0f) type.ContactRadius = mineRadius;
                // Nothing is drawn around a mine until the drill comes: then the game's double red ring, and the mine goes for it.
                if (type.DrillWarningEffect.Length == 0) type.DrillWarningEffect = "weakspot_stateful";
                if (type.DrillWarningDistance <= 0f) type.DrillWarningDistance = DigNumber(data, "drillMineRingDistance", "", 3.5f);
                if (type.DrillChaseDistance <= 0f) type.DrillChaseDistance = DigNumber(data, "drillMineChaseDistance", "", 3f);
                if (type.DrillChaseSpeed <= 0f) type.DrillChaseSpeed = DigNumber(data, "drillMineChaseSpeed", "", 3f);
                type.DrillFraction = DigNumber(data, "drillMineShareOfDrillHealth", "drillMineFraction", 0.05f);
            }
            else if (template == "escortturretmissile" || template == "escortgoliathmissile")
            {
                // Their gun deals nothing: fired all the time, it is the fire that trails behind the missile.
                type.DrawsHarmlessGuns = true;
            }
            else if (template == "escortevilorb")
            {
                // The Buried Guardian's lasers close the passage: under the dungeons' bullet limit they would blink.
                type.IgnoreBulletLimit = true;
            }
            else if (template == "escorthealdrone" || template == "escortmission")
            {
                if (type.VisualEffect.Length == 0) type.VisualEffect = "detectionZoneFriendly_1";
            }
        }

        if (data.Types.TryGetValue("escortturretmissile", out Enemies.EnemyType? speedBall))
        {
            float missileSpeed = TurretMissileSpeed(data);
            if (missileSpeed > 0f) speedBall.CruiseSpeed = missileSpeed;
        }
        float gap = DigNumber(data, "drillSecondsBetweenTurretMissiles", "drillSecondsBetweenTurretBalls",
            DigNumber(data, "drillMissileGap", "", 3.2f));
        float fly = DigNumber(data, "drillFlyInSpeed", "drillFlySpeed", 10f);
        foreach (Enemies.EnemyType type in data.Types.Values)
        {
            if (type.Missile.Length > 0 && gap > 0f) type.MissileGap = gap;
            if (type.Arrive.Length > 0 && fly > 0f && type.ArriveSpeed <= 0f) type.ArriveSpeed = fly;
        }

        if (data.Types.TryGetValue("escortturretpillar", out Enemies.EnemyType? pillar))
        {
            pillar.Invulnerable = true;
            pillar.Behavior = "idle";
            if (pillar.Ai.Length == 0) pillar.Ai = "generic_idle";
            if (data.Extras.TryGetValue("escortturretpillar", out UnitExtras? pillarExtras))
                pillarExtras.ExcludeFromRoomClear = true;
        }
        if (data.Types.TryGetValue("escortturretmissile", out Enemies.EnemyType? ball))
        {
            if (ball.DrillThreat.Length == 0) ball.DrillThreat = "blast";
            if (ball.DrillDamage <= 0f) ball.DrillDamage = 20f;
            ball.FirstShotDelay = 0f;
            ball.PassesWalls = true;
            ball.FreeRoam = true;
            if (ball.CruiseSpeed <= 0f) ball.CruiseSpeed = TurretMissileSpeed(data);
            if (data.Extras.TryGetValue("escortturretmissile", out UnitExtras? ballExtras))
                ballExtras.ExcludeFromRoomClear = true;
        }
    }

    // Maps written before may say "drillTurretBallSpeed" or "drillMissileSpeed".
    private static float TurretMissileSpeed(Loaded data) =>
        DigNumber(data, "drillTurretMissileSpeed", "drillTurretBallSpeed", DigNumber(data, "drillMissileSpeed", "", 1f));

    // "previous" is the key these maps used before the names were spelled out. A file that still has it keeps working.
    private static float DigNumber(Loaded data, string name, string previous, float fallback)
    {
        if (data.File.Values == null) return fallback;
        if (data.File.Values.TryGetValue(name, out float value) && value > 0f) return value;
        if (previous.Length > 0 && data.File.Values.TryGetValue(previous, out float older) && older > 0f) return older;
        return fallback;
    }

    // Every unit entry of an encounter (fixed units and waves).
    public static IEnumerable<PlacedUnits> AllUnits(EncounterDef enc)
    {
        foreach (PlacedUnits p in enc.Enemies ?? new List<PlacedUnits>()) yield return p;
        foreach (WaveDef w in enc.Waves ?? new List<WaveDef>())
        {
            foreach (PlacedUnits p in w.Groups ?? new List<PlacedUnits>()) yield return p;
        }
    }

    // Enemies gets each type with the map prefix. A file read again replaces the old types.
    private static void Register(Loaded data)
    {
        foreach (KeyValuePair<string, Enemies.EnemyType> pair in data.Types)
            Enemies.RegisterDefaultType(data.Key(pair.Key), pair.Value);
    }

    // ================================================================== conditions

    // "cleared:room", "death:type", "quest:id"; several joined with "+" (all must be true).
    public static bool Check(string condition, Func<string, bool> roomCleared, Func<string, bool> typeDead)
    {
        if (string.IsNullOrWhiteSpace(condition)) return false;
        foreach (string part in condition.Split('+'))
        {
            string p = part.Trim();
            int colon = p.IndexOf(':');
            if (colon < 0) return false;
            string kind = p.Substring(0, colon).Trim().ToLowerInvariant();
            string value = p.Substring(colon + 1).Trim();
            switch (kind)
            {
                case "cleared":
                    if (!roomCleared(value)) return false;
                    break;
                case "death":
                    if (!typeDead(value)) return false;
                    break;
                case "quest":
                    // Quests are not on the server yet: the gate opens when the dungeon starts.
                    break;
                default:
                    return false;
            }
        }
        return true;
    }
}
