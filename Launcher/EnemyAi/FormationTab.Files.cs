using System.Text.Json;
using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The left panel of the Formation tab (the formation files by folder, folded to a rail with Ctrl+B) and what is done to a file:
// New, Duplicate, Rename, Delete, Save, Reload.
internal sealed partial class FormationTab
{
    private readonly TreeView files = new TreeView { Dock = DockStyle.Fill, HideSelection = false, ShowLines = true };
    private readonly Dictionary<FormationFile, TreeNode> fileNodes = new Dictionary<FormationFile, TreeNode>();
    private SideRail rail = null!;
    private bool leftWanted = true;
    private bool leftDecided;
    private bool leftForced;

    private Control BuildFiles()
    {
        Label title = Ui.Bold(L.T("Formations"));
        title.Anchor = AnchorStyles.Left;
        title.Margin = new Padding(LogicalToDeviceUnits(4), 0, 0, 0);
        var collapse = new ThemedButton { Glyph = "", Compact = true, Kind = ButtonKind.Quiet, Tip = L.T("Hide the formation list (Ctrl+B)") };
        collapse.Click += (_, _) => SetLeftOpen(false);
        collapse.Anchor = AnchorStyles.Right;
        var header = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(LogicalToDeviceUnits(2), LogicalToDeviceUnits(4), 0, LogicalToDeviceUnits(2))
        };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        header.Controls.Add(title, 0, 0);
        header.Controls.Add(collapse, 1, 0);

        files.AfterSelect += (_, _) => SelectListed();
        files.NodeMouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            files.SelectedNode = e.Node;
            ShowFileMenu(e.Location);
        };
        files.NodeMouseDoubleClick += (_, e) =>
        {
            if (e.Node?.Tag is FormationFile) Rename();
        };
        context.ToolTip.SetToolTip(files, L.T("Generic, the open world by biome, and the dungeons. * marks a formation that is not saved. Right click: New, Duplicate, Rename, Delete, Save and Reload; F2 renames, a double click too."));

        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(LogicalToDeviceUnits(4), 0, 0, LogicalToDeviceUnits(4)) };
        left.Controls.Add(files);
        left.Controls.Add(header);

        rail = new SideRail(L.T("Formations"), L.T("Show the formation list (Ctrl+B)")) { Visible = false };
        rail.Opened += () => SetLeftOpen(true);
        return left;
    }

    // Ctrl+B, the rail and the button of the panel: the choice is kept between sessions.
    private void SetLeftOpen(bool open)
    {
        leftWanted = open;
        leftForced = open;
        leftDecided = true;
        LayoutMemory.SetFlag("formation.left.open", open);
        UpdateLeft();
    }

    // Folds the list when the user closed it, or when the editor and the simulator would get narrower than they can be.
    private void UpdateLeft()
    {
        if (!leftDecided && Width >= LogicalToDeviceUnits(900))
        {
            leftDecided = true;
            leftWanted = LayoutMemory.Flag("formation.left.open", true);
        }
        if (!leftDecided) return;
        int leftWidth = outer.Panel1Collapsed ? LogicalToDeviceUnits(LayoutMemory.Get("formation.left", DefaultLeftWidth)) : outer.SplitterDistance;
        bool fits = Width >= leftWidth + outer.SplitterWidth + LogicalToDeviceUnits(EditorMinWidth + SimulatorMinWidth) + inner.SplitterWidth;
        bool show = leftWanted && (fits || leftForced);
        if (outer.Panel1Collapsed == !show) return;
        SuspendLayout();
        outer.Panel1Collapsed = !show;
        rail.Visible = !show;
        ResumeLayout(true);
    }

    // A formation dropped on the launcher. A file already in the formations folder just opens. One from anywhere else is
    // added unsaved: Save writes it into the folder of its leader (generic, world or dungeons\<name>) and does not
    // delete the file that was dropped. The note is set when that id already existed and another name was used.
    public string? OpenDropped(string path, string text)
    {
        string full = Path.GetFullPath(path);
        FormationFile? known = store.Files.FirstOrDefault(f => f.SourcePath.Length > 0 && SamePath(f.SourcePath, full));
        if (known != null)
        {
            Pull();
            SelectKnown(known);
            return null;
        }
        if (JsonFileDrop.IsInside(store.Folder, full))
        {
            string id = AiCatalog.CleanId(Path.GetFileNameWithoutExtension(full));
            if (id.Length == 0) throw new FormatException(L.T("The file name is not a valid id (lowercase letters, digits and _)."));
            if (store.Files.Any(f => f.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
                throw new IOException(L.F("There is already a formation called \"{0}\".", id));
            FormationFile onDisk = ReadFormation(text);
            onDisk.Id = id;
            onDisk.Name = id;
            onDisk.SourcePath = full;
            onDisk.Origin = AiLibrary.OriginOf(store.Folder, full);
            Pull();
            store.Files.Add(onDisk);
            RefreshList(onDisk.Id);
            return null;
        }

        FormationFile dropped = ReadFormation(text);
        string wanted = AiCatalog.CleanId(dropped.Id.Length > 0 ? dropped.Id : Path.GetFileNameWithoutExtension(full));
        if (wanted.Length == 0) wanted = "formation";
        string next = store.Unique(wanted);
        dropped.Id = next;
        dropped.Name = next;
        dropped.SourcePath = "";
        dropped.Origin = FormationOrigins.ForUnit(dropped.Leader?.Unit ?? "");
        Pull();
        store.Files.Add(dropped);
        dirtyIds.Add(next);
        RefreshList(next);
        return next.Equals(wanted, StringComparison.OrdinalIgnoreCase)
            ? null
            : L.F("\"{0}\" is already a formation, so this file was opened as \"{1}\". Save writes it to the formations folder.", wanted, next);
    }

    private static FormationFile ReadFormation(string text)
    {
        FormationFile file;
        try
        {
            file = JsonSerializer.Deserialize<FormationFile>(text, AiJson.Options) ?? throw new FormatException(L.T("The file is not a JSON object."));
        }
        catch (JsonException e)
        {
            throw new FormatException(e.Message);
        }
        file.Leader ??= new FormationWho();
        file.Members ??= new List<FormationMember>();
        file.Links ??= new List<FormationLink>();
        file.Points ??= new List<FormationPoint>();
        return file;
    }

    private void SelectKnown(FormationFile file)
    {
        SelectFile(file);
        if (!ReferenceEquals(current, file)) Show(file);
    }

    private static bool SamePath(string a, string b) =>
        string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);

    // Reads the folder; a formation with unsaved changes stays as it is.
    private void LoadFiles(string? selectId)
    {
        store.Reload();
        RefreshList(selectId);
    }

    private void RefreshList(string? selectId)
    {
        filling = true;
        files.BeginUpdate();
        files.Nodes.Clear();
        fileNodes.Clear();
        var folders = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
        foreach (string standard in new[] { AiCatalog.GenericFolder, AiCatalog.WorldFolder, AiCatalog.DungeonsFolder })
            FolderNode(folders, standard);
        foreach (FormationFile file in store.Files.OrderBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
            AddFileNode(folders, file);
        files.ExpandAll();
        files.EndUpdate();
        filling = false;
        FormationFile? pick = selectId == null ? store.Files.FirstOrDefault() : store.Files.FirstOrDefault(f => f.Id.Equals(selectId, StringComparison.OrdinalIgnoreCase));
        if (pick == null) Show(null);
        else SelectFile(pick);
    }

    private TreeNode FolderNode(Dictionary<string, TreeNode> folders, string origin)
    {
        if (folders.TryGetValue(origin, out TreeNode? known)) return known;
        int cut = origin.LastIndexOf('/');
        TreeNode parent = cut < 0 ? null! : FolderNode(folders, origin.Substring(0, cut));
        var node = new TreeNode(origin.Substring(cut + 1)) { ForeColor = Theme.ColorOf(TextRole.Muted) };
        if (cut < 0) files.Nodes.Add(node);
        else parent.Nodes.Add(node);
        folders[origin] = node;
        return node;
    }

    // The folder a file is listed in: its origin, and for the open world the biome of its leader.
    private static string ListedFolder(FormationFile file)
    {
        string origin = string.IsNullOrWhiteSpace(file.Origin) ? AiCatalog.GenericFolder : file.Origin;
        if (origin.Equals(AiCatalog.WorldFolder, StringComparison.OrdinalIgnoreCase) || origin.StartsWith(AiCatalog.WorldFolder + "/", StringComparison.OrdinalIgnoreCase))
        {
            string biome = FormationOrigins.BiomeOf(file.Leader?.Unit ?? "");
            if (biome.Length > 0) return AiCatalog.WorldFolder + "/" + biome;
        }
        return origin;
    }

    private void AddFileNode(Dictionary<string, TreeNode> folders, FormationFile file)
    {
        TreeNode parent = FolderNode(folders, ListedFolder(file));
        var node = new TreeNode(LabelOf(file)) { Tag = file };
        parent.Nodes.Add(node);
        fileNodes[file] = node;
    }

    private void SelectFile(FormationFile file)
    {
        if (!fileNodes.TryGetValue(file, out TreeNode? node)) return;
        files.SelectedNode = node;
        node.EnsureVisible();
    }

    private string LabelOf(FormationFile file)
    {
        // The label is the file name, nothing else: a formation has no second name.
        return (dirtyIds.Contains(file.Id) ? "* " : "") + file.Id;
    }

    private void RefreshCurrentLabel()
    {
        if (current == null || !fileNodes.TryGetValue(current, out TreeNode? node)) return;
        node.Text = LabelOf(current);
    }

    private void SelectListed()
    {
        if (filling) return;
        if (files.SelectedNode?.Tag is not FormationFile file) return;
        Show(file);
    }

    // The right-click menu of the list: the same actions as the file in the context bar, and New.
    private void ShowFileMenu(Point at)
    {
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer() };
        menu.Items.Add(MenuItem(L.T("New formation"), NewFile, "Ctrl+N"));
        FillFileChipMenu(menu.Items, false);
        menu.Closed += (_, _) => BeginInvoke(new Action(menu.Dispose));
        menu.Show(files, at);
    }

    // ------------------------------------------------------------------ file actions

    private bool IsDirty => current != null && dirtyIds.Contains(current.Id);

    // A formation is written as soon as it is made, so the window of its first save opens before it.
    private void NewFile()
    {
        ContentInfo? info = ContentInfoForm.Ask(FindForm(), context.Settings, L.T("New formation"), new ContentInfo(), null, true);
        if (info == null) return;
        FormationFile file = store.Add("formation", made => Stamp(made, info));
        RefreshList(file.Id);
    }

    private static void Stamp(FormationFile file, ContentInfo info)
    {
        file.Author = info.Author;
        file.MadeBy = info.MadeBy;
        file.Ready = info.Ready;
        file.Description = info.Description;
        file.BasedOn = info.BasedOn.Length > 0 ? info.BasedOn : null;
    }

    // Every file says how it was made: one that does not is asked about before it is written. False = cancelled.
    private bool KnowsOrigin(FormationFile file)
    {
        if (AiCredits.IsKnown(file.MadeBy)) return true;
        var from = new ContentInfo { Author = file.Author, Description = file.Description, BasedOn = file.BasedOn ?? "" };
        ContentInfo? info = ContentInfoForm.Ask(FindForm(), context.Settings, L.F("Who made \"{0}\"?", file.Id), from, null, true);
        if (info == null) return false;
        Stamp(file, info);
        return true;
    }

    private void Duplicate()
    {
        if (current == null) return;
        Pull();
        var from = new ContentInfo { Author = current.Author, Description = current.Description, BasedOn = current.BasedOn ?? "" };
        ContentInfo? info = ContentInfoForm.Ask(FindForm(), context.Settings, L.F("Duplicate \"{0}\"", current.Id), from, null, true);
        if (info == null) return;
        FormationFile copy = store.Duplicate(current, made => Stamp(made, info));
        RefreshList(copy.Id);
    }

    private void CopyId()
    {
        if (current != null) Clipboard.SetText(current.Id);
    }

    // The name of a formation is its file name. Renaming keeps what points to it pointing to it: the unit types of enemies.json and
    // of every map, the enemies of the open world and the AIs whose summons use one of its points.
    private void Rename()
    {
        if (current == null) return;
        string? typed = AiPrompt.Ask(FindForm()!, L.T("Rename"), L.T("New file name (lowercase letters, digits and _):"), current.Id);
        if (string.IsNullOrWhiteSpace(typed)) return;
        string next = AiCatalog.CleanId(typed);
        if (next.Length == 0 || next.Equals(current.Id, StringComparison.Ordinal)) return;

        string oldId = current.Id;
        List<RefUse> uses = AiReferences.Find(RefKind.Formation, oldId, aiStore);
        if (uses.Count > 0 && !Ui.Confirm(FindForm(), L.F("\"{0}\" is used in:\n{1}\n\nRename it to \"{2}\" and update all of those?", oldId, AiReferences.Describe(uses), next)))
            return;
        try
        {
            Pull();
            dirtyIds.Remove(oldId);
            store.Rename(current, next);
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), e.Message);
            return;
        }
        AiReferences.Rename(RefKind.Formation, oldId, current.Id, aiStore, out List<string> problems);
        RefreshList(current.Id);
        if (problems.Count > 0) Ui.ShowError(FindForm(), L.F("Some places could not be updated:\n{0}", string.Join("\n", problems)));
    }

    // A formation still called "formation" (or "formation_2"...) takes the name of its leader unit when one is picked, plus the name the
    // game shows when that is another word (spotter + Klaxon = spotter_klaxon). A name the user chose, or one something points to, stays.
    private void NameAfterLeader()
    {
        if (current == null) return;
        if (!System.Text.RegularExpressions.Regex.IsMatch(current.Id, @"^formation(_\d+)?$")) return;
        string wanted = EditorAssets.UnitKeyName(current.Leader?.Unit ?? "");
        if (wanted.Length == 0) return;
        string oldId = current.Id;
        if (AiReferences.Find(RefKind.Formation, oldId, aiStore).Count > 0) return;
        string next = store.Unique(wanted);
        try
        {
            Pull();
            dirtyIds.Remove(oldId);
            store.Rename(current, next);
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), e.Message);
            return;
        }
        RefreshList(current.Id);
    }

    private void Delete()
    {
        if (current == null) return;
        string question = L.F("Move \"{0}\" to the backup folder?", current.Id);
        // The same places a rename would change.
        List<RefUse> uses = AiReferences.Find(RefKind.Formation, current.Id, aiStore);
        if (uses.Count > 0) question += "\n\n" + L.F("It is used in:\n{0}\nThose places will name a formation that no longer exists, and their units come without it.", AiReferences.Describe(uses));
        if (MessageBox.Show(FindForm(), question, L.T("Delete"), MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
        dirtyIds.Remove(current.Id);
        store.Delete(current);
        current = null;
        RefreshList(null);
    }

    private void Save()
    {
        if (current == null) return;
        Pull();
        bool asked = !AiCredits.IsKnown(current.MadeBy);
        if (!KnowsOrigin(current)) return;
        try
        {
            store.Save(current);
            dirtyIds.Remove(current.Id);
            // The About page shows what the window wrote.
            if (asked) Show(current);
            RefreshCurrentLabel();
            UpdateHeader();
            ShowProblems();
        }
        catch (Exception e)
        {
            Ui.ShowError(FindForm(), e.Message);
        }
    }

    // The formations with unsaved changes, for the window that asks when the launcher closes.
    public IReadOnlyList<FormationFile> Unsaved()
    {
        // The open one takes in what its fields hold first, a state id still being typed included.
        Pull();
        return store.Files.Where(f => dirtyIds.Contains(f.Id)).OrderBy(f => f.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    // Writes them all. False = one could not be written (a message says which), so the launcher stays open.
    public bool SaveUnsaved()
    {
        bool saved = true;
        foreach (FormationFile file in Unsaved())
        {
            if (!KnowsOrigin(file))
            {
                saved = false;
                break;
            }
            try
            {
                store.Save(file);
                dirtyIds.Remove(file.Id);
            }
            catch (Exception e)
            {
                Ui.ShowError(FindForm(), L.F("Could not save the file: {0}", file.Id + ": " + e.Message));
                saved = false;
                break;
            }
        }
        // The list and the bar follow: the launcher can still be kept open (the question about the running server).
        RefreshList(current?.Id);
        return saved;
    }

    private void ReloadFromDisk()
    {
        if (dirtyIds.Count > 0 && !Ui.Confirm(FindForm(), L.T("Reload the folder and drop changes that were not saved?"))) return;
        string? id = current?.Id;
        dirtyIds.Clear();
        LoadFiles(id);
    }

    private void OpenFolder()
    {
        try
        {
            Directory.CreateDirectory(store.Folder);
        }
        catch (IOException)
        {
            // Opening the folder reports it.
        }
        // The folder the open formation is in, with its file selected.
        string path = current == null ? "" : store.FileOf(current);
        if (path.Length == 0) Ui.OpenFolder(this, store.Folder);
        else Ui.ShowFile(this, path);
    }
}
