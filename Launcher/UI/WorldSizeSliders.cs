using System.Globalization;
using System.Text;
using System.Text.Json;
using SteambirdsLauncher.Core;
using SteambirdsShared;

namespace SteambirdsLauncher.UI;

// The world-size slider of Server > Open world > World settings (world.json > sizeScale). 1× is the game's radius of 650.
internal static class WorldScaleSlider
{
    public static SettingEditor? Editor(SettingsSection section, JsoncProperty property)
    {
        string raw = property.RawValue.Trim();
        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal original)) return null;
        int start = (int)Math.Clamp(Math.Round(original * 1000m), 1000, 4000);
        var slider = new ValueSlider
        {
            Minimum = 1000,
            Maximum = 4000,
            Value = start,
            Width = 280,
            Height = 28,
            WidestText = "4.00×",
            Format = value => (value / 1000f).ToString("0.##", CultureInfo.InvariantCulture) + "×"
        };
        SettingEditor editor = SettingEditor.Custom(section, property, slider,
            () => JsoncFile.FormatNumber(slider.Value / 1000m, true),
            () => slider.Value != start,
            fullWidth: false);
        slider.ValueChanged += editor.NotifyChanged;
        return editor;
    }
}

// One slider per biome band (world.json > biomeSizes). 1× is the game's own share of the world. The rings still fill the map,
// so raising one band shrinks the share of the others. The ground, the borders and the spawn sites follow on the next build.
internal sealed class BiomeSizeSliders : UserControl
{
    private const int PercentMin = 25;
    private const int PercentMax = 400;

    private static readonly (string Key, string Label)[] Bands =
    {
        ("beach", "City Ruins"),
        ("lowlands", "Lowlands"),
        ("midlands", "Midlands"),
        ("highlands", "Highlands"),
        ("mountains", "Noble Estates"),
        ("highmountains", "Imperial Palace")
    };

    private readonly ValueSlider[] sliders;
    private bool loading = true;

    public event Action? Changed;

    public BiomeSizeSliders()
    {
        var table = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = Bands.Length,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Top,
            Margin = Padding.Empty
        };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        sliders = new ValueSlider[Bands.Length];
        for (int i = 0; i < Bands.Length; i++)
        {
            table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
            var label = new Label
            {
                Text = L.T(Bands[i].Label),
                AutoSize = false,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Margin = new Padding(0, 0, 8, 0)
            };
            var slider = new ValueSlider
            {
                Minimum = PercentMin,
                Maximum = PercentMax,
                Value = 100,
                Dock = DockStyle.Fill,
                Margin = new Padding(0, 2, 0, 2),
                WidestText = "0.25×",
                Format = value => (value / 100f).ToString("0.##", CultureInfo.InvariantCulture) + "×"
            };
            slider.ValueChanged += () =>
            {
                if (!loading) Changed?.Invoke();
            };
            sliders[i] = slider;
            table.Controls.Add(label, 0, i);
            table.Controls.Add(slider, 1, i);
        }
        table.Dock = DockStyle.Top;
        Controls.Add(table);
        Dock = DockStyle.Top;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        MinimumSize = new Size(220, Bands.Length * 30);
        loading = false;
    }

    public static SettingEditor? Editor(SettingsSection section, JsoncProperty property)
    {
        if (!TryRead(property.RawValue, out Dictionary<string, float> sizes)) return null;
        var fields = new BiomeSizeSliders();
        int[] start = fields.Apply(sizes);
        SettingEditor editor = SettingEditor.Custom(section, property, fields, fields.ToJson, () => !Same(fields.Percents(), start));
        fields.Changed += editor.NotifyChanged;
        return editor;
    }

    // Puts the file's scales on the sliders and returns them, so a later comparison can see what the player moved.
    private int[] Apply(IReadOnlyDictionary<string, float> sizes)
    {
        loading = true;
        for (int i = 0; i < Bands.Length; i++)
            sliders[i].Value = Percent(WorldBiomeScales.Of(sizes, Bands[i].Key));
        loading = false;
        return Percents();
    }

    private int[] Percents()
    {
        var values = new int[sliders.Length];
        for (int i = 0; i < sliders.Length; i++) values[i] = sliders[i].Value;
        return values;
    }

    private string ToJson()
    {
        var text = new StringBuilder("{ ");
        for (int i = 0; i < Bands.Length; i++)
        {
            if (i > 0) text.Append(", ");
            text.Append('"').Append(Bands[i].Key).Append("\": ");
            text.Append((sliders[i].Value / 100f).ToString("0.##", CultureInfo.InvariantCulture));
        }
        text.Append(" }");
        return text.ToString();
    }

    private static int Percent(float scale) => (int)Math.Clamp(Math.Round(scale * 100f), PercentMin, PercentMax);

    private static bool Same(int[] left, int[] right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            if (left[i] != right[i]) return false;
        }
        return true;
    }

    private static bool TryRead(string raw, out Dictionary<string, float> sizes)
    {
        sizes = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using JsonDocument document = JsonDocument.Parse(raw, JsoncFile.ParseOptions);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return false;
            foreach (JsonProperty property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out double number)) continue;
                sizes[property.Name] = (float)number;
            }
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
