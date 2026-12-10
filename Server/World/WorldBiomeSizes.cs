using SteambirdsShared;

// Turns world.json > biomeSizes into the rings of the open world.
//
// What is from the game: each band has an elevation span (beach 92..100, lowlands 72..92, and so on down to highmountains
// 0..18). On the rings layout the elevation falls evenly from the center to the edge of the land, so those spans are the
// band's share of the radius. What is rebuilt: the host's multiplier on each span. The shares are then fitted so the bands
// still meet at the center and at the edge. A multiplier of 1 on every band is the game's own map, and that path is left
// untouched (WorldRings keeps reading the elevation).
public static class WorldBiomeSizes
{
    // Elevation span of each band when the game data has not been read yet. The same numbers as the config (they add up to 100).
    private static readonly float[] Fallback = { 8f, 20f, 21f, 20f, 13f, 18f };

    // The span of each band, from the regions of the game (every variant of a band shares one span).
    public static float[] GameWidths()
    {
        var width = new float[WorldBiomeScales.Bands.Length];
        if (WorldData.Ready)
        {
            foreach (WorldData.Region region in WorldData.LandRegions())
            {
                int index = BandIndex(region.Base);
                if (index < 0) continue;
                float span = region.MaxElevation - region.MinElevation;
                if (span > width[index]) width[index] = span;
            }
        }
        for (int i = 0; i < width.Length; i++)
        {
            if (width[i] <= 0f) width[i] = Fallback[i];
        }
        return width;
    }

    // Outer radius of each band, from the center outward, in world units. The last one is the land limit.
    public static float[] OuterRadii(float landLimit, IReadOnlyDictionary<string, float>? sizes)
    {
        float[] game = GameWidths();
        var width = new float[game.Length];
        float sum = 0f;
        for (int i = 0; i < game.Length; i++)
        {
            width[i] = Math.Max(0.01f, game[i]) * WorldBiomeScales.Of(sizes, WorldBiomeScales.Bands[i]);
            sum += width[i];
        }
        var outer = new float[width.Length];
        float covered = 0f;
        for (int i = 0; i < width.Length; i++)
        {
            covered += width[i];
            outer[i] = landLimit * covered / sum;
        }
        return outer;
    }

    // The band a distance from the center falls in. A point exactly on a border stays in the inner band, matching the game's
    // elevation test (a band includes its inner edge and not its outer one, and the beach includes elevation 92).
    public static string BandAt(float distance, float[] outer)
    {
        for (int i = 0; i < outer.Length; i++)
        {
            if (distance <= outer[i] || i == outer.Length - 1) return WorldBiomeScales.Bands[i];
        }
        return WorldBiomeScales.Bands[WorldBiomeScales.Bands.Length - 1];
    }

    // The variants of one band (lowlands, lowlands2, lowlands3), center outward, in the game's order.
    public static List<WorldData.Region> RegionsOf(string band)
    {
        return WorldData.LandRegions().Where(region => region.Base.Equals(band, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private static int BandIndex(string band)
    {
        string[] bands = WorldBiomeScales.Bands;
        for (int i = 0; i < bands.Length; i++)
        {
            if (bands[i].Equals(band, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }
}
