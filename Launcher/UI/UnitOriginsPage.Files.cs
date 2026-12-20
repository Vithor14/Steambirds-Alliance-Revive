using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.EnemyAi;

namespace SteambirdsLauncher.UI;

// The "AI files" list of Settings > Units: who made each file of server\ai, and whether it is finished.
internal sealed partial class UnitOriginsPage
{
    private RecordGrid<CreditFile> files = null!;

    private static string TypeName(CreditFile f) => f.Type switch
    {
        AiFileType.Formation => L.T("Formation"),
        AiFileType.Behavior => L.T("Behavior"),
        _ => f.Generic ? L.T("Generic AI") : L.T("AI")
    };

    private void BuildFileGrid()
    {
        files = new RecordGrid<CreditFile>("units.files", f => f.Key,
            new RecordColumn<CreditFile> { Header = L.T("File"), Width = 220, Bold = true, Text = f => f.Id, CellTip = f => f.Id },
            new RecordColumn<CreditFile> { Header = L.T("Type"), Width = 108, Text = TypeName, Muted = _ => true },
            new RecordColumn<CreditFile> { Header = L.T("Folder"), Width = 130, Text = f => f.Folder, Muted = _ => true },
            new RecordColumn<CreditFile> { Header = L.T("For the units"), Width = 140, Text = f => string.Join(", ", f.Units), CellTip = f => string.Join(", ", f.Units) },
            new RecordColumn<CreditFile>
            {
                Header = L.T("Made by"), Width = 140,
                Text = f => CreditLook.Label(f.Credit),
                Order = (a, b) => a.Credit.CompareTo(b.Credit),
                CellTip = f => CreditLook.Explanation(f.Credit),
                Paint = (g, room, f, back) => CreditLook.DrawBadge(g, files.View, room, f.Credit, files.View.Font, back)
            },
            new RecordColumn<CreditFile> { Header = L.T("Author"), Width = 110, Text = f => f.Author },
            new RecordColumn<CreditFile>
            {
                Header = L.T("Ready"), Width = 62,
                Tip = L.T("Finished: the open world keeps the unit when only finished units spawn."),
                Text = f => f.Ready ? L.T("yes") : L.T("no"),
                Order = (a, b) => ReadyRank(a).CompareTo(ReadyRank(b)),
                Paint = (g, room, f, _) => PaintReady(g, room, f)
            },
            new RecordColumn<CreditFile> { Header = L.T("Description"), Width = 160, Fill = true, Text = f => f.Description, Muted = _ => true, CellTip = f => Wrapped(f.Description) });
        files.SelectionChanged += () => { ShowStatus(); ShowDetails(); };
        files.Activated += OpenFile;
        files.MenuRequested += ShowFileMenu;
    }

    // A long description as a tooltip of several lines.
    private static string Wrapped(string text)
    {
        var lines = new System.Text.StringBuilder();
        int length = 0;
        foreach (string word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (length + word.Length > 70)
            {
                lines.Append('\n');
                length = 0;
            }
            else if (length > 0) lines.Append(' ');
            lines.Append(word);
            length += word.Length + 1;
        }
        return lines.ToString();
    }

    private void ShowFiles()
    {
        string find = searchBox.Text.Trim();
        int type = typeBox.SelectedIndex;
        List<CreditFile> scoped = credits.Files.Where(f =>
            (type <= 0 || (type == 1 && f.Type == AiFileType.Ai) || (type == 2 && f.Type == AiFileType.Formation) || (type == 3 && f.Type == AiFileType.Behavior)) &&
            (!unfinishedOnly.Checked || !f.Ready) &&
            (find.Length == 0 || f.Id.Contains(find, StringComparison.OrdinalIgnoreCase) || f.Author.Contains(find, StringComparison.OrdinalIgnoreCase) ||
             f.Description.Contains(find, StringComparison.OrdinalIgnoreCase) || f.Folder.Contains(find, StringComparison.OrdinalIgnoreCase) ||
             f.Units.Any(u => u.Contains(find, StringComparison.OrdinalIgnoreCase)))).ToList();

        var choices = new List<FilterPills.Pill> { new FilterPills.Pill("all", L.T("All"), scoped.Count) };
        choices.AddRange(KindsInOrder.Select(kind => KindPill(kind, scoped.Count(f => f.Credit == kind))));
        pills.Set(choices);

        files.Show(scoped.Where(f => PillKeeps(kind => f.Credit == kind)));
    }

    // AIs and formations have an editor to open; a behavior is edited inside the Enemy AI tab, so its file is shown instead.
    private void OpenFile(CreditFile f)
    {
        if (f.Type == AiFileType.Ai && context.OpenAiTab != null) context.OpenAiTab(f.Id);
        else if (f.Type == AiFileType.Formation && context.OpenFormationTab != null) context.OpenFormationTab(f.Id);
        else Ui.ShowFile(this, f.Path);
    }

    private void ShowFileMenu(Point screen)
    {
        List<CreditFile> picked = files.Selected();
        if (picked.Count == 0) return;
        var menu = new ContextMenuStrip { Renderer = new EditorRenderer() };
        if (picked.Count == 1)
        {
            CreditFile one = picked[0];
            if (one.Type != AiFileType.Behavior) menu.Items.Add(L.T("Open in its editor"), null, (_, _) => OpenFile(one));
            menu.Items.Add(L.T("Show the file in its folder"), null, (_, _) => Ui.ShowFile(this, one.Path));
            menu.Items.Add(new ToolStripSeparator());
        }
        menu.Items.Add(L.T("Mark as finished"), null, (_, _) => Later(() => ChangeCredits(picked, null, true)));
        menu.Items.Add(L.T("Mark as not finished"), null, (_, _) => Later(() => ChangeCredits(picked, null, false)));
        var made = new ToolStripMenuItem(L.T("How it was made"));
        foreach ((string id, string label) in AiCredits.MadeBy)
        {
            string value = id;
            made.DropDownItems.Add(L.T(label), null, (_, _) => Later(() => ChangeCredits(picked, value, null)));
        }
        menu.Items.Add(made);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(picked.Count == 1 ? L.T("Copy the file name") : L.T("Copy the file names"), null, (_, _) => Clipboard.SetText(string.Join(Environment.NewLine, picked.Select(f => f.Id))));
        menu.Show(screen);
    }
}
