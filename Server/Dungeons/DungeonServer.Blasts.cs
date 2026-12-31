using Lidgren.Network;

public static partial class DungeonServer
{
    // ================================================================== blasts of bombs ("chainReaction")

    // The Bomb Factory's barrels and bombs: when one unit with "chainReaction" goes off, every other unit with "chainReaction"
    // within its radius goes off a moment later (their own blasts set off the next ones, so a whole cluster of bombs fills the
    // room with fire if the player shoots the wrong one). With "walls" the blast also breaks the destroyable walls around it.
    private static void TriggerChainReaction(Session s, Tracked source, DungeonMapData.ChainReaction rule, double now,
        Action<string, string> log)
    {
        int set = 0;
        foreach (Tracked u in s.Units.Values.ToList())
        {
            if (u == source || u.Gone || u.Removed || u.ChainQueued) continue;
            if (s.Data!.ExtrasOf(u.Type).ChainReaction == null) continue;
            float dx = u.X - source.X;
            float dy = u.Y - source.Y;
            if (dx * dx + dy * dy > rule.Radius * rule.Radius) continue;
            u.ChainQueued = true;
            int id = u.Id;
            set++;
            Schedule(s, now + Math.Max(0.05f, rule.DelaySeconds), "chain reaction", time =>
            {
                if (s.Units.TryGetValue(id, out Tracked? target) && !target.Gone) Enemies.RemoveUnit(s.Connection, id, true, time);
            });
        }
        if (set > 0)
            log("DUNGEON", "[dungeon] chain reaction: " + source.Type + " set off " + set + " unit(s) within " + Maps.Num(rule.Radius) + " u");
        if (rule.Walls > 0f) BlastWalls(s, source, rule.Walls, now, log);
    }

    // Breaks the wall boxes within "radius" of the blast, center to center. Only walls the pilots can shoot down themselves:
    // a barricade ("damageable") or a gate a script unlocked, and a wall placed as a unit. Locked and shielded gates stay.
    // A broken box of a gate then opens it as a shot one does (UpdateGates: the whole gate, or box by box with "breakApart").
    private static void BlastWalls(Session s, Tracked source, float radius, double now, Action<string, string> log)
    {
        bool Near(float x, float y)
        {
            float dx = x - source.X;
            float dy = y - source.Y;
            return dx * dx + dy * dy <= radius * radius;
        }

        int broken = 0;
        foreach (GateState gate in s.Gates)
        {
            if (gate.Open || !(gate.Unlocked || (gate.Def.Damageable && !gate.Def.Shielded))) continue;
            foreach ((float x, float y, int id) in gate.Pieces)
                if (id != 0 && Near(x, y) && Enemies.RemoveUnit(s.Connection, id, true, now)) broken++;
        }
        foreach (Tracked u in s.Units.Values.ToList())
        {
            if (u == source || u.Gone || u.Removed || !Near(u.X, u.Y)) continue;
            Enemies.EnemyType? type = Enemies.GetEnemyType(s.Data!.Key(u.Type));
            if (type == null || type.Invulnerable || !SteambirdsShared.DungeonWalls.IsWall(s.Data.Template(u.Type))) continue;
            if (Enemies.RemoveUnit(s.Connection, u.Id, true, now)) broken++;
        }
        if (broken > 0)
            log("DUNGEON", "[dungeon] blast of " + source.Type + " broke " + broken + " wall box(es) within " + Maps.Num(radius) + " u");
    }
}
