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
        // A repair drone's shots are the heal. While they are healing it looks at the drill, so it holds its
        // distance and the gun aims at the ship. Before that (still waiting for a pilot) it looks at the pilots.
        if (enemy.ShotHealPerSecond > 0f && DrillOf(inst) is Enemy drill) return drill;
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

    // How far the mount of this index shoots (the gun's own range). 8 when the unit or the mount is missing: the repair
    // drone's aimed gun. The dungeon sits the drone inside this so the shots can land.
    public static float MountRange(NetConnection connection, int shortId, int index)
    {
        lock (Game.Lock)
        {
            if (!instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) ||
                !inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) return 8f;
            foreach (GunState gun in enemy.Guns)
                if (gun.Model.Index == index) return Math.Max(2f, GunRange(gun.Model));
            return 8f;
        }
    }

    // The dungeon turns a repair drone's shots into healing, and back off. perSecond is the health restored over a
    // second of shots that hit; healthPerPoint is what the drone spends of itself for each of those points.
    public static void SetShotHeal(NetConnection connection, int shortId, float perSecond, float healthPerPoint)
    {
        lock (Game.Lock)
        {
            if (!instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) ||
                !inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) return;
            enemy.ShotHealPerSecond = Math.Max(0f, perSecond);
            enemy.ShotHealCost = Math.Max(0f, healthPerPoint);
        }
    }

    // The drone is done: it flies straight to (x, y) and vanishes when it gets there (Enemies.Ai.cs). No explosion.
    public static void DepartToward(NetConnection connection, int shortId, float x, float y)
    {
        lock (Game.Lock)
        {
            if (!instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) ||
                !inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) return;
            enemy.Departing = true;
            enemy.DepartX = x;
            enemy.DepartY = y;
            enemy.ShotHealPerSecond = 0f;
            enemy.Asleep = false;
            enemy.Aggro = false;
        }
    }

    public static bool IsDeparting(NetConnection connection, int shortId)
    {
        lock (Game.Lock)
        {
            return instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) &&
                inst.Enemies.TryGetValue(shortId, out Enemy? enemy) && enemy.Departing;
        }
    }

    // True when the unit gave or received health at or after "since" (the repair bark, once the shots start landing).
    public static bool HealedSince(NetConnection connection, int shortId, double since)
    {
        lock (Game.Lock)
        {
            return instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst) &&
                inst.Enemies.TryGetValue(shortId, out Enemy? enemy) && enemy.LastHealedAt >= since;
        }
    }

    // One healing shot landed. The health per second is spread across the shots the gun is actually firing, so a slower
    // gun (the dungeon's bullet limit) still restores that much per second while the shots hit. Returns true when the
    // drone spent the last of its health and was destroyed.
    private static bool HealByShot(Instance inst, Enemy drone, Enemy target, float shotsPerSecond, double now, Action<string, string>? log)
    {
        if (shotsPerSecond <= 0.05f || drone.ShotHealPerSecond <= 0f || target.MaxHp <= 0f || target.Health >= target.MaxHp) return false;
        float give = Math.Min(drone.ShotHealPerSecond / shotsPerSecond, target.MaxHp - target.Health);
        float cost = drone.ShotHealCost;
        if (cost > 0f)
        {
            if (drone.Health <= 0f) return false;
            give = Math.Min(give, drone.Health / cost);
        }
        if (give <= 0.0001f) return false;
        target.Health = Math.Min(target.MaxHp, target.Health + give);
        target.HealthChanged = true;
        target.LastHealedAt = now;
        drone.LastHealedAt = now;
        if (cost <= 0f) return false;
        float spend = give * cost;
        if (spend < drone.Health - 0.0001f)
        {
            drone.Health -= spend;
            drone.HealthChanged = true;
            return false;
        }
        TakeDamage(inst.Connection, drone.ShortId, drone.Health, now, log ?? ((_, _) => { }));
        return true;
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
