namespace SteambirdsLauncher.UI;

// What an empty list or panel says instead of a gray form: an icon, a short title, what goes here, and the buttons that make
// the first one. It centers itself in the room it gets.
internal sealed class EmptyState : TableLayoutPanel
{
    private readonly Label text;

    public EmptyState(string glyph, string title, string explanation, params Control[] actions)
    {
        ColumnCount = 1;
        RowCount = 6;
        AutoScroll = true;
        Padding = new Padding(12);
        ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        for (int i = 0; i < 4; i++) RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 60));

        if (Icons.Available)
        {
            var icon = new Label { Text = glyph, AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(0, 0, 0, 4), UseMnemonic = false };
            icon.Font = new Font("Segoe MDL2 Assets", 22f);
            Ui.SetRole(icon, TextRole.Muted);
            Controls.Add(icon, 0, 1);
        }
        Label head = Ui.Heading(title);
        head.AutoSize = true;
        head.Anchor = AnchorStyles.None;
        Controls.Add(head, 0, 2);
        text = new Label
        {
            Text = explanation,
            AutoSize = true,
            Anchor = AnchorStyles.None,
            TextAlign = ContentAlignment.TopCenter,
            Margin = new Padding(0, 2, 0, 10),
            UseMnemonic = false
        };
        Ui.SetRole(text, TextRole.Muted);
        Controls.Add(text, 0, 3);
        var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Anchor = AnchorStyles.None, WrapContents = false, Margin = new Padding(0) };
        row.Controls.AddRange(actions);
        Controls.Add(row, 0, 4);
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (text == null) return;
        int width = Math.Max(160, Math.Min(Width - LogicalToDeviceUnits(48), LogicalToDeviceUnits(440)));
        if (text.MaximumSize.Width != width) text.MaximumSize = new Size(width, 0);
    }
}
