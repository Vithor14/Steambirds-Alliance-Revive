using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using PathologicalGames;
using UnityEngine;

// Export mode, part 6 (1.48.0): pictures of the loot as it lies on the ground, into <output>\items\<art>.png. The video
// screens of Release Tools and the Video Analyser put them on a sheet of things that are not enemies, because an AI reading
// a video takes the small glowing icons for small planes.
//
// A loot bag (LootBagScript) shows the icon of its item: the prefab of the "Items" pool named by ItemConfig.icon, with its
// particle systems on. Most icons are one drawing in ten or so colours, one for each tier, so only one of each family is
// drawn (the middle one), and a few of the trails and keys, which come in many colours. Drawn like the quick chats
// (GameFilesExport.Emotes.cs): the moment with the most ink.
public partial class GameFilesExport
{
    private static readonly float[] ItemMoments = { 0.3f, 0.8f, 1.5f };
    private const float ItemMaxHalf = 8f;

    private int itemDrawn;
    private int itemTotal;

    private IEnumerator ExportItems()
    {
        List<string> arts = ItemArtList();
        itemTotal = arts.Count;
        if (arts.Count == 0)
        {
            AddProblem("the game has no item icon: no loot pictures");
            yield break;
        }

        SpawnPool items = FindPool("Items");
        float giveUp = Time.realtimeSinceStartup + PfxPoolWaitSeconds;
        while (items == null && Time.realtimeSinceStartup < giveUp)
        {
            yield return null;
            items = FindPool("Items");
        }
        if (items == null)
        {
            AddProblem("the Items pool does not exist: no loot pictures");
            yield break;
        }

        Directory.CreateDirectory(Path.Combine(outputFolder, "items"));
        for (int i = 0; i < arts.Count; i++)
        {
            ExportItem(arts[i], items);
            Progress(7, "loot icons", i + 1, arts.Count, 97, 99);
            if ((i + 1) % ItemsPerFrame == 0)
                yield return null;
        }
        Info("Export mode: " + itemDrawn + " of " + itemTotal + " loot icons drawn.");
    }

    private void ExportItem(string art, SpawnPool items)
    {
        if (!items.prefabs.ContainsKey(art))
        {
            AddProblem("loot icon " + art + ": not in the Items pool");
            return;
        }

        Transform prefab = items.prefabs[art];
        Transform instance = null;
        var layers = new Dictionary<GameObject, int>();
        ParticleSystem[] systems = new ParticleSystem[0];
        Animator[] animators = new Animator[0];
        Animation[] animations = new Animation[0];
        try
        {
            instance = items.Spawn(prefab, renderRoot);
            instance.localPosition = Vector3.zero;
            instance.localRotation = Quaternion.identity;
            instance.localScale = prefab.localScale;

            foreach (Transform child in instance.GetComponentsInChildren<Transform>(true))
            {
                if (child == null || layers.ContainsKey(child.gameObject))
                    continue;
                layers[child.gameObject] = child.gameObject.layer;
                child.gameObject.layer = ExportLayer;
            }

            systems = instance.GetComponentsInChildren<ParticleSystem>(true);
            foreach (ParticleSystem system in systems)
            {
                system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                system.useAutoRandomSeed = false;
                system.randomSeed = 20201219u;
            }
            animators = instance.GetComponentsInChildren<Animator>(true);
            animations = instance.GetComponentsInChildren<Animation>(true);

            Vector3 pivot = renderRoot.position;

            float reach = 0f;
            foreach (float moment in ItemMoments)
            {
                PlayEmote(systems, animators, animations, moment);
                reach = Mathf.Max(reach, ReachOf(CaptureEffect(pivot, ItemMaxHalf), ItemMaxHalf));
            }
            if (reach <= 0f)
            {
                AddProblem("loot icon " + art + ": nothing to draw");
                return;
            }

            float half = Mathf.Clamp(Mathf.Ceil(reach * 1.1f * 100f) / 100f, 0.3f, ItemMaxHalf);
            Color32[] best = null;
            long bestInk = -1;
            foreach (float moment in ItemMoments)
            {
                PlayEmote(systems, animators, animations, moment);
                Color32[] picture = CaptureEffect(pivot, half);
                long ink = InkOf(picture);
                if (ink > bestInk)
                {
                    bestInk = ink;
                    best = picture;
                }
            }
            if (best == null || bestInk <= 0)
            {
                AddProblem("loot icon " + art + ": the picture is empty");
                return;
            }

            pictureTexture.SetPixels32(best);
            File.WriteAllBytes(Path.Combine(Path.Combine(outputFolder, "items"), FileName(art)), pictureTexture.EncodeToPNG());
            itemDrawn++;
        }
        catch (Exception e)
        {
            AddProblem("loot icon " + art + ": " + e.GetType().Name + " " + e.Message);
        }
        finally
        {
            foreach (ParticleSystem system in systems)
            {
                try { if (system != null) system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); } catch { }
            }
            foreach (KeyValuePair<GameObject, int> pair in layers)
            {
                if (pair.Key != null)
                    pair.Key.layer = pair.Value;
            }
            if (instance != null)
            {
                try { items.Despawn(instance); } catch { }
            }
        }
    }

    // The icons to draw: one of each family (the name without its tier and rarity), a few of the trails and of the keys.
    private static List<string> ItemArtList()
    {
        var families = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        try
        {
            SBConfig config = SBConfig.Instance;
            var items = config != null ? config.GetAllItems() : null;
            if (items != null)
            {
                foreach (var pair in items)
                {
                    string art = pair.Value != null ? pair.Value.icon : null;
                    if (string.IsNullOrEmpty(art) || art == "ItemUnknown")
                        continue;
                    string family = ItemFamily(art);
                    SortedSet<string> set;
                    if (!families.TryGetValue(family, out set))
                        families[family] = set = new SortedSet<string>(StringComparer.Ordinal);
                    set.Add(art);
                }
            }
        }
        catch (Exception e)
        {
            Warn("could not read the item configs: " + e.GetType().Name + " " + e.Message);
        }

        var list = new List<string>();
        foreach (KeyValuePair<string, SortedSet<string>> family in families)
        {
            var arts = new List<string>(family.Value);
            int wanted = family.Key == "Trail" ? 4 : family.Key == "Key" ? 3 : 1;
            int take = Math.Min(wanted, arts.Count);
            // Spread over the family, so that one picture is of its middle and several are of different colours.
            for (int i = 0; i < take; i++)
                list.Add(arts[(2 * i + 1) * arts.Count / (2 * take)]);
        }
        return list;
    }

    private static string ItemFamily(string art)
    {
        if (art.IndexOf("Trail", StringComparison.Ordinal) >= 0 && !art.StartsWith("ItemLoot_", StringComparison.Ordinal))
            return "Trail";
        if (art.StartsWith("ItemKey", StringComparison.Ordinal))
            return "Key";
        if (art.StartsWith("ItemDye", StringComparison.Ordinal))
            return "Dye";
        string family = Regex.Replace(art, "(_([0-9]+|legendary|Legendary|epic|Epic|rare|Rare|UltraRare))+$", "");
        return Regex.Replace(family, "[0-9]+$", "");
    }
}
