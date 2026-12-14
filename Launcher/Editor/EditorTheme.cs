using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// Colors of the menus and tool strips of the editor. They are read every time something is drawn, so changing the
// launcher theme needs nothing more than a redraw.
internal sealed class EditorColorTable : ProfessionalColorTable
{
    private static Theme.Palette P => Theme.P;

    public EditorColorTable()
    {
        UseSystemColors = false;
    }

    public override Color ToolStripDropDownBackground => P.Input;
    public override Color ImageMarginGradientBegin => P.Input;
    public override Color ImageMarginGradientMiddle => P.Input;
    public override Color ImageMarginGradientEnd => P.Input;
    public override Color MenuBorder => P.Border;
    public override Color MenuItemBorder => P.Selection;
    public override Color MenuItemSelected => P.Selection;
    public override Color MenuItemSelectedGradientBegin => P.Selection;
    public override Color MenuItemSelectedGradientEnd => P.Selection;
    public override Color MenuItemPressedGradientBegin => P.Header;
    public override Color MenuItemPressedGradientMiddle => P.Header;
    public override Color MenuItemPressedGradientEnd => P.Header;
    public override Color MenuStripGradientBegin => P.TabBack;
    public override Color MenuStripGradientEnd => P.TabBack;
    public override Color ToolStripBorder => P.Border;
    public override Color ToolStripGradientBegin => P.TabBack;
    public override Color ToolStripGradientMiddle => P.TabBack;
    public override Color ToolStripGradientEnd => P.TabBack;
    public override Color ToolStripContentPanelGradientBegin => P.Back;
    public override Color ToolStripContentPanelGradientEnd => P.Back;
    public override Color ToolStripPanelGradientBegin => P.Back;
    public override Color ToolStripPanelGradientEnd => P.Back;
    public override Color SeparatorDark => P.Border;
    public override Color SeparatorLight => P.Border;
    public override Color CheckBackground => P.Selection;
    public override Color CheckSelectedBackground => P.Selection;
    public override Color CheckPressedBackground => P.Selection;
    public override Color ButtonSelectedBorder => P.Selection;
    public override Color ButtonSelectedGradientBegin => P.Selection;
    public override Color ButtonSelectedGradientMiddle => P.Selection;
    public override Color ButtonSelectedGradientEnd => P.Selection;
    public override Color ButtonSelectedHighlight => P.Selection;
    public override Color ButtonPressedBorder => P.Selection;
    public override Color ButtonPressedGradientBegin => P.Header;
    public override Color ButtonPressedGradientMiddle => P.Header;
    public override Color ButtonPressedGradientEnd => P.Header;
    public override Color ButtonPressedHighlight => P.Header;
    public override Color ButtonCheckedGradientBegin => P.Header;
    public override Color ButtonCheckedGradientMiddle => P.Header;
    public override Color ButtonCheckedGradientEnd => P.Header;
    public override Color ButtonCheckedHighlight => P.Header;
    public override Color StatusStripGradientBegin => P.TabBack;
    public override Color StatusStripGradientEnd => P.TabBack;
}

// Renderer that makes MenuStrip and its drop-down menus follow the light and dark themes (the launcher's Theme class
// does not reach menus, because the drop-downs are not children of the window).
internal sealed class EditorRenderer : ToolStripProfessionalRenderer
{
    public EditorRenderer() : base(new EditorColorTable())
    {
        RoundedEdges = false;
    }

    // The tag of the main action of a menu bar (Play test): it is drawn as an accent button.
    public static readonly object MainAction = new object();

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // An item tagged with a role (Delete: Bad) is written in that color.
        e.TextColor = !e.Item.Enabled ? Theme.P.Muted : e.Item.Tag == MainAction ? Theme.P.AccentInk
            : e.Item.Tag is TextRole role ? Theme.ColorOf(role) : Theme.P.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item.Tag != MainAction)
        {
            base.OnRenderMenuItemBackground(e);
            return;
        }
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        System.Drawing.Drawing2D.SmoothingMode smoothing = g.SmoothingMode;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var path = Dpi.Rounded(new Rectangle(0, 0, e.Item.Width - 1, e.Item.Height - 1), 4))
        using (var brush = new SolidBrush(e.Item.Pressed ? p.AccentPressed : e.Item.Selected ? p.AccentHover : p.Accent))
            g.FillPath(brush, path);
        g.SmoothingMode = smoothing;
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = e.Item?.Enabled != false ? Theme.P.Text : Theme.P.Muted;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        base.OnRenderItemCheck(e);
    }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown) base.OnRenderToolStripBorder(e);
    }
}

// Button of the tool palette: the tool's icon in its group's color and its name. Drawn by the editor, so it follows the
// theme; the chosen one is tinted with the group's color.
internal sealed class ToolButton : Control
{
    private readonly EditorTool tool;
    private bool hover;
    private bool isChecked;
    private bool available = true;

    public ToolButton(EditorTool tool, string text)
    {
        this.tool = tool;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        Size = new Size(LogicalToDeviceUnits(148), LogicalToDeviceUnits(26));
        Margin = new Padding(2, 1, 2, 1);
        Cursor = Cursors.Hand;
        TabStop = false;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = text;
    }

    public bool Checked
    {
        get => isChecked;
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            Invalidate();
        }
    }

    // False = the tool cannot be used yet (the map lacks something). The button stays enabled for Windows, so its tip
    // still shows (a disabled control gets no mouse messages and no tooltip), but it is drawn faint and does nothing.
    public bool Available
    {
        get => available;
        set
        {
            if (available == value) return;
            available = value;
            Cursor = value ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnClick(EventArgs e)
    {
        if (available) base.OnClick(e);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        Color tone = ToolIcons.Tone(ToolIcons.GroupOf(tool));
        Color back = isChecked ? Theme.Blend(p.Button, tone, 0.3f) : hover && available ? p.ButtonHover : p.Button;
        Color line = isChecked ? tone : hover && available ? p.BorderStrong : p.Border;
        if (!available)
        {
            back = Theme.Blend(p.Back, p.Button, 0.25f);
            line = Theme.Blend(p.Back, p.Border, 0.3f);
        }
        g.Clear(p.Back);
        var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
        Dpi.Smooth(g);
        using (var path = Dpi.Rounded(bounds, Dpi.Px(this, 5)))
        {
            using var brush = new SolidBrush(back);
            g.FillPath(brush, path);
            using var pen = new Pen(line);
            g.DrawPath(pen, path);
        }
        if (isChecked)
        {
            using var bar = new SolidBrush(tone);
            g.FillRectangle(bar, 1, Dpi.Px(this, 5), Dpi.Px(this, 3), Height - Dpi.Px(this, 10));
        }

        int icon = Dpi.Px(this, 16);
        ToolIcons.Draw(g, tool, new Rectangle(Dpi.Px(this, 9), (Height - icon) / 2, icon, icon),
            available ? tone : Theme.Blend(p.Back, tone, 0.35f));
        Color fore = !available ? Theme.Blend(p.Back, p.Muted, 0.5f) : p.Text;
        var textBounds = new Rectangle(Dpi.Px(this, 32), 0, Width - Dpi.Px(this, 36), Height);
        TextRenderer.DrawText(g, Text, Font, textBounds, fore,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

// The name of a group of tools with a mark in the group's color.
internal sealed class ToolGroupHeading : Control, IThemeDrawn
{
    private readonly ToolGroup group;

    public ToolGroupHeading(ToolGroup group, string text)
    {
        this.group = group;
        Text = text;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(LogicalToDeviceUnits(148), LogicalToDeviceUnits(20));
        Margin = new Padding(2, 6, 2, 1);
        AccessibleRole = AccessibleRole.StaticText;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Theme.Palette p = Theme.P;
        Graphics g = e.Graphics;
        g.Clear(p.Back);
        using (var mark = new SolidBrush(ToolIcons.Tone(group))) g.FillRectangle(mark, Dpi.Px(this, 2), Dpi.Px(this, 5), Dpi.Px(this, 3), Height - Dpi.Px(this, 9));
        TextRenderer.DrawText(g, Text, Ui.BoldFont, new Rectangle(Dpi.Px(this, 9), 0, Width - Dpi.Px(this, 10), Height), p.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}
