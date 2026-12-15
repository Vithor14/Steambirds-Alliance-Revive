using System.Globalization;
using SteambirdsLauncher.Core;
using SteambirdsLauncher.UI;

namespace SteambirdsLauncher.Editor;

// The bullet limit of a unit type or of one placed unit, as one choice of three: the one it inherits (no key in the file),
// no limit (-1) or a number of its own. The map file keeps one number, as before.
internal sealed class BulletLimitBox : FlowLayoutPanel
{
    private enum Mode { Several, Inherit, NoLimit, Own }

    private sealed record Choice(Mode Mode, string Text)
    {
        public override string ToString() => Text;
    }

    // What "own number" starts with when nothing better is known.
    private const double Suggested = 10;

    private readonly ThemedComboBox mode;
    private readonly NumberBox number;
    private readonly Label unit;
    private bool loading;

    // The user chose: null = inherit (remove the key), -1 = no limit, else that many bullets a second.
    public event Action<double?>? Chosen;

    public BulletLimitBox()
    {
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        WrapContents = true;
        Margin = new Padding(0);

        mode = new ThemedComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(220), DropDownWidth = LogicalToDeviceUnits(280), Margin = new Padding(0, 1, 6, 1) };
        number = new NumberBox { DecimalPlaces = 1, Minimum = 0.1m, Maximum = 10000m, Increment = 1m, Width = LogicalToDeviceUnits(74), ThousandsSeparator = false, Margin = new Padding(0, 1, 4, 1) };
        unit = Ui.Note("/s");
        unit.Anchor = AnchorStyles.Left;
        unit.Margin = new Padding(0, 0, 0, 0);
        Controls.Add(mode);
        Controls.Add(number);
        Controls.Add(unit);

        mode.SelectedIndexChanged += (_, _) =>
        {
            if (loading || mode.SelectedItem is not Choice choice || choice.Mode == Mode.Several) return;
            number.Visible = unit.Visible = choice.Mode == Mode.Own;
            Chosen?.Invoke(choice.Mode switch
            {
                Mode.Own => (double)number.Value,
                Mode.NoLimit => -1,
                _ => null
            });
        };
        number.ValueChanged += (_, _) => { if (!loading) Chosen?.Invoke((double)number.Value); };
    }

    // What a limit of the file means, in words (0 or less = none).
    public static string Describe(double limit) =>
        limit <= 0 ? L.T("no limit") : L.F("{0}/s", limit.ToString("0.#", CultureInfo.CurrentCulture));

    // Shows the value of the file. "inherited" says what applies with none of its own; "several" = the selected units differ.
    public void Show(string inherited, double? value, bool several)
    {
        loading = true;
        try
        {
            var choices = new List<Choice>();
            if (several) choices.Add(new Choice(Mode.Several, L.T("(several values)")));
            choices.Add(new Choice(Mode.Inherit, L.F("Inherited: {0}", inherited)));
            choices.Add(new Choice(Mode.NoLimit, L.T("No limit")));
            choices.Add(new Choice(Mode.Own, L.T("Its own number")));

            bool same = mode.Items.Count == choices.Count;
            for (int i = 0; same && i < choices.Count; i++) same = choices[i].Equals(mode.Items[i] as Choice);
            if (!same)
            {
                mode.BeginUpdate();
                mode.Items.Clear();
                foreach (Choice choice in choices) mode.Items.Add(choice);
                mode.EndUpdate();
            }

            Mode wanted = several ? Mode.Several : value is null or 0 ? Mode.Inherit : value < 0 ? Mode.NoLimit : Mode.Own;
            mode.SelectedIndex = choices.FindIndex(c => c.Mode == wanted);
            number.Value = (decimal)(value > 0 ? value.Value : Suggested);
            number.Visible = unit.Visible = wanted == Mode.Own;
        }
        finally
        {
            loading = false;
        }
    }
}
