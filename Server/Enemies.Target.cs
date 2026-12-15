using Lidgren.Network;

// A unit type with "attacks" goes for that unit of the map instead of the pilots (docs/map-format.md). While that unit is alive,
// it is "the player" for everything this unit does: its AI's conditions and moves, aiming, ramming, blowing up. The client's
// bullets of an enemy cannot hurt an ally, so the server applies the damage: "targetDamage" (points) or "targetDamageShare"
// (share of the target's maximum health) for each blast on it and each shot fired at it.
public static partial class Enemies
{
    // How far past its blast radius a unit still counts as having blown up on its target.
    private const float TargetBlastMargin = 0.6f;

    // What an instance knows of the pilot it looks at, kept while a unit looks at its target instead.
    private readonly record struct Looking(bool Has, bool Alive, int ShortId, float X, float Y, float VX, float VY);

    // The nearest living unit of the type this one attacks, or null (then it looks at the pilots, as any unit).
    private static Enemy? TargetOf(Instance inst, Enemy enemy)
    {
        string wanted = enemy.Type.Attacks;
        if (wanted.Length == 0) return null;
        Enemy? best = null;
        float bestDistance = float.MaxValue;
        foreach (Enemy other in inst.Enemies.Values)
        {
            if (ReferenceEquals(other, enemy) || other.Health <= 0f || other.Wreck || !IsOfType(other, wanted)) continue;
            float distance = Distance(enemy.X, enemy.Y, other.X, other.Y);
            if (distance >= bestDistance) continue;
            bestDistance = distance;
            best = other;
        }
        return best;
    }

    // A type key is "<map>/<type>", with "~<ai>" when a summon gave the unit another AI.
    private static bool IsOfType(Enemy enemy, string type)
    {
        ReadOnlySpan<char> key = enemy.TypeKey;
        key = key.Slice(key.LastIndexOf('/') + 1);
        int ai = key.IndexOf('~');
        if (ai >= 0) key = key.Slice(0, ai);
        return key.Equals(type, StringComparison.OrdinalIgnoreCase);
    }

    private static Looking LookAt(Instance inst, Enemy target)
    {
        var saved = new Looking(inst.HasPlayer, inst.PlayerAlive, inst.PlayerShortId, inst.PlayerX, inst.PlayerY, inst.PlayerVX, inst.PlayerVY);
        inst.HasPlayer = true;
        inst.PlayerAlive = true;
        inst.PlayerShortId = 0;   // homing bullets seek a plane: there is none to seek
        inst.PlayerX = target.X;
        inst.PlayerY = target.Y;
        inst.PlayerVX = MathF.Sin(target.Rot * Rad) * target.Vel;
        inst.PlayerVY = MathF.Cos(target.Rot * Rad) * target.Vel;
        return saved;
    }

    private static void LookBack(Instance inst, Looking saved)
    {
        inst.HasPlayer = saved.Has;
        inst.PlayerAlive = saved.Alive;
        inst.PlayerShortId = saved.ShortId;
        inst.PlayerX = saved.X;
        inst.PlayerY = saved.Y;
        inst.PlayerVX = saved.VX;
        inst.PlayerVY = saved.VY;
    }

    // The unit blew up: it hurts its target when the target was inside the blast.
    private static void BlastTarget(Instance inst, Enemy enemy, Enemy target, double now, Action<string, string> log)
    {
        float radius = enemy.Ai != null && !enemy.Ai.Out.UseBuiltin && enemy.Ai.Out.ExplodeRadius > 0f
            ? enemy.Ai.Out.ExplodeRadius : enemy.Type.ContactRadius;
        if (Distance(enemy.X, enemy.Y, target.X, target.Y) > Math.Max(1f, radius) + TargetBlastMargin) return;
        float damage = HurtTarget(inst, enemy, target, now, log);
        if (damage > 0f) log("ENEMY", inst.Role + " " + Describe(enemy) + " blew up on " + Describe(target) + " for " + Num(damage));
    }

    // One blast or shot on the target. Returns the points taken (0 = the type does no damage to it).
    private static float HurtTarget(Instance inst, Enemy attacker, Enemy target, double now, Action<string, string> log)
    {
        float damage = attacker.Type.TargetDamage;
        if (attacker.Type.TargetDamageShare > 0f && target.MaxHp > 0f) damage = target.MaxHp * attacker.Type.TargetDamageShare;
        if (damage <= 0f) return 0f;
        TakeDamage(inst.Connection, target.ShortId, damage, now, log);
        foreach (NetConnection member in inst.Members.ToList())
            ScreenEffects.ShowDamage(inst.Server, member, target.X, target.Y, attacker.Rot + 180f);
        return damage;
    }

    // This unit's own bullet limit (a position of a map): bullets per second, -1 = none.
    public static void SetUnitBulletLimit(NetConnection connection, int shortId, float limit)
    {
        lock (Game.Lock)
        {
            if (instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) &&
                inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) enemy.BulletLimit = limit;
        }
    }

    // The bullet limit of the map an instance runs ("values.maxBulletsPerSecond"; 0 = no limit, null = the host's setting).
    public static void SetBulletLimit(NetServer server, NetConnection connection, string role, float? limit, double now)
    {
        lock (Game.Lock) GetInstance(server, connection, role, now).BulletLimit = limit;
    }

    // The unit healed another one (a repair drone): what "recentlyHealed" of its AI looks at.
    public static void MarkHealing(NetConnection connection, int shortId, double now)
    {
        lock (Game.Lock)
        {
            if (instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) &&
                inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) enemy.LastHealedAt = now;
        }
    }
}
