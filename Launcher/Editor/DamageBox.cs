using System.Text.Json.Nodes;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The damage a unit does to the unit it attacks, as one number and what it counts in: points of health or a part of the
// victim's maximum health. The map file keeps "targetDamage" or "targetDamageShare" (a fraction), one of the two.
internal sealed class DamageBox : FlowLayoutPanel
{
    private readonly NumberBox number;
    private readonly ThemedComboBox kind;
    private bool loading;
    private JsonObject? shown;

    // The user changed it: the number as shown (0 = none) and whether it is a percentage of health.
    public event Action<double, bool>? Chosen;

    public DamageBox()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = true;
        Margin = new Padding(0);

        number = new NumberBox { DecimalPlaces = 2, Minimum = 0m, Maximum = 1000000m, Increment = 1m, Width = LogicalToDeviceUnits(90), ThousandsSeparator = false, Margin = new Padding(0, 1, 6, 1) };
        kind = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(140), Margin = new Padding(0, 1, 0, 1) };
        kind.Items.AddRange(new object[] { L.T("points"), L.T("% of its health") });
        Controls.Add(number);
        Controls.Add(kind);

        number.ValueChanged += (_, _) => Raise();
        kind.SelectedIndexChanged += (_, _) => Raise();
    }

    private void Raise()
    {
        if (!loading) Chosen?.Invoke((double)number.Value, kind.SelectedIndex == 1);
    }

    // Shows the damage of this unit type (null = none selected).
    public void Show(JsonObject? type)
    {
        loading = true;
        try
        {
            double share = Json.Num(type, "targetDamageShare");
            double points = Json.Num(type, "targetDamage");
            bool percent = share > 0;
            // With neither set the list keeps what the user picked for this type, so choosing "%" first and typing then works.
            if (percent || points > 0) kind.SelectedIndex = percent ? 1 : 0;
            else if (!ReferenceEquals(type, shown) || kind.SelectedIndex < 0) kind.SelectedIndex = 0;
            shown = type;
            number.Value = (decimal)Math.Clamp(percent ? share * 100 : points, 0, 1000000);
        }
        finally
        {
            loading = false;
        }
    }
}
