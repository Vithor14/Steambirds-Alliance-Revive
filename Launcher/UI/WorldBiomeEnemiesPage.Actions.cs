using System.Text.Json.Nodes;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.EnemyAi;

namespace SteambirdsLauncher.UI;

internal sealed partial class WorldBiomeEnemiesPage
{
    private void ShowMoreMenu()
    {
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer() };
        var one = new ToolStripMenuItem(L.T("Back to the game's list"), null, (_, _) => ResetRegion());
        one.Enabled = Current != null && EditOf(Current) != null;
        var all = new ToolStripMenuItem(L.T("All biomes back to the game's lists"), null, (_, _) => ResetAllRegions());
        all.Enabled = edits.Count > 0;
        menu.Items.Add(one);
        menu.Items.Add(all);
        menu.Show(Cursor.Position);
    }

    private void ShowRowMenu(Row? row, Point screen)
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer(), ShowItemToolTips = true };
        menu.Items.Add(L.T("Add enemy..."), null, (_, _) => AddEnemies());
        menu.Items.Add(L.T("Add group"), null, (_, _) => AddGroup());
        if (row == null || row.Kind == RowKind.Section)
        {
            menu.Show(screen);
            return;
        }

        menu.Items.Add(new ToolStripSeparator());
        if (row.Kind == RowKind.Group || (row.Kind == RowKind.Unit && row.Group >= 0))
        {
            menu.Items.Add(L.T("Rename group..."), null, (_, _) => RenameGroup(row.Kind == RowKind.Group ? row.Group : row.Group));
            var removeGroup = new ToolStripMenuItem(L.T("Remove group"), null, (_, _) => RemoveGroups(new[] { row.Kind == RowKind.Group ? row.Group : row.Group }));
            menu.Items.Add(removeGroup);
            List<WorldEnemyGroup> groups = EffectiveGroups(region);
            int index = row.Group;
            if (index >= 0 && index < groups.Count && groups[index].Counts != null)
                menu.Items.Add(L.T("Random group"), null, (_, _) => RandomGroup(index));
        }
        if (row.Kind == RowKind.Unit && row.Group >= 0)
        {
            menu.Items.Add(row.Unit.Length > 0 ? L.T("Remove") : L.T("Remove"), null, (_, _) => RemoveSelected());
            List<WorldEnemyGroup> groups = EffectiveGroups(region);
            if (row.Group < groups.Count && !groups[row.Group].Solo)
            {
                if (row.Leader) menu.Items.Add(L.T("Make follower"), null, (_, _) => MoveRole(row, leader: false));
                else menu.Items.Add(L.T("Make leader"), null, (_, _) => MoveRole(row, leader: true));
            }
        }
        if (row.Kind == RowKind.Unit && row.Unit.Length > 0)
        {
            menu.Items.Add(new ToolStripSeparator());
            List<string> forms = ShownForms(region, row.Unit);
            var duplicate = new ToolStripMenuItem(L.T("Duplicate with another formation"), null, (_, _) => ShowFormationMenu(list, row.Unit, -1));
            duplicate.Enabled = FormationsLedBy(row.Unit).Any(id => !forms.Any(have => have.Equals(id, StringComparison.OrdinalIgnoreCase)));
            menu.Items.Add(duplicate);
            if (forms.Count <= 1)
            {
                var change = new ToolStripMenuItem(L.T("Change formation"));
                FillFormationItems(change.DropDownItems, row.Unit, forms.Count == 1 ? 0 : -1);
                menu.Items.Add(change);
            }
            var ai = new ToolStripMenuItem(L.T("Change AI"));
            FillAiItems(ai.DropDownItems, row.Unit);
            menu.Items.Add(ai);
            menu.Items.Add(L.T("Load unit in the AI editor"), null, (_, _) => LoadInAiEditor());
            if (forms.Count == 1 && !TurnedOff(forms))
                menu.Items.Add(L.T("Open formation"), null, (_, _) => OpenFormation(forms[0]));
            else if (forms.Count > 1)
            {
                var open = new ToolStripMenuItem(L.T("Open formation"));
                foreach (string id in forms)
                {
                    string captured = id;
                    open.DropDownItems.Add(captured, null, (_, _) => OpenFormation(captured));
                }
                menu.Items.Add(open);
            }
            menu.Items.Add(L.T("Set as the boss of this biome"), null, (_, _) => SetBoss(row.Unit));
        }
        menu.Show(screen);
    }

    private void ShowFormationMenu(Control anchor, string unit, int replaceIndex)
    {
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer() };
        FillFormationItems(menu.Items, unit, replaceIndex);
        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private void FillFormationItems(ToolStripItemCollection items, string unit, int replaceIndex)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || unit.Length == 0) return;
        List<string> used = ShownForms(region, unit);
        string current = replaceIndex >= 0 && replaceIndex < used.Count ? used[replaceIndex] : "";
        int added = 0;
        foreach (string id in FormationsLedBy(unit))
        {
            if (used.Any(have => have.Equals(id, StringComparison.OrdinalIgnoreCase) && !have.Equals(current, StringComparison.OrdinalIgnoreCase)))
                continue;
            string captured = id;
            var item = new ToolStripMenuItem(captured, null, (_, _) => ApplyForm(unit, replaceIndex, captured))
            {
                Checked = captured.Equals(current, StringComparison.OrdinalIgnoreCase)
            };
            items.Add(item);
            added++;
        }
        if (added == 0)
            items.Add(new ToolStripMenuItem(L.T("No other formation has this unit as its leader.")) { Enabled = false });
        // A unit with a formation always comes with it: this is how the host of the biome turns it off and keeps the AI.
        if (FormationsLedBy(unit).Count > 0)
        {
            items.Add(new ToolStripSeparator());
            items.Add(new ToolStripMenuItem(L.T("No formation"), null, (_, _) => SetForms(region, unit, new List<string> { FormationLibrary.NoFormation }))
            {
                Checked = TurnedOff(used)
            });
        }
    }

    private static bool TurnedOff(List<string> forms) => forms.Count == 1 && FormationLibrary.IsNoFormation(forms[0]);

    private void ShowAiMenu(Control anchor, string unit)
    {
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer() };
        FillAiItems(menu.Items, unit);
        menu.Show(anchor, new Point(0, anchor.Height));
    }

    private void FillAiItems(ToolStripItemCollection items, string unit)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || unit.Length == 0) return;
        List<(string Id, bool Specific)> fit = UnitLists.Applicable(unit);
        string current = AiOf(region, unit);
        List<string> forms = ShownForms(region, unit);
        if (forms.Count > 0)
        {
            string leader = Formations().Get(forms[0])?.LeaderAi ?? "";
            if (leader.Length > 0) current = leader;
        }
        if (!fit.Any(a => a.Id.Equals(current, StringComparison.OrdinalIgnoreCase)))
            items.Add(AiItem(unit, current, L.F("{0}  (not made for this unit)", current), current));
        foreach ((string id, bool specific) in fit)
            items.Add(AiItem(unit, id, specific ? L.F("{0}  (made for this unit)", id) : id, current));
    }

    private ToolStripMenuItem AiItem(string unit, string id, string text, string current)
    {
        string captured = id;
        return new ToolStripMenuItem(text, null, (_, _) => SetUnitAi(unit, captured))
        {
            Checked = id.Equals(current, StringComparison.OrdinalIgnoreCase)
        };
    }

    private void ApplyForm(string unit, int replaceIndex, string id)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || id.Length == 0) return;
        List<string> list = ShownForms(region, unit);
        if (TurnedOff(list)) list.Clear();
        if (replaceIndex < 0)
        {
            if (list.Any(have => have.Equals(id, StringComparison.OrdinalIgnoreCase))) return;
            list.Add(id);
        }
        else if (replaceIndex < list.Count)
        {
            list[replaceIndex] = id;
        }
        else list.Add(id);
        SetForms(region, unit, list);
    }

    private void RemoveForm(string unit, int index)
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<string> list = ShownForms(region, unit);
        if (index < 0 || index >= list.Count) return;
        if (list.Count == 1 && HostForms(region, unit) == null) return;
        list.RemoveAt(index);
        SetForms(region, unit, list);
    }

    // Writes the forms, or drops them when they are the built-in list again. A form turns a stored AI off; "none" keeps it.
    private void SetForms(WorldEnemyRegion region, string unit, List<string> ids)
    {
        ids = SteambirdsShared.WorldFormationVariants.Clean(ids);
        IReadOnlyList<string> builtIn = SteambirdsShared.WorldFormationVariants.BuiltInOf(region.Key, unit);
        bool created = EditOf(region) == null;
        WorldEnemyRegion edit = EnsureEdit(region);
        edit.Formations ??= new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        bool backToBuiltIn = ids.Count == 0 || SteambirdsShared.WorldFormationVariants.SameIds(ids, builtIn);
        bool changed;
        if (backToBuiltIn) changed = DropKey(edit.Formations, unit);
        else
        {
            changed = !SteambirdsShared.WorldFormationVariants.SameIds(HostForms(region, unit), ids);
            edit.Formations[unit] = ids.ToList();
        }
        if (ids.Count > 0 && !TurnedOff(ids) && DropKey(edit.Ai, unit)) changed = true;
        if (edit.Formations.Count == 0) edit.Formations = null;
        if (edit.Ai != null && edit.Ai.Count == 0) edit.Ai = null;
        if (!changed)
        {
            if (created) edits.Remove(region.Key);
            return;
        }
        MarkDirty();
    }

    private void SetUnitAi(string unit, string id)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || unit.Length == 0 || id.Length == 0) return;
        bool created = EditOf(region) == null;
        bool isDefault = id.Equals(WorldEnemyFiles.DefaultAiOf(unit), StringComparison.OrdinalIgnoreCase);
        WorldEnemyRegion edit = EnsureEdit(region);
        edit.Ai ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool changed;
        if (isDefault) changed = DropKey(edit.Ai, unit);
        else
        {
            changed = !AiOf(region, unit).Equals(id, StringComparison.OrdinalIgnoreCase);
            edit.Ai[unit] = id;
            if (edit.Formations != null && DropKey(edit.Formations, unit)) changed = true;
        }
        if (edit.Ai.Count == 0) edit.Ai = null;
        if (edit.Formations != null && edit.Formations.Count == 0) edit.Formations = null;
        if (!changed)
        {
            if (created) edits.Remove(region.Key);
            return;
        }
        MarkDirty();
    }

    private void AddEnemies()
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<WorldEnemyGroup> groups = EffectiveGroups(region);
        int selectedGroup = -1;
        foreach (Row row in SelectedRows())
        {
            if (row.Group < 0) continue;
            selectedGroup = row.Group;
            break;
        }
        using var picker = new WorldEnemyPickerForm(region.Zone.Length > 0 ? region.Zone : region.Key, groups, selectedGroup, region.Key);
        if (picker.ShowDialog(FindForm()) != DialogResult.OK || picker.ChosenUnits.Count == 0) return;
        UnitOriginsFile.Assign(picker.ChosenUnits, null, region.Key);

        List<WorldEnemyGroup> target = Customize(region);
        WorldEnemyGroup group;
        if (picker.ChosenGroup >= 0 && picker.ChosenGroup < target.Count) group = target[picker.ChosenGroup];
        else
        {
            bool solo = picker.ChosenGroup == WorldEnemyPickerForm.NewSoloGroup;
            group = new WorldEnemyGroup { Solo = solo, Name = picker.ChosenUnits[0] + (solo ? "" : " group") };
            target.Add(group);
        }
        foreach (string unit in picker.ChosenUnits)
        {
            List<string> side = picker.AsLeader && !group.Solo ? group.Leaders : group.Members;
            if (!side.Contains(unit, StringComparer.OrdinalIgnoreCase)) side.Add(unit);
        }
        MarkDirty();
    }

    private void AddGroup()
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<WorldEnemyGroup> groups = Customize(region);
        groups.Add(new WorldEnemyGroup { Name = L.F("group {0}", groups.Count + 1) });
        MarkDirty();
    }

    private void RemoveSelected()
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        var whole = new HashSet<int>(SelectedRows().Where(r => r.Kind == RowKind.Group && r.Group >= 0).Select(r => r.Group));
        List<Row> units = SelectedRows().Where(r => r.Kind == RowKind.Unit && r.Group >= 0 && r.Unit.Length > 0 && !whole.Contains(r.Group)).ToList();
        if (whole.Count == 0 && units.Count == 0) return;
        List<WorldEnemyGroup> groups = Customize(region);
        var becameEmpty = new HashSet<int>();
        foreach (Row row in units)
        {
            if (row.Group < 0 || row.Group >= groups.Count) continue;
            (row.Leader ? groups[row.Group].Leaders : groups[row.Group].Members).RemoveAll(n => n.Equals(row.Unit, StringComparison.OrdinalIgnoreCase));
            if (groups[row.Group].Leaders.Count == 0 && groups[row.Group].Members.Count == 0) becameEmpty.Add(row.Group);
        }
        foreach (int index in whole.Concat(becameEmpty).Distinct().OrderByDescending(i => i))
        {
            if (index >= 0 && index < groups.Count) groups.RemoveAt(index);
        }
        MarkDirty();
    }

    private void RemoveGroups(IEnumerable<int> indexes)
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<WorldEnemyGroup> groups = Customize(region);
        foreach (int index in indexes.Distinct().OrderByDescending(i => i))
        {
            if (index >= 0 && index < groups.Count) groups.RemoveAt(index);
        }
        MarkDirty();
    }

    private void RenameSelectedGroup()
    {
        Row? row = PrimaryRow();
        if (row == null) return;
        int index = row.Kind == RowKind.Group ? row.Group : row.Group;
        if (index >= 0) RenameGroup(index);
    }

    private void RenameGroup(int index)
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<WorldEnemyGroup> groups = EffectiveGroups(region);
        if (index < 0 || index >= groups.Count) return;
        string? name = AiPrompt.Ask(FindForm()!, L.T("Name of the group"), L.T("Group name:"), GroupName(groups[index], index));
        if (name == null) return;
        Customize(region)[index].Name = name.Trim();
        MarkDirty();
    }

    private void MoveRole(Row row, bool leader)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || row.Group < 0) return;
        List<WorldEnemyGroup> groups = Customize(region);
        if (row.Group >= groups.Count) return;
        WorldEnemyGroup group = groups[row.Group];
        group.Leaders.RemoveAll(n => n.Equals(row.Unit, StringComparison.OrdinalIgnoreCase));
        group.Members.RemoveAll(n => n.Equals(row.Unit, StringComparison.OrdinalIgnoreCase));
        (leader ? group.Leaders : group.Members).Add(row.Unit);
        MarkDirty();
    }

    private void RandomSelectedGroup()
    {
        Row? row = PrimaryRow();
        if (row != null && row.Group >= 0) RandomGroup(row.Group);
    }

    private void RandomGroup(int index)
    {
        WorldEnemyRegion? region = Current;
        if (region == null) return;
        List<WorldEnemyGroup> groups = Customize(region);
        if (index < 0 || index >= groups.Count || groups[index].Counts == null) return;
        groups[index].Counts = null;
        MarkDirty();
    }

    private void CommitAmount()
    {
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Kind != RowKind.Unit || row.Group < 0) return;
        int amount = (int)amountBox.Value;
        List<WorldEnemyGroup> groups = EffectiveGroups(region);
        if (row.Group >= groups.Count) return;
        if (groups[row.Group].Counts != null && groups[row.Group].CountOf(row.Unit) == amount) return;
        groups = Customize(region);
        if (row.Group >= groups.Count) return;
        WorldEnemyGroup group = groups[row.Group];
        if (group.Counts == null)
        {
            group.Counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (string unit in group.Leaders.Concat(group.Members)) group.Counts[unit] = 1;
        }
        group.Counts[row.Unit] = amount;
        MarkDirty();
    }

    private void CommitMinimum()
    {
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Unit.Length == 0) return;
        int amount = (int)minimumBox.Value;
        bool boss = BossOfBiome(region, row.Unit);
        int before = SteambirdsShared.WorldBiomeMinimum.Resolve(region.Key, row.Unit, EditOf(region)?.Minimum, boss);
        if (before == amount) return;
        WorldEnemyRegion edit = EnsureEdit(region);
        edit.Minimum ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int natural = SteambirdsShared.WorldBiomeMinimum.Resolve(region.Key, row.Unit, null, boss);
        if (amount == natural) edit.Minimum.Remove(row.Unit);
        else edit.Minimum[row.Unit] = amount;
        if (edit.Minimum.Count == 0) edit.Minimum = null;
        MarkDirty();
    }

    private void CommitFrequency()
    {
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Unit.Length == 0 || row.Group < 0) return;
        float value = SteambirdsShared.WorldEnemyFrequency.Clean((float)frequencyBox.Value);
        float before = SteambirdsShared.WorldEnemyFrequency.Of(EditOf(region)?.Frequency, row.Unit);
        if (Math.Abs(before - value) < 0.0001f) return;
        WorldEnemyRegion edit = EnsureEdit(region);
        edit.Frequency ??= new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        if (Math.Abs(value - SteambirdsShared.WorldEnemyFrequency.Default) < 0.0001f) edit.Frequency.Remove(row.Unit);
        else edit.Frequency[row.Unit] = value;
        if (edit.Frequency.Count == 0) edit.Frequency = null;
        MarkDirty();
    }

    private void CommitWait()
    {
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Unit.Length == 0) return;
        int amount = (int)waitBox.Value;
        bool boss = BossOfBiome(region, row.Unit);
        int before = SteambirdsShared.WorldBiomeMinimum.ResolveWait(row.Unit, EditOf(region)?.Wait, boss);
        if (before == amount) return;
        WorldEnemyRegion edit = EnsureEdit(region);
        edit.Wait ??= new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        int natural = SteambirdsShared.WorldBiomeMinimum.ResolveWait(row.Unit, null, boss);
        if (amount == natural) edit.Wait.Remove(row.Unit);
        else edit.Wait[row.Unit] = amount;
        if (edit.Wait.Count == 0) edit.Wait = null;
        MarkDirty();
    }

    private void CommitGroupName()
    {
        if (fillingInspector) return;
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Kind != RowKind.Group) return;
        List<WorldEnemyGroup> groups = EffectiveGroups(region);
        if (row.Group < 0 || row.Group >= groups.Count) return;
        string name = groupNameBox.Text.Trim();
        if (name == GroupName(groups[row.Group], row.Group)) return;
        Customize(region)[row.Group].Name = name;
        MarkDirty();
    }

    private void CommitSolo()
    {
        Row? row = PrimaryRow();
        WorldEnemyRegion? region = Current;
        if (row == null || region == null || row.Kind != RowKind.Group) return;
        List<WorldEnemyGroup> groups = EffectiveGroups(region);
        if (row.Group < 0 || row.Group >= groups.Count || groups[row.Group].Solo == soloBox.Checked) return;
        Customize(region)[row.Group].Solo = soloBox.Checked;
        MarkDirty();
    }

    private void BossEdited()
    {
        WorldEnemyRegion? region = Current;
        if (region == null || fillingRegion) return;
        string typed = bossBox.Text.Trim();
        string now = EditOf(region)?.Boss ?? "";
        string effective = now.Length > 0 ? now : region.Boss;
        if (typed.Equals(effective, StringComparison.OrdinalIgnoreCase)) return;
        if (typed.Length == 0)
        {
            bossBox.Text = effective;
            return;
        }
        SetBoss(typed);
    }

    private void SetBoss(string unit)
    {
        WorldEnemyRegion? region = Current;
        if (region == null || unit.Length == 0) return;
        if (unit.Equals(region.Boss, StringComparison.OrdinalIgnoreCase))
        {
            if (EditOf(region) != null) EditOf(region)!.Boss = "";
        }
        else
        {
            WorldEnemyRegion edit = EnsureEdit(region);
            edit.Boss = unit;
        }
        fillingRegion = true;
        bossBox.Text = unit.Equals(region.Boss, StringComparison.OrdinalIgnoreCase) ? region.Boss : unit;
        fillingRegion = false;
        MarkDirty();
    }

    private void ResetRegion()
    {
        WorldEnemyRegion? region = Current;
        if (region == null || EditOf(region) == null) return;
        if (!Ui.Confirm(FindForm(), L.F("Drop your changes to {0} and go back to the game's list?", region.Zone.Length > 0 ? region.Zone : region.Key))) return;
        edits.Remove(region.Key);
        listsDirty = true;
        ShowRegion();
    }

    private void ResetAllRegions()
    {
        if (edits.Count == 0) return;
        if (!Ui.Confirm(FindForm(), L.F("Drop your changes to {0} biome(s) and go back to the game's lists in all of them? Save lists keeps it; Undo changes brings them back.", edits.Count))) return;
        edits.Clear();
        listsDirty = true;
        ShowRegion();
    }

    private void SaveLists()
    {
        if (!listsDirty) return;
        try
        {
            BossEdited();
            foreach (string key in edits.Where(p => p.Value.Groups == null && string.IsNullOrWhiteSpace(p.Value.Boss) &&
                         (p.Value.Ai == null || p.Value.Ai.Count == 0) &&
                         (p.Value.Formations == null || p.Value.Formations.Count == 0) &&
                         (p.Value.Minimum == null || p.Value.Minimum.Count == 0) &&
                         (p.Value.Wait == null || p.Value.Wait.Count == 0) &&
                         (p.Value.Frequency == null || p.Value.Frequency.Count == 0)).Select(p => p.Key).ToList())
                edits.Remove(key);
            WorldEnemyFiles.SaveEdits(edits);
            listsDirty = false;
            Fill();
            Ui.SetStatus(statusLabel, L.F("Saved at {0}. The server reads it by itself; groups already on the map stay until they die.", DateTime.Now.ToString("HH:mm:ss")),
                TextRole.Good);
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), L.F("Could not change {0}:\n{1}", WorldEnemyFiles.EditsPath, e.Message));
        }
    }

    private void MarkDirty()
    {
        listsDirty = true;
        Fill();
    }

    private void LoadInAiEditor()
    {
        WorldEnemyRegion? region = Current;
        IEnemyAiEditor? editor = EnemyAiEditors.Current;
        Row? row = PrimaryRow();
        if (region == null || editor == null || row == null || row.Unit.Length == 0) return;
        string unit = row.Unit;
        List<string> forms = ShownForms(region, unit);
        string leaderAi = forms.Count > 0 ? Formations().Get(forms[0])?.LeaderAi ?? "" : "";
        var type = new JsonObject
        {
            ["name"] = unit,
            ["template"] = unit,
            [EnemyAiEditors.AiField] = leaderAi.Length > 0 ? leaderAi : AiOf(region, unit)
        };
        if (forms.Count > 0) type["formation"] = forms[0];
        editor.Edit(FindForm()!, "world/" + unit, type, () => { }, () =>
        {
            string chosen = Json.Str(type, EnemyAiEditors.AiField).Trim();
            if (chosen.Length > 0) SetUnitAi(unit, chosen);
        });
    }

    private void OpenFormation(string? id)
    {
        if (context.OpenFormationTab == null) return;
        if (string.IsNullOrWhiteSpace(id))
        {
            Row? row = PrimaryRow();
            WorldEnemyRegion? region = Current;
            if (row == null || region == null) return;
            List<string> forms = ShownForms(region, row.Unit);
            id = forms.Count > 0 ? forms[0] : "";
        }
        if (id.Length == 0 || FormationLibrary.IsNoFormation(id)) return;
        context.OpenFormationTab(id);
    }

    private void OnReferencesRenamed(RefKind kind, string oldId, string newId)
    {
        bool changed = false;
        foreach (WorldEnemyRegion edit in edits.Values)
        {
            if (kind == RefKind.Brain)
            {
                if (edit.Ai == null) continue;
                foreach (string unit in edit.Ai.Where(p => p.Value.Equals(oldId, StringComparison.OrdinalIgnoreCase)).Select(p => p.Key).ToList())
                {
                    edit.Ai[unit] = newId;
                    changed = true;
                }
            }
            else if (edit.Formations != null)
            {
                foreach (List<string> ids in edit.Formations.Values)
                {
                    for (int i = 0; i < ids.Count; i++)
                    {
                        if (!ids[i].Equals(oldId, StringComparison.OrdinalIgnoreCase)) continue;
                        ids[i] = newId;
                        changed = true;
                    }
                }
            }
        }
        if (changed && Visible) Fill();
    }

    private void OnBiomeAiChanged(string regionKey, string unit, string ai)
    {
        if (IsDisposed) return;
        WorldEnemyFiles.ApplyUnitAi(edits, regionKey, unit, ai);
        WorldEnemyRegion? region = Current;
        if (region == null || !region.Key.Equals(regionKey, StringComparison.OrdinalIgnoreCase)) return;
        Fill();
    }

    private bool DropAiWhereFormationWins(WorldEnemyRegion region)
    {
        WorldEnemyRegion? edit = EditOf(region);
        if (edit?.Formations == null || edit.Ai == null) return false;
        List<string> drop = edit.Ai.Keys.Where(unit => edit.Formations.Keys.Any(f => f.Equals(unit, StringComparison.OrdinalIgnoreCase))).ToList();
        if (drop.Count == 0) return false;
        foreach (string unit in drop) edit.Ai.Remove(unit);
        if (edit.Ai.Count == 0) edit.Ai = null;
        return true;
    }

    private string ChosenBoss(WorldEnemyRegion region)
    {
        string chosen = EditOf(region)?.Boss ?? "";
        return chosen.Length > 0 ? chosen : region.Boss;
    }

    private bool BossOfBiome(WorldEnemyRegion region, string unit)
    {
        if (region.Bosses.Any(b => b.Name.Equals(unit, StringComparison.OrdinalIgnoreCase))) return true;
        if (region.BossChoices.Any(n => n.Equals(unit, StringComparison.OrdinalIgnoreCase))) return true;
        return ChosenBoss(region).Equals(unit, StringComparison.OrdinalIgnoreCase);
    }

    private static string FrequencyNumber(float value) => value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    // The frequency of a unit as the list shows it: "1" is the normal chance.
    private string FrequencyText(WorldEnemyRegion region, string unit) =>
        "×" + FrequencyNumber(SteambirdsShared.WorldEnemyFrequency.Of(EditOf(region)?.Frequency, unit));

    // The formations a unit may be born as in this biome (the ones that exist).
    private IReadOnlyList<FormationFile> FormationsOfUnit(WorldEnemyRegion region, string unit)
    {
        var files = new List<FormationFile>();
        foreach (string id in ShownForms(region, unit))
        {
            if (FormationLibrary.IsNoFormation(id)) continue;
            FormationFile? file = Formations().Get(id);
            if (file != null) files.Add(file);
        }
        return files;
    }

    // The units of a group that are pieces of another unit's formation: they come with their leader and are not listed.
    private HashSet<string> PiecesOfGroup(WorldEnemyRegion region, WorldEnemyGroup group) =>
        SteambirdsShared.WorldFormationPieces.Of(group.Leaders, group.Members, unit => FormationsOfUnit(region, unit));

    // The chance each group has of being the one a spawn site picks, as the server weighs them (WorldEnemyFrequency.GroupWeight).
    // "" for a group that has no enemy to pick.
    private string[] GroupChances(WorldEnemyRegion region, List<WorldEnemyGroup> groups)
    {
        var weights = new float[groups.Count];
        float total = 0f;
        for (int i = 0; i < groups.Count; i++)
        {
            WorldEnemyGroup group = groups[i];
            // The server's own reading of a group: a solo group, or one that has only leaders, has its units as members.
            List<string> leaders = group.Leaders.ToList();
            List<string> members = group.Members.ToList();
            if (group.Solo || (members.Count == 0 && leaders.Count > 0))
            {
                members.AddRange(leaders);
                leaders.Clear();
            }
            if (members.Count == 0 && leaders.Count == 0) continue;
            weights[i] = SteambirdsShared.WorldEnemyFrequency.GroupWeight(group.Solo, leaders, members, PiecesOfGroup(region, group),
                unit => SteambirdsShared.WorldEnemyFrequency.Of(EditOf(region)?.Frequency, unit));
            total += weights[i];
        }
        var texts = new string[groups.Count];
        for (int i = 0; i < groups.Count; i++)
            texts[i] = total <= 0f || (groups[i].Leaders.Count == 0 && groups[i].Members.Count == 0) ? "" : (weights[i] / total * 100f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " %";
        return texts;
    }

    private string MinimumText(WorldEnemyRegion region, string unit)
    {
        int count = SteambirdsShared.WorldBiomeMinimum.Resolve(region.Key, unit, EditOf(region)?.Minimum, BossOfBiome(region, unit));
        return count > 0 ? count.ToString() : "";
    }

    private bool HostPickedAi(WorldEnemyRegion region, string unit)
    {
        Dictionary<string, string>? chosen = EditOf(region)?.Ai;
        if (chosen == null) return false;
        foreach (KeyValuePair<string, string> pair in chosen)
        {
            if (pair.Key.Equals(unit, StringComparison.OrdinalIgnoreCase) && pair.Value.Length > 0) return true;
        }
        return false;
    }

    private string AiOf(WorldEnemyRegion region, string unit)
    {
        Dictionary<string, string>? chosen = EditOf(region)?.Ai;
        if (chosen != null)
        {
            foreach (KeyValuePair<string, string> pair in chosen)
            {
                if (pair.Key.Equals(unit, StringComparison.OrdinalIgnoreCase) && pair.Value.Length > 0) return pair.Value;
            }
        }
        return WorldEnemyFiles.DefaultAiOf(unit);
    }

    private string AiLabel(WorldEnemyRegion region, string unit)
    {
        List<string> forms = ShownForms(region, unit);
        if (forms.Count > 0)
        {
            var leaders = new List<string>();
            foreach (string id in forms)
            {
                string leader = Formations().Get(id)?.LeaderAi ?? "";
                if (leader.Length > 0 && !leaders.Any(have => have.Equals(leader, StringComparison.OrdinalIgnoreCase)))
                    leaders.Add(leader);
            }
            if (leaders.Count > 0) return string.Join(" · ", leaders) + " (" + L.T("from the formation") + ")";
        }
        string idAi = AiOf(region, unit);
        return idAi.Equals(WorldEnemyFiles.DefaultAiOf(unit), StringComparison.OrdinalIgnoreCase) ? idAi + " (" + L.T("default") + ")" : idAi;
    }

    private List<string>? HostForms(WorldEnemyRegion region, string unit)
    {
        Dictionary<string, List<string>>? chosen = EditOf(region)?.Formations;
        if (chosen == null) return null;
        foreach (KeyValuePair<string, List<string>> pair in chosen)
        {
            if (pair.Key.Equals(unit, StringComparison.OrdinalIgnoreCase)) return pair.Value;
        }
        return null;
    }

    // What the row shows: the host's forms, else the built-in ones, else the formation bound to the unit.
    private List<string> ShownForms(WorldEnemyRegion region, string unit)
    {
        List<string> effective = SteambirdsShared.WorldFormationVariants.Effective(region.Key, unit, EditOf(region)?.Formations, HostPickedAi(region, unit));
        if (effective.Count > 0) return effective;
        if (HostPickedAi(region, unit))
        {
            // An AI picked instead turns the formation off, unless it is the one a formation runs on (FormationLibrary.BiomeChoice).
            FormationFile? runs = Formations().ForAi(AiOf(region, unit));
            return runs != null ? new List<string> { runs.Id } : effective;
        }
        FormationFile? bound = Formations().ForUnit(unit);
        if (bound != null && bound.BindToUnit && bound.Id.Length > 0) return new List<string> { bound.Id };
        return effective;
    }

    private string FormationText(WorldEnemyRegion region, string unit)
    {
        List<string> forms = ShownForms(region, unit);
        if (forms.Count == 0) return "";
        string text = string.Join(" · ", forms);
        FormationFile? bound = Formations().ForUnit(unit);
        bool stored = HostForms(region, unit) != null;
        bool builtIn = SteambirdsShared.WorldFormationVariants.BuiltInOf(region.Key, unit).Count > 0;
        if (!stored && !builtIn && forms.Count == 1 && bound != null && bound.BindToUnit)
            text += " (" + L.T("bound") + ")";
        return text;
    }

    private List<string> FormationsLedBy(string unit)
    {
        var ids = new List<string>();
        foreach (FormationFile file in Formations().ById.Values.OrderBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
        {
            if (file.Leader == null || !file.Leader.Unit.Equals(unit, StringComparison.OrdinalIgnoreCase)) continue;
            ids.Add(file.Id);
        }
        return ids;
    }

    private FormationLibrary Formations()
    {
        DateTime stamp = DateTime.MinValue;
        try
        {
            string dir = Path.Combine(LauncherPaths.AiFolder, "formations");
            if (Directory.Exists(dir))
            {
                foreach (string file in Directory.EnumerateFiles(dir, "*.json", SearchOption.AllDirectories))
                {
                    DateTime write = File.GetLastWriteTimeUtc(file);
                    if (write > stamp) stamp = write;
                }
            }
        }
        catch (IOException)
        {
            stamp = DateTime.MinValue;
        }
        if (stamp != formationsStamp)
        {
            try { formations = FormationLibrary.Load(LauncherPaths.AiFolder); }
            catch (IOException) { formations = new FormationLibrary(); }
            formationsStamp = stamp;
        }
        return formations;
    }

    private static bool DropKey<T>(Dictionary<string, T>? map, string unit)
    {
        if (map == null) return false;
        string? key = map.Keys.FirstOrDefault(k => k.Equals(unit, StringComparison.OrdinalIgnoreCase));
        return key != null && map.Remove(key);
    }
}
