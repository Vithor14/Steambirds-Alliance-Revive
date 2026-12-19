using System;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using SteambirdsShared;
using UnityEngine;

// 1.42.0: the sparks of the visual effect grindSparks come out of the engine of the unit that wears it (Kai's spear missile).
// The game's prefab sits at z -12.16 from the unit, far off the flight plane, so on a unit in flight the sparks are not drawn
// on it. The game sets that place each time the effect starts and takes the effect away itself, so only the place changes here.
public static class EngineSparks
{
    private const string Prefab = "grindSparks";
    private static FieldInfo loopField;

    public static void Apply(Harmony harmony, ManualLogSource logger)
    {
        MethodInfo started = AccessTools.Method(typeof(UnitScript), "OnStatefulEffectStarted");
        loopField = AccessTools.Field(typeof(StatefulEffectInstance), "loopInstance");
        if (started == null || loopField == null)
        {
            logger.LogWarning("Engine sparks off: UnitScript.OnStatefulEffectStarted or the effect's instance was not found.");
            return;
        }
        try
        {
            harmony.Patch(started, postfix: new HarmonyMethod(typeof(EngineSparks), nameof(AfterStart)));
            logger.LogInfo("Engine sparks on (grindSparks at the unit's engine).");
        }
        catch (Exception e)
        {
            logger.LogWarning("Engine sparks off: " + e.GetType().Name + " " + e.Message);
        }
    }

    private static void AfterStart(UnitScript __instance, ref StatefulEffectInstance es)
    {
        if (es.config == null || es.config.loopPrefab != Prefab) return;
        var sparks = loopField.GetValue(es) as Transform;
        if (sparks != null) sparks.localPosition = EngineOf(__instance);
    }

    // The unit's first engine mount, on the flight plane; its center when it has none.
    private static Vector3 EngineOf(UnitScript unit)
    {
        UnitConfig config = unit.unitConfig;
        if (config != null && config.particlePositions != null)
        {
            for (int i = 0; i < config.particlePositions.Length; i++)
            {
                ParticlePositionConfig position = config.particlePositions[i];
                if (position == null || EngineTrails.FlagOf(position.name) == 0) continue;
                return new Vector3(position.pos.x, position.pos.y, 0f);
            }
        }
        return Vector3.zero;
    }
}
