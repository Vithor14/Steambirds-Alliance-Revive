using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// Tools > Import fields: what the clipboard holds (MapFieldTransfer), a box for each list to bring in and whether the copy is added to what
// the map has or replaces it.
internal sealed class ImportFieldsDialog : Form
{
    private readonly List<(TransferSection Section, ThemedCheckBox Box)> boxes = new List<(TransferSection, ThemedCheckBox)>();
    private readonly RadioButton addRadio;
    private readonly RadioButton replaceRadio;
    private readonly ThemedButton importButton;

    public ImportFieldsDialog(CopiedFields copied, MapDocument target)
    {
        Text = L.T("Import fields");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Padding = new Padding(10);

        Label header = Ui.Wrapping(copied.From.Length > 0
            ? L.F("Fields copied from the map \"{0}\". Pick what to bring into this map.", copied.From)
            : L.T("Fields copied from another map. Pick what to bring into this map."), 560, false);
        addRadio = new RadioButton
        {
            Text = L.T("Add: keep what this map has, and leave out the entries it already has."),
            AutoSize = true,
            Checked = true,
            Margin = new Padding(3, 6, 3, 2)
        };
        replaceRadio = new RadioButton
        {
            Text = L.T("Replace: the lists picked below become the copied ones (Undo brings the old ones back)."),
            AutoSize = true,
            Margin = new Padding(3, 2, 3, 6)
        };

        var top = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Margin = new Padding(0)
        };
        top.Controls.Add(header);
        top.Controls.Add(addRadio);
        top.Controls.Add(replaceRadio);

        var list = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(2)
        };
        foreach ((TransferSection section, JsonNode node) in copied.Sections)
        {
            int inMap = MapFieldTransfer.Count(MapFieldTransfer.Read(target.Root, section));
            var box = new ThemedCheckBox
            {
                Text = L.F("{0}   ({1} copied, {2} in this map)", L.T(section.Title), MapFieldTransfer.Count(node), inMap),
                Checked = true
            };
            box.CheckedChanged += (_, _) => UpdateImportButton();
            boxes.Add((section, box));
            list.Controls.Add(box);
        }

        ThemedButton all = Ui.Quiet(L.T("Select all"), (_, _) => SetAll(true));
        ThemedButton none = Ui.Quiet(L.T("Select none"), (_, _) => SetAll(false));
        importButton = Ui.Primary(L.T("Import"), (_, _) => DialogResult = DialogResult.OK);
        ThemedButton cancel = Ui.Button(L.T("Cancel"), (_, _) => DialogResult = DialogResult.Cancel);
        AcceptButton = importButton;
        CancelButton = cancel;

        FlowLayoutPanel buttons = Ui.Flow(all, none);
        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, ColumnCount = 2, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = new Padding(0) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.Controls.Add(buttons, 0, 0);
        bottom.Controls.Add(Ui.Flow(importButton, cancel), 1, 0);

        Controls.Add(list);
        Controls.Add(bottom);
        Controls.Add(top);

        ClientSize = new Size(600, 480);
        UpdateImportButton();
        Theme.AttachWindow(this);
    }

    // The ids of the lists that are ticked.
    public HashSet<string> Chosen => boxes.Where(b => b.Box.Checked).Select(b => b.Section.Id).ToHashSet();

    public bool Replace => replaceRadio.Checked;

    private void SetAll(bool on)
    {
        foreach ((TransferSection _, ThemedCheckBox box) in boxes) box.Checked = on;
    }

    private void UpdateImportButton() => importButton.Enabled = boxes.Any(b => b.Box.Checked);
}
