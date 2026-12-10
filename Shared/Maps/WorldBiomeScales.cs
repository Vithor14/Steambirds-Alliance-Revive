namespace SteambirdsShared;

// How big each biome of the open world is, compared with the game (world.json > biomeSizes). 1 is the game's own size.
// The six bands are the elevation rings: beach (City Ruins) in the center, then lowlands, midlands, highlands, mountains
// (Noble Estates) and highmountains (Imperial Palace). The rings still fill the world, so a bigger band takes room from the
// others. The server turns these into land; the launcher only edits the numbers, so both read them here.
public static class WorldBiomeScales
{
    public static readonly string[] Bands = { "beach", "lowlands", "midlands", "highlands", "mountains", "highmountains" };

    public const float Default = 1f;
    public const float Min = 0.25f;
    public const float Max = 4f;

    // Inserted into an older world.json, after biomeScale when that key is already there (NetworkFileKeys).
    public const string Snippet =
@"{
  ""biomeScale"": 2.5,
  // Size of each biome compared with the game (1 = the game's own size). The rings still fill the world, so a bigger
  // biome takes space from the others. beach is City Ruins, then lowlands, midlands, highlands, mountains (Noble Estates)
  // and highmountains (Imperial Palace). The ground, the borders and the spawn sites follow it the next time the world is built.
  ""biomeSizes"": { ""beach"": 1, ""lowlands"": 1, ""midlands"": 1, ""highlands"": 1, ""mountains"": 1, ""highmountains"": 1 }
}";

    // 0 or a missing band is the game's size. Anything else stays inside the slider.
    public static float Of(IReadOnlyDictionary<string, float>? sizes, string band)
    {
        if (!TryGet(sizes, band, out float value) || value <= 0f) return Default;
        return Math.Clamp(value, Min, Max);
    }

    public static bool IsDefault(IReadOnlyDictionary<string, float>? sizes)
    {
        foreach (string band in Bands)
        {
            if (Math.Abs(Of(sizes, band) - Default) > 0.001f) return false;
        }
        return true;
    }

    // One token for the world's signature, so a standby world is built again when a slider moves.
    public static string Signature(IReadOnlyDictionary<string, float>? sizes)
    {
        return string.Join(",", Bands.Select(band => Of(sizes, band).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private static bool TryGet(IReadOnlyDictionary<string, float>? sizes, string band, out float value)
    {
        value = 0f;
        if (sizes == null) return false;
        if (sizes.TryGetValue(band, out value)) return true;
        foreach (KeyValuePair<string, float> pair in sizes)
        {
            if (!pair.Key.Equals(band, StringComparison.OrdinalIgnoreCase)) continue;
            value = pair.Value;
            return true;
        }
        return false;
    }
}
