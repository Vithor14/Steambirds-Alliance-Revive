using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// Grids and guides in the editor tab: the bar over the top right corner of the map, the panel it opens, the entries of
// the View menu, and keeping them all in step with ViewAids (which the keys of the map change too).
internal sealed partial class MapEditorTab
{
    private ViewAidsBar? aidsBar;
    private ToolStripDropDown? aidsPanel;
    private DateTime aidsPanelClosed;

    private void BuildAidsBar()
    {
        var bar = new ViewAidsBar(ViewAids.Shared, context.ToolTip);
        aidsBar = bar;
        bar.OptionsClicked += ShowAidsPanel;
        canvas.Controls.Add(bar);
        canvas.SizeChanged += (_, _) => PlaceAidsBar();
        ViewAids.Shared.Changed += OnAidsChanged;
        canvas.ApplyAids();
        PlaceAidsBar();
    }

    private void DisposeAidsBar()
    {
        ViewAids.Shared.Changed -= OnAidsChanged;
        aidsPanel?.Dispose();
        aidsPanel = null;
    }

    private void PlaceAidsBar()
    {
        if (aidsBar == null) return;
        int margin = Dpi.Px(this, 8);
        aidsBar.Location = new Point(Math.Max(0, canvas.Width - aidsBar.Width - margin), canvas.RulerInset + margin);
        aidsBar.BringToFront();
    }

    private void OnAidsChanged()
    {
        canvas.ApplyAids();
        PlaceAidsBar();
        aidsBar?.Invalidate();

        // The snap box of the bar over the map shows the same step.
        settingChoices = true;
        snapBox.SelectedIndex = Array.IndexOf(ViewAids.SnapSteps, ViewAids.Shared.SnapStep);
        settingChoices = false;
    }

    // The panel drops under the bar; clicking its button again closes it.
    private void ShowAidsPanel()
    {
        if (aidsBar == null) return;
        // The click that closed the panel (outside of it, on the button) must not open it again.
        if ((DateTime.UtcNow - aidsPanelClosed).TotalMilliseconds < 250) return;

        aidsPanel?.Dispose();
        var panel = new ViewAidsPanel(ViewAids.Shared, canvas, context.ToolTip);
        var drop = new ToolStripDropDown { Renderer = new EditorRenderer(), Padding = new Padding(1), BackColor = Theme.P.Input };
        drop.Items.Add(new ToolStripControlHost(panel) { AutoSize = false, Size = panel.Size, Margin = Padding.Empty, Padding = Padding.Empty });
        drop.Closed += (_, _) =>
        {
            aidsPanelClosed = DateTime.UtcNow;
            if (aidsBar != null) aidsBar.PanelOpen = false;
        };
        aidsPanel = drop;
        aidsBar.PanelOpen = true;
        drop.Show(aidsBar, new Point(aidsBar.Width, aidsBar.Height + Dpi.Px(this, 4)), ToolStripDropDownDirection.BelowLeft);
    }

    private void AddAidsMenu(ToolStripMenuItem view)
    {
        ViewAids aids = ViewAids.Shared;
        var synced = new List<(ToolStripMenuItem Item, Func<bool> Get)>();

        ToolStripMenuItem Switch(string text, string? key, Func<bool> get, Action<bool> set)
        {
            var item = new ToolStripMenuItem(L.T(text)) { ShortcutKeyDisplayString = key };
            item.Click += (_, _) =>
            {
                set(!get());
                aids.Commit();
            };
            synced.Add((item, get));
            return item;
        }

        view.DropDownItems.Add(new ToolStripSeparator());
        view.DropDownItems.Add(Switch("Grid", "G", () => aids.GridOn, v => aids.GridOn = v));
        view.DropDownItems.Add(Switch("Rulers", "R", () => aids.Rulers, v => aids.Rulers = v));
        view.DropDownItems.Add(Switch("My guides", "H", () => aids.UserGuides, v => aids.UserGuides = v));
        view.DropDownItems.Add(Switch("Crosshair", "X", () => aids.Crosshair, v => aids.Crosshair = v));
        view.DropDownItems.Add(Switch("Snapping", null, () => aids.SnapOn, v => aids.SnapOn = v));
        ToolStripMenuItem clear = Item(L.T("Remove all guides"), () => canvas.ClearGuides());
        view.DropDownItems.Add(clear);

        var settings = new ToolStripMenuItem(L.T("Grids and guides"));
        var panel = new ViewAidsPanel(aids, canvas, context.ToolTip);
        if (settings.DropDown is ToolStripDropDownMenu dropDown)
        {
            dropDown.ShowImageMargin = false;
            dropDown.ShowCheckMargin = false;
        }
        settings.DropDownItems.Add(new ToolStripControlHost(panel) { AutoSize = false, Size = panel.Size, Margin = Padding.Empty, Padding = Padding.Empty });
        settings.DropDownOpening += (_, _) => panel.Reload();
        view.DropDownItems.Add(settings);

        view.DropDownOpening += (_, _) =>
        {
            foreach ((ToolStripMenuItem item, Func<bool> get) in synced) item.Checked = get();
            clear.Enabled = canvas.GuideCount > 0;
        };
    }
}
