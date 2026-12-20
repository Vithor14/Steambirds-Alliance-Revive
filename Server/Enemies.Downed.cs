using SteambirdsAi;

// "downedState" and "blastKills" of an AI file, the two halves of Kai's Timed Bombs: shot down, the bomb does not die but follows the player
// for a few seconds, and when it then blows up next to the Hydrosphere it takes it along. The simulator does the same (AiSimUnit.GoDown,
// AiSim.Blast).
public static partial class Enemies
{
    // The health of the unit just ran out. True when its AI has a state for that (once): the unit goes there on its next tick and lives on.
    private static bool GoDown(Enemy enemy, double now)
    {
        AiRuntime? ai = enemy.Ai;
        if (ai == null || enemy.Downed || enemy.DiesAt >= 0 || enemy.Wreck || enemy.ShieldSuppressed || ai.Brain.Downed < 0) return false;
        enemy.Downed = true;
        enemy.Health = enemy.MaxHp * AiDeathGuns.HealthLeft;
        enemy.HealthChanged = true;
        ai.GoTo(ai.Brain.Downed);
        // The state's own shield starts with the next tick: until then the other bullets of the same moment must not finish the unit.
        if (ai.Brain.States[ai.Brain.Downed].Shield) enemy.ShieldUntil = now + 0.35;
        return true;
    }

    // The units the blasts of this tick destroy: each state that blew its unit up names one kind of unit and a radius, center to center.
    private static List<Enemy> BlastVictims(Instance inst, List<Enemy> exploded, double now, Action<string, string> log)
    {
        var victims = new List<Enemy>();
        foreach (Enemy bomb in exploded)
        {
            AiCompiledState? state = bomb.Ai?.State;
            if (state == null || !state.SelfDestruct || state.BlastKills.Length == 0) continue;
            int before = victims.Count;
            int downed = 0;
            foreach (Enemy other in inst.Enemies.Values)
            {
                if (other.Team != bomb.Team || other.DiesAt >= 0 || exploded.Contains(other) || victims.Contains(other)) continue;
                if (!other.SummonUnit.Equals(state.BlastKills, StringComparison.OrdinalIgnoreCase) &&
                    !other.Model.Name.Equals(state.BlastKills, StringComparison.OrdinalIgnoreCase)) continue;
                if (Distance(bomb.X, bomb.Y, other.X, other.Y) > state.BlastRadius) continue;
                // A unit with a downed state goes down instead of dying (Kai's spear missile and the bubbles of its upgraded
                // Hydrosphere); one already down is out of reach.
                if (other.Downed) continue;
                if (GoDown(other, now))
                {
                    downed++;
                    continue;
                }
                victims.Add(other);
                inst.SelfDestructed.Add(other.ShortId);
            }
            log("ENEMY", inst.Role + " " + Describe(bomb) + ": the blast " +
                (victims.Count > before ? "destroyed " + (victims.Count - before) + " x " : downed > 0 ? "downed " + downed + " x " : "reached no ") +
                state.BlastKills);
        }
        return victims;
    }
}
