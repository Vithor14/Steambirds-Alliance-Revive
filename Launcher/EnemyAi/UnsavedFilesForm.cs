using SteambirdsAi;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.EnemyAi;

// The files with unsaved changes, shown before anything happens to them (name, kind, folder, new or changed). Save all of the Enemy
// AI tab asks to confirm its list; closing the launcher (or updating it) shows one list with the AI files and the formations, and
// also offers to close without saving.
internal sealed class UnsavedFilesForm : Form
{
    private sealed record Row(string Name, string Kind, string Folder, bool IsNew);

    // closing: the launcher is closing with unsaved files (Save / Don't save / Cancel); otherwise it is Save all (Save / Cancel).
    private UnsavedFilesForm(IReadOnlyList<Row> rows, bool closing)
    {
        Text = closing ? L.T("Unsaved files") : L.T("Save all");
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        ClientSize = new Size(640, 380);
        MinimumSize = new Size(480, 280);
        Padding = new Padding(10);

        string message = closing
            ? L.T("Some files were changed and not saved. Do you want to save them before closing?")
            : L.T("These files will be saved:");
        var caption = new Label { Text = message, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 0, 0, 8) };
        caption.MaximumSize = new Size(620, 0);

        ThemedListView list = Ui.Grid((L.T("Name"), 260), (L.T("Kind"), 100), (L.T("Folder"), 160), (L.T("Status"), 80));
        foreach (Row row in rows)
        {
            var item = new ListViewItem(row.Name);
            item.SubItems.Add(row.Kind);
            item.SubItems.Add(row.Folder.Length == 0 ? "-" : row.Folder);
            item.SubItems.Add(row.IsNew ? L.T("New") : L.T("Changed"));
            list.Items.Add(item);
        }

        var count = new Label
        {
            Text = rows.Count == 1 ? L.T("1 file") : L.F("{0} files", rows.Count),
            AutoSize = true,
            Dock = DockStyle.Bottom,
            Padding = new Padding(0, 6, 0, 0),
            Tag = TextRole.Muted
        };

        ThemedButton save = Ui.Primary(closing ? L.T("Save") : L.T("Save all"));
        save.DialogResult = closing ? DialogResult.Yes : DialogResult.OK;
        ThemedButton cancel = Ui.Button(L.T("Cancel"));
        cancel.DialogResult = DialogResult.Cancel;
        var buttons = new List<Control> { cancel };
        if (closing)
        {
            ThemedButton discard = Ui.Button(L.T("Don't save"));
            discard.DialogResult = DialogResult.No;
            buttons.Add(discard);
        }
        buttons.Add(save);
        FlowLayoutPanel bar = Ui.Flow(buttons.ToArray());
        bar.Dock = DockStyle.Bottom;
        bar.FlowDirection = FlowDirection.RightToLeft;
        bar.Padding = new Padding(0, 8, 0, 0);
        AcceptButton = save;
        CancelButton = cancel;

        Controls.Add(Ui.Framed(list));
        Controls.Add(count);
        Controls.Add(bar);
        Controls.Add(caption);
        Theme.AttachWindow(this);
        ActiveControl = save;
    }

    // Save all of the Enemy AI tab: true = write them.
    public static bool ConfirmSaveAll(IWin32Window? owner, IReadOnlyList<AiDoc> docs)
    {
        using var form = new UnsavedFilesForm(docs.Select(RowOf).ToList(), false);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    // Closing the launcher (a tab that was never opened is null). True = go on closing: nothing is unsaved, everything was saved, or
    // the user chose not to save. False = stay open (cancelled, or a file could not be written).
    public static bool ConfirmClose(IWin32Window? owner, AiTab? ai, FormationTab? formations)
    {
        var rows = new List<Row>();
        if (ai != null) rows.AddRange(ai.Unsaved().Select(RowOf));
        if (formations != null) rows.AddRange(formations.Unsaved().Select(RowOf));
        if (rows.Count == 0) return true;

        DialogResult answer;
        using (var form = new UnsavedFilesForm(rows, true)) answer = form.ShowDialog(owner);
        if (answer == DialogResult.No) return true;
        if (answer != DialogResult.Yes) return false;
        return (ai == null || ai.SaveUnsaved()) && (formations == null || formations.SaveUnsaved());
    }

    private static Row RowOf(AiDoc doc) =>
        new Row(doc.Id, doc.Kind == AiKind.Brain ? L.T("AI") : L.T("Behavior"), doc.Origin, doc.IsNew);

    // The folder is the one Save writes to: the one of the leader unit. A formation with no file yet came from outside (a drop).
    private static Row RowOf(FormationFile file) =>
        new Row(file.Id, L.T("Formation"), FormationOrigins.ForUnit(file.Leader?.Unit ?? ""), file.SourcePath.Length == 0);
}
