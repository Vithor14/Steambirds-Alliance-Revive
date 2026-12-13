using Lidgren.Network;
using SteambirdsShared;

// Open world: dungeon carriers dropped by the enemies the players shoot down (world.json carriers.mode "kills" or "both", and
// carrierDrops). The tier of the biome where the enemy fell picks the dungeon: an open dungeon of dungeons.json whose tier is at
// most tierRange away, the closer the likelier, never one that already has a carrier in the world. A pilot who has not finished
// the tutorial missions 2 to 5 also rolls, with a boosted chance, for the dungeons of the missions they miss.
//
// Reconstruction: the original server's rule for where dungeons came from is not in the client.
public static partial class WorldServer
{
    // Two drops keep this far apart.
    private const float DropSpacing = 25f;

    // An enemy of the world was destroyed by this player (Enemies.TakeDamage, once per enemy).
    public static void EnemyKilled(NetConnection killer, float x, float y, bool boss, bool wall, bool summoned, double now,
        Action<string, string> log)
    {
        lock (Game.Lock)
        {
            Session? s = session;
            if (s?.Map == null || wall || !s.Members.Contains(killer)) return;
            WorldSettings world = WorldSettingsFile.Current;
            if (!world.Carriers.Enabled || !CarrierDropRules.UsesKills(world.Carriers.Mode)) return;
            WorldSettings.CarrierDropSettings drops = world.CarrierDrops;
            if (summoned && !drops.CountSummoned) return;
            if (now < s.NextDropAt || s.Carriers.Values.Count(c => c.Dropped) >= drops.MaxAtOnce) return;

            // Both dice first: most kills give nothing, and they look nothing up.
            float chance = boss ? drops.BossChance : drops.Chance;
            bool tutorialRoll = random.NextDouble() * 100.0 < Math.Min(100f, chance * drops.TutorialBoost);
            bool normalRoll = random.NextDouble() * 100.0 < chance;
            if (!tutorialRoll && !normalRoll) return;

            // The biome where it fell; over water or a canyon, the nearest land.
            WorldData.Region? region = s.Map.RegionOfPoint(x, y);
            if (region == null && FindOpenNear(s.Map, x, y, 6f, 90f, out float landX, out float landY)) region = s.Map.RegionOfPoint(landX, landY);
            if (region == null) return;

            DungeonCatalog.Entry? entry = null;
            if (tutorialRoll) entry = PickDrop(s, MissingTutorialDungeons(killer), region.Tier, drops);
            if (entry == null && normalRoll) entry = PickDrop(s, DungeonCatalog.All(), region.Tier, drops);
            if (entry == null) return;

            float cx, cy;
            if (drops.NearEnemy)
            {
                if (!FindDropPlace(s, x, y, drops.Distance, out cx, out cy)) return;
            }
            else if (!FindCarrierPlace(s, world.Carriers, out cx, out cy))
            {
                return;
            }

            s.NextDropAt = now + drops.CooldownSeconds;
            Carrier carrier = PlaceCarrier(s, entry, cx, cy, drops.LifetimeSeconds, now);
            carrier.Dropped = true;
            log("WORLD", "[world] " + PlayerSessions.NameOf(killer) + " shot down an enemy in " + region.ZoneName + " (tier " + region.Tier +
                "): carrier of " + entry.Label + " (" + carrier.Id + ") at (" + cx.ToString("0") + ", " + cy.ToString("0") + "), for " +
                drops.LifetimeSeconds.ToString("0") + " s");
            if (!drops.Announce) return;
            var from = Players(s).Where(p => p.Connection == killer).ToList();
            Chat(s, PlayerSessions.NameOf(killer) + " shot down an enemy and a dungeon carrier appeared: " + entry.Label + ". " +
                    Direction(cx, cy, from));
        }
    }

    // The dungeons of the tutorial missions this pilot has not finished.
    private static List<DungeonCatalog.Entry> MissingTutorialDungeons(NetConnection connection)
    {
        using Accounts.Scope scope = Accounts.UseFor(connection);
        int done = Accounts.Read(d => d.Quests.Campaign);
        var list = new List<DungeonCatalog.Entry>();
        foreach (TutorialCampaign.Step step in TutorialCampaign.Steps)
        {
            if (step.InWorld || step.Number <= done) continue;
            DungeonCatalog.Entry? entry = DungeonCatalog.Find(step.Dungeon);
            if (entry != null) list.Add(entry);
        }
        return list;
    }

    // One of the dungeons that are open, on for drops, without a carrier and of a tier like the biome's (null: none).
    private static DungeonCatalog.Entry? PickDrop(Session s, IReadOnlyList<DungeonCatalog.Entry> dungeons, int biomeTier,
        WorldSettings.CarrierDropSettings drops)
    {
        DateTime clock = DateTime.Now;
        var choices = new List<(DungeonCatalog.Entry Entry, int Weight)>();
        foreach (DungeonCatalog.Entry d in dungeons)
        {
            drops.Dungeons.TryGetValue(d.Type, out WorldSettings.DungeonDrop? own);
            if (own != null && !own.Enabled) continue;
            if (!d.IsOpen(clock, out _) || HasCarrier(s, d.Type)) continue;
            int weight = CarrierDropRules.Weight(biomeTier, own?.Tier ?? GameTier(d.Type), drops.TierRange);
            if (weight > 0) choices.Add((d, weight));
        }
        if (choices.Count == 0) return null;

        int roll = random.Next(choices.Sum(c => c.Weight));
        foreach ((DungeonCatalog.Entry entry, int weight) in choices)
        {
            roll -= weight;
            if (roll < 0) return entry;
        }
        return null;
    }

    // The tier the game shows on the carrier of a dungeon.
    private static int GameTier(string dungeonType) =>
        ConfigBinary.Get(CarrierDropRules.DungeonTextsFile)[dungeonType]["tier"].AsInt(0);

    // Open land about "distance" units from where the enemy fell (not on it: a carrier under the plane would swallow it), out of
    // the boss arenas. Looks farther out when there is none.
    private static bool FindDropPlace(Session s, float x, float y, float distance, out float foundX, out float foundY)
    {
        WorldMap map = s.Map!;
        for (int attempt = 0; attempt < 240; attempt++)
        {
            float reach = distance + attempt / 40 * 25f;          // 40 tries at each ring, then 25 units farther
            double angle = random.NextDouble() * Math.PI * 2.0;
            float away = reach * (0.8f + (float)random.NextDouble() * 0.4f);
            float tx = x + (float)Math.Sin(angle) * away;
            float ty = y + (float)Math.Cos(angle) * away;
            if (!map.IsOpenLand(tx, ty, 14f)) continue;
            if (WorldArenas.At(map, tx, ty, 14f) != null) continue;
            if (s.Carriers.Values.Any(c => (c.X - tx) * (c.X - tx) + (c.Y - ty) * (c.Y - ty) < DropSpacing * DropSpacing)) continue;
            foundX = tx;
            foundY = ty;
            return true;
        }
        foundX = 0f;
        foundY = 0f;
        return false;
    }
}
