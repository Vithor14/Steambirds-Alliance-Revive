using System.Globalization;
using System.Text.Json;
using SteambirdsShared;

namespace SteambirdsLauncher.Editor;

// The picture of one bullet look (bullets\<config>~<palette>~<hue>.png, plugin 1.36.0): the sprite of the bullet config colored
// by the game's shader, drawn at bullet size 1, nose up and centered on the bullet, plus how the client animates it.
internal sealed class BulletPicture
{
    // Null for a look the client does not draw (its "invisible_bullet" sprite).
    public AssetPicture? Picture { get; init; }
    public bool Invisible { get; init; }
    // Degrees a second the sprite turns (counter clockwise), and how much it grows and shrinks, how often.
    public float Spin { get; init; }
    public float Pulse { get; init; }
    public float PulseRate { get; init; }
}

// The frames of one shot effect (fx\<effect>_<frame>.png): muzzle flash, hit sparks or the trail of an element.
internal sealed class EffectStrip
{
    public AssetPicture[] Frames { get; init; } = Array.Empty<AssetPicture>();
    // Seconds each frame lasts.
    public float Step { get; init; } = 0.1f;
    // The particles grow with the size of the bullet (the fire of the client).
    public bool Scales { get; init; }
}

// The shots of the game (Enemy AI simulator): pictures drawn by SteambirdsGameFiles.exe and the look of each gun in
// units_config.txt (Shared\Bullets\BulletArt.cs). An export of an older plugin has neither: the simulator draws plain dots.
internal sealed partial class EditorAssets
{
    private sealed record ShotEntry(double Half, int Frames, float Step, float Spin, float Pulse, float PulseRate, bool Invisible, bool Scales);

    private readonly Dictionary<string, ShotEntry> bulletEntries = new Dictionary<string, ShotEntry>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ShotEntry> effectEntries = new Dictionary<string, ShotEntry>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> bulletHalf = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> frameHalf = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AssetPicture?> bulletImages = new Dictionary<string, AssetPicture?>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, AssetPicture?> frameImages = new Dictionary<string, AssetPicture?>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, BulletPicture?> bulletLooks = new Dictionary<string, BulletPicture?>(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, EffectStrip?> strips = new Dictionary<string, EffectStrip?>(StringComparer.OrdinalIgnoreCase);

    public bool HasBulletPictures => bulletEntries.Count > 0;

    // How far apart the game draws the sprites of a bullet that hits for several (world units at size 1).
    public float BulletSpacing { get; private set; } = 0.3f;

    // The bullet of this look (null when it was not exported).
    public BulletPicture? Bullet(SteambirdsAi.AiBulletLook look)
    {
        string key = BulletArt.Key(look.Config, look.Palette, look.Hue);
        if (bulletLooks.TryGetValue(key, out BulletPicture? ready)) return ready;
        BulletPicture? bullet = null;
        if (bulletEntries.TryGetValue(key, out ShotEntry? entry))
        {
            AssetPicture? picture = entry.Invisible ? null : LoadPicture(bulletImages, bulletHalf, BulletArt.BulletFolder, key, true);
            if (entry.Invisible || picture != null)
                bullet = new BulletPicture
                {
                    Picture = picture, Invisible = entry.Invisible, Spin = entry.Spin, Pulse = entry.Pulse, PulseRate = entry.PulseRate
                };
        }
        bulletLooks[key] = bullet;
        return bullet;
    }

    // The frames of an effect by its name ("muzzle", "spark", "fire", "fireHit", "fire_still"...), null when there are none.
    public EffectStrip? Effect(string name)
    {
        if (strips.TryGetValue(name, out EffectStrip? ready)) return ready;
        EffectStrip? strip = null;
        if (effectEntries.TryGetValue(name, out ShotEntry? entry) && entry.Frames > 0)
        {
            var frames = new List<AssetPicture>();
            for (int i = 0; i < entry.Frames; i++)
            {
                string file = Path.GetFileNameWithoutExtension(BulletArt.FrameFile(name, i));
                AssetPicture? frame = LoadPicture(frameImages, frameHalf, BulletArt.EffectFolder, file, true);
                if (frame != null) frames.Add(frame);
            }
            if (frames.Count == entry.Frames)
                strip = new EffectStrip { Frames = frames.ToArray(), Step = entry.Step, Scales = entry.Scales };
        }
        strips[name] = strip;
        return strip;
    }

    // The "bullets" and "fx" sections of thumbs.json.
    private void ReadShots(JsonElement root)
    {
        ReadEntries(root, BulletArt.BulletFolder, bulletEntries);
        ReadEntries(root, BulletArt.EffectFolder, effectEntries);
        foreach (KeyValuePair<string, ShotEntry> pair in bulletEntries) bulletHalf[pair.Key] = pair.Value.Half;
        foreach (KeyValuePair<string, ShotEntry> pair in effectEntries)
            for (int i = 0; i < pair.Value.Frames; i++)
                frameHalf[Path.GetFileNameWithoutExtension(BulletArt.FrameFile(pair.Key, i))] = pair.Value.Half;
    }

    private static void ReadEntries(JsonElement root, string section, Dictionary<string, ShotEntry> target)
    {
        if (!root.TryGetProperty(section, out JsonElement list) || list.ValueKind != JsonValueKind.Object) return;
        foreach (JsonProperty entry in list.EnumerateObject())
        {
            JsonElement value = entry.Value;
            if (value.ValueKind != JsonValueKind.Object) continue;
            target[entry.Name] = new ShotEntry(Value(value, "half", 1.5), (int)Value(value, "frames", 0), (float)Value(value, "step", 0.1),
                (float)Value(value, "spin", 0), (float)Value(value, "pulse", 0), (float)Value(value, "pulseRate", 0),
                Flag(value, "invisible"), Flag(value, "scales"));
        }

        static double Value(JsonElement value, string name, double fallback) =>
            value.TryGetProperty(name, out JsonElement found) && found.TryGetDouble(out double number) ? number : fallback;

        static bool Flag(JsonElement value, string name) => value.TryGetProperty(name, out JsonElement found) && found.ValueKind == JsonValueKind.True;
    }

    // The "bulletSpacing" line of units_config.txt.
    private bool ReadBulletSpacing(string line)
    {
        if (!line.StartsWith(BulletArt.SpacingLine + "\t", StringComparison.Ordinal)) return false;
        double spacing = ParseNumber(line.Substring(BulletArt.SpacingLine.Length + 1));
        if (spacing > 0) BulletSpacing = (float)spacing;
        return true;
    }

    // The look columns of a "gun" line (null for an older export, or a mount with no bullet).
    private static SteambirdsAi.AiBulletLook? ParseBulletLook(string[] columns)
    {
        if (columns.Length < BulletArt.Columns || columns[BulletArt.ConfigColumn].Length == 0) return null;
        float size = (float)ParseNumber(columns[BulletArt.SizeColumn]);
        return new SteambirdsAi.AiBulletLook
        {
            Config = columns[BulletArt.ConfigColumn],
            Palette = columns[BulletArt.PaletteColumn],
            Hue = columns[BulletArt.HueColumn],
            Size = size > 0f ? size : 1f,
            Element = columns[BulletArt.ElementColumn],
            Flash = columns[BulletArt.FlashColumn].Trim() != "0"
        };
    }
}
