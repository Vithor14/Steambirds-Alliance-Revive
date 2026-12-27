using System.Text.Json;

namespace SteambirdsLauncher.Editor;

// Pictures of the short effects of the client (instantEffects), drawn by the export plugin 1.47.0 into
// editor-assets\warnings. An older export has none: the picker still lists the names.
internal sealed partial class EditorAssets
{
    private readonly Dictionary<string, double> warningHalf = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> warningLife = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, bool> warningTurns = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AssetPicture?> warningPictures = new Dictionary<string, AssetPicture?>(StringComparer.OrdinalIgnoreCase);

    // How long a warning with no "life" in thumbs.json stays on the unit in the simulator (the striped circles last 1 s).
    public const double DefaultWarningLife = 1.0;

    public bool HasWarningPictures { get; private set; }

    private void ReadWarnings(JsonElement root)
    {
        if (!root.TryGetProperty("warnings", out JsonElement list) || list.ValueKind != JsonValueKind.Object) return;
        foreach (JsonProperty entry in list.EnumerateObject())
        {
            if (entry.Value.ValueKind != JsonValueKind.Object) continue;
            if (entry.Value.TryGetProperty("half", out JsonElement half) && half.TryGetDouble(out double size))
                warningHalf[entry.Name] = size;
            if (entry.Value.TryGetProperty("life", out JsonElement life) && life.TryGetDouble(out double seconds) && seconds > 0)
                warningLife[entry.Name] = seconds;
            if (entry.Value.TryGetProperty("turns", out JsonElement turns) &&
                (turns.ValueKind == JsonValueKind.True || turns.ValueKind == JsonValueKind.False))
                warningTurns[entry.Name] = turns.ValueKind == JsonValueKind.True;
        }
    }

    private void NoteWarningPictures()
    {
        HasWarningPictures = warningHalf.Count > 0 || HasPictureFiles("warnings");
    }

    // Picture of a short effect (instantEffects name, case does not matter). Null when there is none. Its Half is how far
    // the effect reaches from the unit that plays it, in world units, and the picture is centered on that unit.
    public AssetPicture? WarningPicture(string name)
    {
        return LoadPicture(warningPictures, warningHalf, "warnings", name, HasWarningPictures);
    }

    // Seconds the simulator keeps the picture after the effect plays.
    public double WarningLife(string name)
    {
        if (name.Length == 0) return DefaultWarningLife;
        return warningLife.TryGetValue(name, out double life) && life > 0 ? life : DefaultWarningLife;
    }

    // True when the picture turns with the unit, as the game's step does (doesRotateWithUnit).
    public bool WarningTurns(string name)
    {
        if (name.Length == 0) return true;
        return !warningTurns.TryGetValue(name, out bool turns) || turns;
    }
}
