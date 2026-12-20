using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using SteambirdsShared;
using UnityEngine;

// 1.35.0: an AI state can play an engine plume (darkSmoke, darkSmokeSlow) while it lasts. The game already hangs those
// particles on some units (particlePositions), including the Rhino, but their offset is under the ground (z -1.2), so the
// dash leaves no trail. The server sets a unit-flag bit the client does not paint (EngineTrails). This plays the same
// plume on the flight plane for that bit, on the unit that owns it and on any other unit a state asks it for, and takes
// it off when the bit goes away.
public static class DashTrail
{
    private static ManualLogSource log;
    private static bool warnedHolder;
    private static bool warnedManager;
    private static FieldInfo flagsField;
    private static AccessTools.FieldRef<Entity, uint> flagsRef;
    private static readonly List<Vector3> offsets = new List<Vector3>(4);
    private static readonly List<UnitScript> gone = new List<UnitScript>(8);
    private static readonly Dictionary<UnitScript, Running> running = new Dictionary<UnitScript, Running>();

    private sealed class Running
    {
        public string Name = "";
        public readonly List<ExplicitEmitter> Ours = new List<ExplicitEmitter>(4);
        public readonly List<ExplicitEmitter> Paused = new List<ExplicitEmitter>(4);
    }

    public static void Apply(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        flagsField = AccessTools.Field(typeof(Entity), "_flags");
        try
        {
            flagsRef = AccessTools.FieldRefAccess<Entity, uint>("_flags");
        }
        catch (Exception)
        {
            flagsRef = null;
        }
        MethodInfo update = AccessTools.Method(typeof(ExplicitParticleManager), "Update");
        if (update == null || flagsField == null)
        {
            logger.LogWarning("Engine trail off: ExplicitParticleManager.Update or the unit flags were not found.");
            return;
        }
        try
        {
            harmony.Patch(update, postfix: new HarmonyMethod(typeof(DashTrail), nameof(AfterParticles)));
            logger.LogInfo("Engine trail on (darkSmoke, darkSmokeSlow) while a state asks for it.");
        }
        catch (Exception e)
        {
            logger.LogWarning("Engine trail off: " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void AfterParticles()
    {
        GameClient client = GameClient.Instance;
        if (client == null || client.EntHand == null || client.EntHand._knownUnits == null) return;

        foreach (KeyValuePair<int, NetworkUnitRecord> pair in client.EntHand._knownUnits)
        {
            UnitScript unit = pair.Value.entity as UnitScript;
            if (unit == null) continue;
            string want = Wanted(unit);
            Running on;
            running.TryGetValue(unit, out on);
            if (want.Length == 0)
            {
                if (on != null) Stop(unit, on);
                continue;
            }
            if (on != null && on.Name == want) continue;
            if (on != null) Stop(unit, on);
            Start(unit, want);
        }

        gone.Clear();
        foreach (KeyValuePair<UnitScript, Running> pair in running)
        {
            if (pair.Key == null) gone.Add(pair.Key);
        }
        for (int i = 0; i < gone.Count; i++)
        {
            Running on;
            if (!running.TryGetValue(gone[i], out on)) continue;
            // The unit's own cleanup pools its emitters. They were switched off here, so switch them back
            // before dropping them: a pooled emitter is handed out again as it was left.
            for (int p = 0; p < on.Paused.Count; p++)
            {
                if (on.Paused[p] != null) on.Paused[p].enabled = true;
            }
            on.Paused.Clear();
            Release(on);
            running.Remove(gone[i]);
        }
    }

    // The plume the server is asking for, from the flag bits (EngineTrails). "" when neither bit is on.
    private static string Wanted(UnitScript unit)
    {
        uint flags;
        if (flagsRef != null) flags = flagsRef(unit);
        else
        {
            object value = flagsField.GetValue(unit);
            if (!(value is uint)) return "";
            flags = (uint)value;
        }
        if ((flags & EngineTrails.FlagDarkSmoke) != 0) return EngineTrails.DarkSmoke;
        if ((flags & EngineTrails.FlagDarkSmokeSlow) != 0) return EngineTrails.DarkSmokeSlow;
        return "";
    }

    private static void Start(UnitScript unit, string name)
    {
        AllParticlesHolder holderRoot = AllParticlesHolder.Instance;
        ExplicitParticleManager manager = ExplicitParticleManager.Instance;
        if (holderRoot == null || manager == null)
        {
            if (!warnedHolder)
            {
                warnedHolder = true;
                if (log != null) log.LogWarning("Engine trail: the particle pools are not ready yet.");
            }
            return;
        }
        ExplicitParticlesHolder holder = holderRoot.Get(name);
        if (holder == null || holder.Systems == null || holder.Systems.Count == 0)
        {
            if (!warnedManager)
            {
                warnedManager = true;
                if (log != null) log.LogWarning("Engine trail: the game has no plume named " + name + ".");
            }
            return;
        }
        Transform transform = unit.artParent != null ? unit.artParent : unit.transform;
        OffsetsOf(unit, name);
        var on = new Running { Name = name };
        PauseStock(unit, on, name);
        for (int i = 0; i < holder.Systems.Count; i++)
        {
            ParticleSystem system = holder.Systems[i];
            if (system == null) continue;
            for (int p = 0; p < offsets.Count; p++)
            {
                ExplicitEmitter emitter = holder.EmitBy == ExplicitEmissionType.Time
                    ? manager.GetSystemTime(system, transform)
                    : manager.GetSystemDistance(system, transform);
                emitter.offsetRelativeToTransform = offsets[p];
                emitter.useRotation = holder.doesUseRotation;
                emitter.enabled = true;
                manager.Add(emitter);
                on.Ours.Add(emitter);
            }
        }
        if (on.Ours.Count == 0)
        {
            ResumeStock(on);
            return;
        }
        running[unit] = on;
    }

    // The unit's own mounts of this plume, lifted onto the flight plane. A unit with none gets one point behind it,
    // which is where the Rhino's own mounts sit (y -1) once the buried z is dropped.
    private static void OffsetsOf(UnitScript unit, string name)
    {
        offsets.Clear();
        UnitConfig config = unit.unitConfig;
        if (config != null && config.particlePositions != null)
        {
            for (int i = 0; i < config.particlePositions.Length; i++)
            {
                ParticlePositionConfig position = config.particlePositions[i];
                if (position == null || !string.Equals(position.name, name, StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 pos = position.pos;
                pos.z = 0f;
                offsets.Add(pos);
            }
        }
        if (offsets.Count == 0) offsets.Add(new Vector3(0f, -1f, 0f));
    }

    // The game's own emitters of this unit stay out of the player while ours play, so a unit that already has the
    // plume (buried under the ground) does not also draw a second copy. They are not pooled here: the unit puts them
    // back when its art goes away, and a pooled emitter has no transform so it is not started again.
    private static void PauseStock(UnitScript unit, Running on, string name)
    {
        ExplicitParticleManager manager = ExplicitParticleManager.Instance;
        List<ExplicitEmitter> stock = unit.particleEmitters;
        UnitConfig config = unit.unitConfig;
        if (manager == null || stock == null || config == null || config.particlePositions == null) return;
        for (int i = 0; i < stock.Count; i++)
        {
            ExplicitEmitter emitter = stock[i];
            if (emitter == null || !emitter.enabled) continue;
            if (!StockIsTrail(config, emitter, name)) continue;
            emitter.enabled = false;
            manager.Remove(emitter);
            on.Paused.Add(emitter);
        }
    }

    // Only the unit's own mounts of this plume. Other emitters (damage rings, sparks) stay on.
    private static bool StockIsTrail(UnitConfig config, ExplicitEmitter emitter, string name)
    {
        Vector3 offset = emitter.offsetRelativeToTransform;
        for (int i = 0; i < config.particlePositions.Length; i++)
        {
            ParticlePositionConfig position = config.particlePositions[i];
            if (position == null || !string.Equals(position.name, name, StringComparison.OrdinalIgnoreCase)) continue;
            Vector3 pos = position.pos;
            float dx = offset.x - pos.x, dy = offset.y - pos.y, dz = offset.z - pos.z;
            if (dx * dx + dy * dy + dz * dz < 0.01f) return true;
        }
        return false;
    }

    private static void ResumeStock(Running on)
    {
        ExplicitParticleManager manager = ExplicitParticleManager.Instance;
        for (int i = 0; i < on.Paused.Count; i++)
        {
            ExplicitEmitter emitter = on.Paused[i];
            if (emitter == null || emitter.transform == null) continue;
            emitter.enabled = true;
            if (manager != null) manager.Add(emitter);
        }
        on.Paused.Clear();
    }

    private static void Stop(UnitScript unit, Running on)
    {
        Release(on);
        ResumeStock(on);
        running.Remove(unit);
    }

    private static void Release(Running on)
    {
        ExplicitParticleManager manager = ExplicitParticleManager.Instance;
        for (int i = 0; i < on.Ours.Count; i++)
        {
            if (manager == null || on.Ours[i] == null) continue;
            manager.Remove(on.Ours[i]);
            manager.PutInPool(on.Ours[i]);
        }
        on.Ours.Clear();
    }
}
