using System.Globalization;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;
using SteambirdsShared;

namespace SteambirdsLauncher.Editor;

// The plane upgrades of the test loadout: one level selector per upgrade, and under the name the percent (or the flat
// points) that level adds to each stat. The cap is the plane's. Upgrades that change the same stat share it, so a
// selector only rises as far as the others have left. The numbers are UpgradeStack, the same rule the test server applies.
internal sealed class LoadoutUpgradePanel : UserControl
{
    private sealed class Row : Panel
    {
        public UpgradeStack.Upgrade Upgrade { get; }
        public Label NameLabel { get; }
        public Label DetailLabel { get; }
        public NumberBox Level { get; }

        public Row(UpgradeStack.Upgrade upgrade)
        {
            Upgrade = upgrade;
            NameLabel = new Label { AutoSize = false, AutoEllipsis = true, Font = Theme.Heading(10f) };
            NameLabel.Text = upgrade.Name;
            DetailLabel = new Label { AutoSize = false };
            Theme.SetRole(DetailLabel, TextRole.Muted);
            Level = new NumberBox { Minimum = 0, Maximum = 0, Increment = 1, DecimalPlaces = 0, Width = 110 };
            Controls.Add(NameLabel);
            Controls.Add(DetailLabel);
            Controls.Add(Level);
        }

        public int Preferred(int width)
        {
            int textWidth = Math.Max(80, width - Level.Width - 24);
            Size size = TextRenderer.MeasureText(DetailLabel.Text, DetailLabel.Font, new Size(textWidth, 400),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int height = 8 + NameLabel.PreferredHeight + 2 + Math.Max(18, size.Height) + 8;
            return Math.Max(height, Level.Height + 16);
        }

        public void Arrange(int width)
        {
            int textWidth = Math.Max(80, width - Level.Width - 24);
            NameLabel.SetBounds(8, 6, textWidth, NameLabel.PreferredHeight);
            int detailTop = NameLabel.Bottom + 2;
            DetailLabel.SetBounds(8, detailTop, textWidth, Math.Max(18, Height - detailTop - 6));
            Level.Location = new Point(width - Level.Width - 8, Math.Max(6, (Height - Level.Height) / 2));
        }
    }

    private readonly IReadOnlyList<UpgradeStack.Upgrade> upgrades;
    private readonly List<Row> rows = new List<Row>();
    private readonly Panel scroll;
    private readonly Panel content;
    private readonly Dictionary<string, int> levels = new Dictionary<string, int>(StringComparer.Ordinal);
    private Func<string, int> cap = _ => PlaneClassFallback;
    private bool filling;

    public event Action? LevelsChanged;

    public LoadoutUpgradePanel(IReadOnlyList<UpgradeStack.Upgrade> upgrades)
    {
        this.upgrades = upgrades;
        var hint = Ui.Wrapping(L.T("The level of each plane upgrade, and what that level does. A percent is how the game stacks it. A flat bonus is points, not a percent. Upgrades that change the same stat share its cap, so one of them can only rise after the other comes down."), 640, gray: true);
        hint.Dock = DockStyle.Top;
        FlowLayoutPanel buttons = Ui.WrapFlow(
            Ui.Button(L.T("All at the cap"), (_, _) => Show(UpgradeStack.LegacyLevels(upgrades, true, true, cap), true)),
            Ui.Button(L.T("Clear levels"), (_, _) => Show(new Dictionary<string, int>(), true)));
        buttons.Dock = DockStyle.Top;
        buttons.Padding = new Padding(0, 0, 0, 6);

        content = new Panel();
        scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(content);
        scroll.Resize += (_, _) => LayoutRows();
        foreach (UpgradeStack.Upgrade upgrade in upgrades)
        {
            var row = new Row(upgrade);
            row.Level.ValueChanged += (_, _) => OnLevel(row);
            rows.Add(row);
            content.Controls.Add(row);
            levels[upgrade.Id] = 0;
        }
        if (rows.Count == 0)
        {
            var empty = new Label
            {
                Text = L.T("No plane upgrades were listed. Build the server and the launcher together, then open this window again."),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter
            };
            Theme.SetRole(empty, TextRole.Muted);
            scroll.Controls.Add(empty);
        }
        Controls.Add(scroll);
        Controls.Add(buttons);
        Controls.Add(hint);
    }

    private const int PlaneClassFallback = 50;

    // The levels to show for this plane. A saved "upgrades" object is those levels; otherwise the older switches.
    public void Bind(Func<string, int> capOf, MapTestLoadoutFile.Loadout loadout)
    {
        cap = capOf;
        IReadOnlyDictionary<string, int> requested = loadout.HasUpgradeLevels
            ? loadout.UpgradeLevels
            : UpgradeStack.LegacyRequest(upgrades, loadout.GodItems, loadout.MaxUpgrades, cap);
        Show(UpgradeStack.Resolve(upgrades, requested, cap), false);
    }

    // The plane changed. Levels that were "all at the cap" follow the new cap; anything else is clamped to it.
    public void UseClass(Func<string, int> capOf)
    {
        bool factory = IsFactoryDefault();
        cap = capOf;
        Show(factory ? UpgradeStack.LegacyLevels(upgrades, true, true, cap) : UpgradeStack.Resolve(upgrades, levels, cap), true);
    }

    public void FocusFirst()
    {
        if (rows.Count > 0) rows[0].Level.Focus();
    }

    public bool IsFactoryDefault()
    {
        Dictionary<string, int> expected = UpgradeStack.LegacyLevels(upgrades, true, true, cap);
        foreach (UpgradeStack.Upgrade upgrade in upgrades)
        {
            int level = LevelOf(upgrade.Id);
            int want = expected.TryGetValue(upgrade.Id, out int n) ? n : 0;
            if (level != want) return false;
        }
        return true;
    }

    public bool IsEmpty => upgrades.All(u => LevelOf(u.Id) == 0);

    public IReadOnlyDictionary<string, int> Levels => levels;

    // One line for the card: the first few totals, such as "+50% Damage · +200% Fire Damage".
    public string Summary()
    {
        var parts = new List<string>();
        foreach (UpgradeStack.Upgrade upgrade in upgrades)
        {
            int level = LevelOf(upgrade.Id);
            if (level <= 0) continue;
            foreach (UpgradeStack.Stat stat in upgrade.Stats)
            {
                if (parts.Count >= 3) return string.Join(" · ", parts);
                parts.Add(Short(stat, level));
            }
        }
        return string.Join(" · ", parts);
    }

    private void OnLevel(Row row)
    {
        if (filling) return;
        levels[row.Upgrade.Id] = Math.Max(0, (int)row.Level.Value);
        Show(UpgradeStack.Resolve(upgrades, levels, cap), true);
    }

    private void Show(IReadOnlyDictionary<string, int> resolved, bool notify)
    {
        filling = true;
        foreach (UpgradeStack.Upgrade upgrade in upgrades)
            levels[upgrade.Id] = resolved.TryGetValue(upgrade.Id, out int level) ? level : 0;
        foreach (Row row in rows) Refresh(row);
        filling = false;
        LayoutRows();
        if (notify) LevelsChanged?.Invoke();
    }

    private void Refresh(Row row)
    {
        int level = LevelOf(row.Upgrade.Id);
        int room = UpgradeStack.Room(row.Upgrade, upgrades, levels, cap);
        int alone = UpgradeStack.OwnCap(row.Upgrade, cap);
        if (row.Level.Maximum < level) row.Level.Maximum = level;
        row.Level.Value = level;
        row.Level.Maximum = Math.Max(level, room);
        row.Level.Minimum = 0;
        var lines = new List<string>();
        if (row.Upgrade.Stats.Count == 0) lines.Add(L.T("This upgrade changes no stat."));
        foreach (UpgradeStack.Stat stat in row.Upgrade.Stats) lines.Add(Describe(stat, level));
        if (room < alone)
        {
            lines.Add(room <= level
                ? L.T("No room left in this stat's cap.")
                : L.F("Cap shared, {0} left.", room - level));
        }
        row.DetailLabel.Text = string.Join("\n", lines);
    }

    private static string Describe(UpgradeStack.Stat stat, int level)
    {
        string name = stat.Name.Length > 0 ? stat.Name : stat.Id;
        if (stat.Math == UpgradeStack.MathMultiply)
        {
            string each = SignedPercent(stat.Amount - 1d);
            string total = SignedPercent(UpgradeStack.MultiplyFraction(stat.Amount, level));
            bool compound = stat.Amount > 0f && stat.Amount <= 1f;
            return compound
                ? L.F("{0} {1} each level, compounding · {2} at {3}", name, each, total, level)
                : L.F("{0} {1} each level · {2} at {3}", name, each, total, level);
        }
        return L.F("{0} {1} each level · {2} at {3}", name, SignedPoints(stat.Amount), SignedPoints(UpgradeStack.FlatTotal(stat.Amount, level)), level);
    }

    private static string Short(UpgradeStack.Stat stat, int level)
    {
        string name = stat.Name.Length > 0 ? stat.Name : stat.Id;
        if (stat.Math == UpgradeStack.MathMultiply) return name + " " + SignedPercent(UpgradeStack.MultiplyFraction(stat.Amount, level));
        return name + " " + SignedPoints(UpgradeStack.FlatTotal(stat.Amount, level));
    }

    private static string SignedPercent(double fraction)
    {
        double pct = Math.Round(fraction * 100d, 1, MidpointRounding.AwayFromZero);
        bool whole = Math.Abs(pct - Math.Round(pct)) < 0.05;
        string number = whole ? Math.Round(pct).ToString("0", CultureInfo.CurrentCulture) : pct.ToString("0.0", CultureInfo.CurrentCulture);
        return pct > 0 ? "+" + number + "%" : number + "%";
    }

    private static string SignedPoints(double amount)
    {
        double rounded = Math.Round(amount, 1, MidpointRounding.AwayFromZero);
        bool whole = Math.Abs(rounded - Math.Round(rounded)) < 0.05;
        string number = whole ? Math.Round(rounded).ToString("0", CultureInfo.CurrentCulture) : rounded.ToString("0.0", CultureInfo.CurrentCulture);
        return rounded > 0 ? "+" + number : number;
    }

    private int LevelOf(string id) => levels.TryGetValue(id, out int level) ? level : 0;

    private void LayoutRows()
    {
        if (scroll.ClientSize.Width < 40) return;
        int width = Math.Max(200, scroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth);
        int y = 0;
        foreach (Row row in rows)
        {
            int height = row.Preferred(width);
            row.Bounds = new Rectangle(0, y, width, height);
            row.Arrange(width);
            y += height + 4;
        }
        content.Size = new Size(width, Math.Max(y, 1));
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        LayoutRows();
    }
}
