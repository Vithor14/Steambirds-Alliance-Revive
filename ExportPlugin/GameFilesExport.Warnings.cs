using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using PathologicalGames;
using UnityEngine;

// Export mode, part 3b (1.47.0): one picture of every short effect of the client ("instantEffects": dangerCircle_2,
// dangerRect_1, explosionSmallMuted...). The Enemy AI editor's Warning effect and Repeated effect pickers show them
// next to the names, and the simulator draws them on the unit, the same way the looping visual effects already work.
//
// An instant effect is a sequence of steps (InstantEffectConfig.steps). Each step with a prefab spawns that prefab from
// the "PFX" pool on the unit (PlayerHud.ShowInstantStep). A step with only a sound or an animation has nothing to draw
// and is skipped. The picture is taken the same way as a looping effect: the prefabs are spawned on a unit facing up
// the map, their particle systems are simulated, and the frame with the most light is kept. "half" is how far the
// picture reaches from the unit; "life" is how long the simulator keeps it; "turns" is whether it turns with the unit.
public partial class GameFilesExport
{
    // Moments (seconds after the effect starts) the effect is drawn at. Short warnings last about a second; a death
    // sequence runs longer, so a later moment is kept as well.
    private static readonly float[] WarningMoments = { 0.25f, 0.5f, 0.8f, 1.2f, 2f };

    private const float WarningMaxHalf = 40f;
    private const float WarningMinLife = 0.4f;
    private const float WarningMaxLife = 8f;

    private sealed class WarningPicture
    {
        public float Half;
        public float Life;
        public bool Turns;
    }

    private readonly SortedDictionary<string, WarningPicture> warningHalves = new SortedDictionary<string, WarningPicture>(StringComparer.Ordinal);
    private int warningTotal;

    private IEnumerator ExportWarnings()
    {
        List<InstantEffectConfig> effects = WarningList();
        warningTotal = 0;
        foreach (InstantEffectConfig effect in effects)
        {
            if (HasPrefab(effect))
                warningTotal++;
        }
        if (warningTotal == 0)
        {
            AddProblem("the game has no instantEffects with a prefab: no warning pictures");
            yield break;
        }

        float giveUp = Time.realtimeSinceStartup + PfxPoolWaitSeconds;
        SpawnPool pfx = FindPool("PFX");
        while (pfx == null && Time.realtimeSinceStartup < giveUp)
        {
            yield return null;
            pfx = FindPool("PFX");
        }
        if (pfx == null)
        {
            AddProblem("the PFX pool does not exist: no warning pictures");
            yield break;
        }

        Directory.CreateDirectory(Path.Combine(outputFolder, "warnings"));
        int drawn = 0;
        for (int i = 0; i < effects.Count; i++)
        {
            if (!HasPrefab(effects[i]))
                continue;
            ExportWarning(effects[i], pfx);
            drawn++;
            Progress(4, "warning effects", drawn, warningTotal, 74, 80);
            yield return null;
        }
        Info("Export mode: " + warningHalves.Count + " of " + warningTotal + " warning effects drawn.");
    }

    private void ExportWarning(InstantEffectConfig effect, SpawnPool pfx)
    {
        string key = effect.name.ToLowerInvariant();
        if (warningHalves.ContainsKey(key))
            return;

        var spawned = new List<SpawnedWarning>();
        try
        {
            // Pass 1: the whole effect in a wide frame, to find how far it reaches from the unit.
            float reach = 0f;
            float life = WarningMinLife;
            bool turns = true;
            foreach (float moment in WarningMoments)
            {
                ClearSpawned(spawned, pfx);
                SpawnWarning(effect, pfx, moment, spawned, ref life, ref turns);
                if (spawned.Count == 0)
                    continue;
                Vector3 pivot = renderRoot.position;
                Color32[] wide = CaptureEffect(pivot, WarningMaxHalf);
                reach = Mathf.Max(reach, ReachOf(wide, WarningMaxHalf));
            }
            if (reach <= 0f)
            {
                AddProblem("warning " + effect.name + ": nothing to draw");
                return;
            }

            // Pass 2: a tight frame; keep the moment with the most light.
            float half = Mathf.Clamp(Mathf.Ceil(reach * 1.1f * 100f) / 100f, 0.5f, WarningMaxHalf);
            Color32[] best = null;
            long bestInk = -1;
            foreach (float moment in WarningMoments)
            {
                ClearSpawned(spawned, pfx);
                SpawnWarning(effect, pfx, moment, spawned, ref life, ref turns);
                if (spawned.Count == 0)
                    continue;
                Color32[] picture = CaptureEffect(renderRoot.position, half);
                long ink = InkOf(picture);
                if (ink > bestInk)
                {
                    bestInk = ink;
                    best = picture;
                }
            }
            if (best == null || bestInk <= 0)
            {
                AddProblem("warning " + effect.name + ": the picture is empty");
                return;
            }

            pictureTexture.SetPixels32(best);
            File.WriteAllBytes(Path.Combine(Path.Combine(outputFolder, "warnings"), FileName(key)), pictureTexture.EncodeToPNG());
            WarningPicture stored = new WarningPicture();
            stored.Half = half;
            stored.Life = Mathf.Clamp(life, WarningMinLife, WarningMaxLife);
            stored.Turns = turns;
            warningHalves[key] = stored;
        }
        catch (Exception e)
        {
            AddProblem("warning " + effect.name + ": " + e.GetType().Name + " " + e.Message);
        }
        finally
        {
            ClearSpawned(spawned, pfx);
        }
    }

    private sealed class SpawnedWarning
    {
        public Transform Instance;
        public Dictionary<GameObject, int> Layers;
        public ParticleSystem[] Systems;
    }

    // Spawns every step that has started by "moment", placed as the game places it on a unit facing up the map.
    private void SpawnWarning(InstantEffectConfig effect, SpawnPool pfx, float moment, List<SpawnedWarning> spawned, ref float life, ref bool turns)
    {
        if (effect.steps == null)
            return;
        Quaternion unitRot = Utils.QuaternionFromRotation(0f);
        foreach (InstantEffectStep step in effect.steps)
        {
            if (step == null || step.time > moment + 0.001f)
                continue;
            if (string.IsNullOrEmpty(step.prefab))
                continue;
            if (!pfx.prefabs.ContainsKey(step.prefab))
            {
                AddProblem("warning " + effect.name + ": the prefab " + step.prefab + " is not in the PFX pool");
                continue;
            }

            Transform prefab = pfx.prefabs[step.prefab];
            Transform instance = pfx.Spawn(prefab, renderRoot);
            Vector3 offset = step.offset != null ? step.offset.pos : Vector3.zero;
            float extra = step.offset != null ? step.offset.addRotation : 0f;
            instance.localPosition = offset;
            instance.localRotation = step.doesRotateWithUnit ? unitRot * Utils.QuaternionFromRotation(extra) : prefab.localRotation;
            float scale = step.scale > 0f ? step.scale : 1f;
            instance.localScale = prefab.localScale * scale;
            if (!step.doesRotateWithUnit)
                turns = false;

            FollowScript follow = instance.GetComponent<FollowScript>();
            if (follow != null)
                follow.enabled = false;

            var layers = new Dictionary<GameObject, int>();
            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                if (child == null || layers.ContainsKey(child.gameObject))
                    continue;
                layers[child.gameObject] = child.gameObject.layer;
                child.gameObject.layer = ExportLayer;
            }

            ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem system in systems)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.useAutoRandomSeed = false;
                system.randomSeed = 20201219u;
                float piece = system.main.duration + system.main.startLifetime.constantMax;
                if (piece > life)
                    life = piece;
            }
            float shown = moment - step.time;
            if (shown < 0.05f)
                shown = 0.05f;
            SimulateEffect(systems, shown);
            if (step.time + life > life)
                life = Mathf.Max(life, step.time + WarningMinLife);

            SpawnedWarning one = new SpawnedWarning();
            one.Instance = instance;
            one.Layers = layers;
            one.Systems = systems;
            spawned.Add(one);
        }
        float last = 0f;
        foreach (InstantEffectStep step in effect.steps)
        {
            if (step != null && step.time > last)
                last = step.time;
        }
        if (last + WarningMinLife > life)
            life = last + WarningMinLife;
    }

    private static void ClearSpawned(List<SpawnedWarning> spawned, SpawnPool pfx)
    {
        foreach (SpawnedWarning one in spawned)
        {
            if (one.Systems != null)
            {
                foreach (ParticleSystem system in one.Systems)
                {
                    try { if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); } catch { }
                }
            }
            if (one.Layers != null)
            {
                foreach (KeyValuePair<GameObject, int> pair in one.Layers)
                {
                    if (pair.Key != null)
                        pair.Key.layer = pair.Value;
                }
            }
            if (one.Instance != null)
            {
                try { pfx.Despawn(one.Instance); } catch { }
            }
        }
        spawned.Clear();
    }

    private static bool HasPrefab(InstantEffectConfig effect)
    {
        if (effect == null || effect.steps == null)
            return false;
        foreach (InstantEffectStep step in effect.steps)
        {
            if (step != null && !string.IsNullOrEmpty(step.prefab))
                return true;
        }
        return false;
    }

    private static List<InstantEffectConfig> WarningList()
    {
        var list = new List<InstantEffectConfig>();
        try
        {
            SBConfig config = SBConfig.Instance;
            if (config != null && config.instantEffects != null && config.instantEffects.byName != null)
            {
                foreach (KeyValuePair<string, InstantEffectConfig> pair in config.instantEffects.byName)
                {
                    if (pair.Value == null)
                        continue;
                    if (string.IsNullOrEmpty(pair.Value.name))
                        pair.Value.name = pair.Key;
                    list.Add(pair.Value);
                }
            }
        }
        catch (Exception e)
        {
            Warn("could not read the warning effects: " + e.GetType().Name + " " + e.Message);
        }
        list.Sort(delegate(InstantEffectConfig a, InstantEffectConfig b)
        {
            return string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        });
        return list;
    }

    private void AppendWarningSection(System.Text.StringBuilder json)
    {
        json.Append(" \"warnings\": {");
        bool first = true;
        foreach (KeyValuePair<string, WarningPicture> pair in warningHalves)
        {
            json.Append(first ? "\n" : ",\n");
            first = false;
            json.Append("  \"").Append(JsonEscape(pair.Key)).Append("\": {\"half\": ")
                .Append(pair.Value.Half.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture))
                .Append(", \"life\": ")
                .Append(pair.Value.Life.ToString("0.0#", System.Globalization.CultureInfo.InvariantCulture))
                .Append(", \"turns\": ")
                .Append(pair.Value.Turns ? "true" : "false")
                .Append('}');
        }
        json.Append(first ? "}" : "\n }");
    }
}
