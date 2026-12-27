using System.Globalization;
using Lidgren.Network;
using SteambirdsAi;

// A death wreck: the unit that died is removed as usual, and a still, invulnerable stand-in plays instant effects
// (ClientInstantEffect) until its time runs out, then it is destroyed so the client plays the explosion.
public static partial class Enemies
{
    private const float DefaultWreckSeconds = 6f;
    private const ushort MsgClientInstantEffect = 58535;

    private static readonly string[] DefaultDeathSequence =
    {
        "0 explosionBossInitial", "0 explosionBossDebris", "0 deathAnimation",
        "0.3 epicDeath1", "2.1 epicDeath2", "3.9 epicDeath4", "5.1 epicDeath3"
    };

    private static void LeaveWreck(Instance inst, Enemy dead, double now, Action<string, string> log)
    {
        string unit = (dead.Type.DeathUnit ?? "").Trim();
        if (unit.Length == 0) return;
        EnemyType? type = FindSummonType(dead, unit, out string key);
        if (type == null)
        {
            key = "wreck:" + unit;
            type = GetEnemyType(key);
            if (type == null)
            {
                type = new EnemyType { Name = unit, Template = unit, Behavior = "idle", Invulnerable = true, Ai = "" };
                RegisterDefaultType(key, type);
            }
        }
        // The wreck takes the place of the unit that died: a full instance does not eat the death.
        Enemy? wreck = CreateEnemy(inst, key, type, dead.X, dead.Y, false, now, log, companion: true);
        if (wreck == null) return;
        wreck.Rot = dead.Rot;
        wreck.Vel = 0f;
        wreck.Wreck = true;
        wreck.Invulnerable = true;
        wreck.Aggro = true;
        float seconds = dead.Type.DeathSeconds > 0f ? dead.Type.DeathSeconds : DefaultWreckSeconds;
        wreck.ExpiresAt = now + seconds;
        if (dead.Type.DeathState != 0) wreck.State = dead.Type.DeathState;
        string[] lines = dead.Type.DeathSequence != null && dead.Type.DeathSequence.Length > 0
            ? dead.Type.DeathSequence : DefaultDeathSequence;
        QueueEffects(wreck, lines, now);
        if (!string.IsNullOrWhiteSpace(dead.Type.DeathEffect)) QueueEffects(wreck, new[] { "0 " + dead.Type.DeathEffect.Trim() }, now);
        SendSpawns(inst, new List<Enemy> { wreck }, now);
    }

    // A unit that is already in the room (a dungeon *DEATH script, or /wreck) plays the sequence in place.
    public static void StartDeathSequence(NetConnection connection, int shortId, double now)
    {
        lock (Game.Lock)
        {
            if (!instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst)) return;
            if (!inst.Enemies.TryGetValue(shortId, out Enemy? enemy)) return;
            BecomeWreck(enemy, now);
        }
    }

    // A *DEATH stand-in already in the room: still, untouchable, the death effects, then gone so the client plays the explosion.
    private static void BecomeWreck(Enemy enemy, double now)
    {
        enemy.Wreck = true;
        enemy.Vel = 0f;
        enemy.Invulnerable = true;
        float seconds = enemy.Type.DeathSeconds > 0f ? enemy.Type.DeathSeconds : DefaultWreckSeconds;
        if (enemy.ExpiresAt <= 0) enemy.ExpiresAt = now + seconds;
        string[] lines = enemy.Type.DeathSequence != null && enemy.Type.DeathSequence.Length > 0
            ? enemy.Type.DeathSequence : DefaultDeathSequence;
        QueueEffects(enemy, lines, now);
    }

    // A death line that leaves a *DEATH unit: the wreck of the unit that died, not a fighter.
    private static bool IsDeathCopy(EnemyType type, string typeName)
    {
        if (typeName.EndsWith("DEATH", StringComparison.OrdinalIgnoreCase)) return true;
        if ((type.Template ?? "").EndsWith("DEATH", StringComparison.OrdinalIgnoreCase)) return true;
        return (type.Name ?? "").EndsWith("DEATH", StringComparison.OrdinalIgnoreCase);
    }

    // The type's deathUnit is already named by a death line of its AI: LeaveWreck would put a second wreck on the same spot.
    private static bool AiLeavesDeathUnit(Enemy enemy)
    {
        string unit = (enemy.Type.DeathUnit ?? "").Trim();
        if (unit.Length == 0 || enemy.Ai == null) return false;
        foreach (AiSummonEntry line in enemy.Ai.Brain.DeathSummons)
        {
            if (line.Unit.Equals(unit, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    // The living wreck of this template nearest to (x, y), within radius. 0 when there is none. The dungeon puts the death line on it.
    public static int NearestWreckOfTemplate(NetConnection connection, string template, float x, float y, float radius)
    {
        lock (Game.Lock)
        {
            if (!instances.TryGetValue(connection.RemoteUniqueIdentifier, out Instance? inst)) return 0;
            int best = 0;
            float bestDistance = radius * radius;
            foreach (Enemy enemy in inst.Enemies.Values)
            {
                if (!enemy.Wreck) continue;
                string name = enemy.Type.Template ?? "";
                if (name.Length == 0 || name.StartsWith("auto:", StringComparison.OrdinalIgnoreCase)) name = enemy.Type.Name ?? "";
                if (!name.Equals(template, StringComparison.OrdinalIgnoreCase) &&
                    !(enemy.Type.Name ?? "").Equals(template, StringComparison.OrdinalIgnoreCase) &&
                    !enemy.TypeKey.EndsWith("/" + template, StringComparison.OrdinalIgnoreCase))
                    continue;
                float dx = enemy.X - x, dy = enemy.Y - y;
                float distance = dx * dx + dy * dy;
                if (distance > bestDistance) continue;
                best = enemy.ShortId;
                bestDistance = distance;
            }
            return best;
        }
    }

    private static void QueueEffects(Enemy enemy, IEnumerable<string> lines, double now)
    {
        foreach (string line in lines)
        {
            string text = (line ?? "").Trim();
            if (text.Length == 0) continue;
            int space = text.IndexOf(' ');
            string effect = space < 0 ? text : text.Substring(space + 1).Trim();
            float delay = 0f;
            if (space > 0) float.TryParse(text.Substring(0, space), NumberStyles.Float, CultureInfo.InvariantCulture, out delay);
            if (effect.Length == 0 || effect.Equals("none", StringComparison.OrdinalIgnoreCase)) continue;
            (enemy.PendingEffects ??= new List<(double At, string Effect)>()).Add((now + Math.Max(0f, delay), effect));
        }
    }

    // (A loop and not a lambda inside SendDueEffects: a lambda that captures the unit makes the compiler allocate its closure for every unit.)
    private static bool KnownToAnyMember(Instance inst, Enemy enemy)
    {
        foreach (NetConnection member in inst.Members)
        {
            if (IsKnownTo(inst, member, enemy)) return true;
        }
        return false;
    }

    private static void SendDueEffects(Instance inst, double now)
    {
        foreach (Enemy enemy in inst.Enemies.Values)
        {
            if (enemy.PendingEffects == null || enemy.PendingEffects.Count == 0) continue;
            bool known = KnownToAnyMember(inst, enemy);
            for (int i = enemy.PendingEffects.Count - 1; i >= 0; i--)
            {
                (double at, string effect) = enemy.PendingEffects[i];
                if (at > now) continue;
                // Wait a moment for someone to be told about the unit (open world interest) before dropping the effect.
                if (!known && now - at < 1.0) continue;
                enemy.PendingEffects.RemoveAt(i);
                if (known) SendInstantEffect(inst, enemy, effect);
            }
        }
    }

    // right, front: where on the unit, in units from its center. The client reads the offset in the unit's own frame (Transform.TransformPoint
    // in PlayerHud.ShowInstantStep) and keeps the effect there while the unit flies and turns.
    private static void SendInstantEffect(Instance inst, Enemy enemy, string effect, float right = 0f, float front = 0f)
    {
        short id = MonoHash.StatefulEffectId(effect);
        NetOutgoingMessage m = inst.Server.CreateMessage();
        m.Write(MsgClientInstantEffect);
        m.WriteVariableInt32(enemy.ShortId);
        m.Write(id);
        m.WriteVariableInt32((int)MathF.Round(right * 20f));
        m.WriteVariableInt32((int)MathF.Round(front * 20f));
        WriteScaled(m, 0f, 20f);
        WriteScaled(m, 1f, 10f);
        Broadcast(inst, m);
    }

    private static void FireWreck(Instance inst, Enemy enemy, double now)
    {
        enemy.Aggro = true;
        Fire(inst, enemy, now);
    }

    private static void RemoveExpired(Instance inst, double now)
    {
        List<Enemy>? wrecks = null;
        List<Enemy>? gone = null;
        foreach (Enemy enemy in inst.Enemies.Values)
        {
            if (enemy.ExpiresAt <= 0 || now < enemy.ExpiresAt) continue;
            if (enemy.Wreck) (wrecks ??= new List<Enemy>()).Add(enemy);
            else if (enemy.AllyKind == 0) (gone ??= new List<Enemy>()).Add(enemy);
        }
        if (wrecks != null) Remove(inst, wrecks, ReasonDestroyedByDamage, ResultDamage, now);
        if (gone != null) Remove(inst, gone, ReasonVanished, ResultNone, now);
    }

    private static void WreckCommand(Instance inst, List<string> pieces, double now, Action<string, string> log)
    {
        if (pieces.Count < 2)
        {
            Reply(inst, "Use /wreck UNIT [seconds] [effect|none] [state]. Spawns a still wreck in front of you.");
            return;
        }
        string unit = pieces[1].Trim();
        float seconds = 20f;
        if (pieces.Count > 2) float.TryParse(pieces[2], NumberStyles.Float, CultureInfo.InvariantCulture, out seconds);
        seconds = Math.Clamp(seconds <= 0f ? 20f : seconds, 0.5f, 120f);
        string effect = pieces.Count > 3 ? pieces[3].Trim() : "";
        byte state = 0;
        if (pieces.Count > 4) state = ParseUnitState(pieces[4]);

        string key = "wreck:" + unit;
        EnemyType type = GetEnemyType(unit) ?? GetEnemyType(key) ?? new EnemyType { Name = unit, Template = unit, Behavior = "idle" };
        if (GetEnemyType(key) == null) RegisterDefaultType(key, type);
        float facing = MathF.Abs(inst.PlayerVX) + MathF.Abs(inst.PlayerVY) > 0.01f
            ? Heading(0f, 0f, inst.PlayerVX, inst.PlayerVY) : 0f;
        PositionNearPlayer(inst, facing, 12f, out float x, out float y);
        Enemy? wreck = CreateEnemy(inst, key, type, x, y, false, now, log);
        if (wreck == null)
        {
            Reply(inst, "Could not create a wreck of '" + unit + "'.");
            return;
        }
        wreck.Wreck = true;
        wreck.Invulnerable = true;
        wreck.Vel = 0f;
        wreck.Aggro = true;
        wreck.ExpiresAt = now + seconds;
        wreck.State = state;
        if (effect.Length > 0 && !effect.Equals("none", StringComparison.OrdinalIgnoreCase))
            QueueEffects(wreck, new[] { "0 " + effect }, now);
        else QueueEffects(wreck, DefaultDeathSequence, now);
        SendSpawns(inst, new List<Enemy> { wreck }, now);
        Reply(inst, "Wreck " + unit + " for " + seconds.ToString("0.#", CultureInfo.InvariantCulture) + "s.");
    }

    private static byte ParseUnitState(string text)
    {
        if (byte.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out byte n)) return n;
        for (int i = 0; i < CopperReader.StateNames.Length; i++)
        {
            if (string.Equals(CopperReader.StateNames[i], text, StringComparison.OrdinalIgnoreCase)) return (byte)i;
        }
        return 0;
    }
}
