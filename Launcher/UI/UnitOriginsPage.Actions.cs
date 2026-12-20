using System.Text.Json;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.EnemyAi;

namespace SteambirdsLauncher.UI;

// What Settings > Units changes: server\unit-origins.json, and the "madeBy" and "ready" of the files of server\ai.
internal sealed partial class UnitOriginsPage
{
    // More files than this at once are confirmed first: they are files the server reads and releases carry.
    private const int ConfirmFrom = 6;

    // The file to change: the one on disk, or, when there is none, one that starts as what the pickers list today.
    private UnitOriginsFile EnsureFile()
    {
        if (file != null) return file;
        file = new UnitOriginsFile();
        file.FillFromProject();
        return file;
    }

    private bool Save(UnitOriginsFile f)
    {
        try
        {
            f.Save();
            return true;
        }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
        {
            Ui.ShowError(FindForm(), L.F("Could not save {0}: {1}", UnitOriginsFile.FileName, e.Message));
            return false;
        }
    }

    private void SaveOption(Action<UnitOriginsFile> change)
    {
        UnitOriginsFile f = EnsureFile();
        change(f);
        Save(f);
        Reload();
    }

    private void SaveDefaultAi()
    {
        if (loading) return;
        string id = defaultAiBox.SelectedItem as string ?? "";
        if (id.Length == 0) return;
        UnitOriginsFile f = EnsureFile();
        if (f.DefaultAi.Equals(id, StringComparison.OrdinalIgnoreCase)) return;
        f.DefaultAi = id;
        Save(f);
        Later(Reload);
    }

    private void SetUnitAi(List<string> names, string id)
    {
        UnitOriginsFile f = EnsureFile();
        foreach (string unit in names) f.Origin(unit).Ai = id;
        Save(f);
        Reload();
    }

    private void Apply(UnitOriginsMode mode, List<string> names)
    {
        if (names.Count == 0) return;
        string text = names.Count == 1 ? names[0] : L.F("{0} units", names.Count);
        // Add shows what all of them already have; Take out lists what any of them has.
        List<UnitOrigin> origins = names.Select(n => file != null && file.Units.TryGetValue(n, out UnitOrigin? o) ? o : new UnitOrigin()).ToList();
        bool every = mode == UnitOriginsMode.Add;
        HashSet<string> Combine(Func<UnitOrigin, HashSet<string>> part)
        {
            var result = new HashSet<string>(part(origins[0]), StringComparer.OrdinalIgnoreCase);
            foreach (UnitOrigin o in origins.Skip(1))
            {
                if (every) result.IntersectWith(part(o));
                else result.UnionWith(part(o));
            }
            return result;
        }
        bool generic = every ? origins.All(o => o.Generic) : origins.Any(o => o.Generic);
        using var form = new UnitOriginsPickForm(mode, text, dungeons, biomes, Combine(o => o.Dungeons), Combine(o => o.World), generic);
        if (form.ShowDialog(FindForm()) != DialogResult.OK) return;
        if (form.Dungeons.Count == 0 && form.Biomes.Count == 0 && !form.Generic) return;

        UnitOriginsFile f = EnsureFile();
        foreach (string unit in names)
        {
            UnitOrigin origin = f.Origin(unit);
            if (mode == UnitOriginsMode.Add)
            {
                foreach (string d in form.Dungeons) origin.Dungeons.Add(d);
                foreach (string b in form.Biomes) origin.World.Add(b);
                if (form.Generic) origin.Generic = true;
            }
            else
            {
                foreach (string d in form.Dungeons) origin.Dungeons.Remove(d);
                foreach (string b in form.Biomes) origin.World.Remove(b);
                if (form.Generic) origin.Generic = false;
            }
        }
        Save(f);
        Reload();
    }

    private void EditPlaces(string unit)
    {
        UnitOrigin? current = null;
        file?.Units.TryGetValue(unit, out current);
        EditorAssets.Current.Units.TryGetValue(unit, out GameUnit? game);
        string category = current?.Category ?? "";
        if (category.Length == 0 && (current == null || !current.Any))
            category = SteambirdsShared.UnitLeftoverCategories.Classify(unit, game?.Wall ?? false, game?.Player ?? false, game?.Boss ?? false, game?.Armed ?? false);
        using var form = new UnitOriginsPickForm(UnitOriginsMode.Set, unit, dungeons, biomes, current?.Dungeons, current?.World, current?.Generic ?? false, category);
        if (form.ShowDialog(FindForm()) != DialogResult.OK) return;

        UnitOriginsFile f = EnsureFile();
        UnitOrigin origin = f.Origin(unit);
        // Places the file has that the lists above do not (a dungeon without a map here) stay as they are.
        origin.Dungeons.RemoveWhere(d => dungeons.Any(p => p.Id.Equals(d, StringComparison.OrdinalIgnoreCase)));
        origin.World.RemoveWhere(w => biomes.Any(p => p.Id.Equals(w, StringComparison.OrdinalIgnoreCase)));
        foreach (string d in form.Dungeons) origin.Dungeons.Add(d);
        foreach (string b in form.Biomes) origin.World.Add(b);
        origin.Generic = form.Generic;
        origin.Category = origin.Any ? "" : form.Category;
        Save(f);
        Reload();
    }

    private void SetGeneric(List<string> names, bool on)
    {
        if (names.Count == 0) return;
        UnitOriginsFile f = EnsureFile();
        foreach (string unit in names) f.Origin(unit).Generic = on;
        Save(f);
        Reload();
    }

    private void FillFromProject()
    {
        UnitOriginsFile f = file ?? new UnitOriginsFile();
        int added = f.FillFromProject();
        if (!Save(f)) return;
        file = f;
        Reload();
        Ui.ShowInfo(FindForm(), added == 0
            ? L.T("Nothing to add: every unit the maps and the world lists use already has its origin.")
            : L.F("{0} origins added from the maps and the world lists.", added));
    }

    // Writes "madeBy" and / or "ready" (null = leave it) into each file, touching nothing else in it, and tells the editors.
    private void ChangeCredits(List<CreditFile> picked, string? madeBy, bool? ready)
    {
        List<CreditFile> changed = picked.Where(f =>
            (madeBy != null && !f.MadeBy.Equals(madeBy, StringComparison.OrdinalIgnoreCase)) || (ready != null && f.Ready != ready)).ToList();
        if (changed.Count == 0) return;
        string question = ready == true ? L.F("Mark {0} files as finished?", changed.Count)
            : ready == false ? L.F("Mark {0} files as not finished?", changed.Count)
            : L.F("Set \"How it was made\" of {0} files to \"{1}\"?", changed.Count, L.T(AiCredits.LabelOf(madeBy ?? "")));
        if (changed.Count >= ConfirmFrom && !Ui.Confirm(FindForm(), question))
        {
            ShowDetails();
            return;
        }

        var failed = new List<string>();
        foreach (CreditFile f in changed)
        {
            try
            {
                string text = TextFiles.ReadKeepingBom(f.Path, out bool bom);
                if (madeBy != null) text = JsoncPatch.Set(text, "madeBy", JsonSerializer.Serialize(madeBy), "author", "name");
                if (ready != null) text = JsoncPatch.Set(text, "ready", ready.Value ? "true" : "false", "madeBy", "author", "name");
                TextFiles.WriteAtomic(f.Path, text, bom);
                context.AiCreditsChanged?.Invoke(f.Type, f.Id, madeBy, ready);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is JsonException)
            {
                failed.Add(f.Id + ": " + e.Message);
            }
        }
        Reload();
        if (failed.Count > 0) Ui.ShowError(FindForm(), L.F("Could not save {0}: {1}", failed.Count, string.Join("\n", failed.Take(8))));
    }
}
