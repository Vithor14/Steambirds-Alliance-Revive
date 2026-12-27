using System.Drawing.Drawing2D;
using SteambirdsAi;
using SteambirdsLauncher.Core.GameData;
using SteambirdsLauncher.Editor;
using SteambirdsShared;

namespace SteambirdsLauncher.EnemyAi;

// The looks the simulator draws on a unit besides its art: the looping visual effect (the state's effect, or the shield look
// while the shield is up) at the size of the exported picture, and the engine plume of the current state. The plume uses the
// particle systems of the game (darkSmoke, darkSmokeSlow): size, life, speed, color and how often a puff is left.
internal sealed class AiSimLooks
{
    // Mesh of the smoke puffs (cloud1..3): about this wide at particle size 1. startSize scales it.
    private const float MeshWidth = 1.99f;
    private const int MaxPuffs = 800;

    private readonly List<Puff> puffs = new List<Puff>();
    private readonly Dictionary<EmitterKey, Emitter> emitters = new Dictionary<EmitterKey, Emitter>();
    private double lastTime = -1;
    private int serial;

    private sealed class Puff
    {
        public float X, Y, VX, VY;
        public double Born;
        public float Life, Size, Spin, SpinRate;
        public Color Tint;
        public bool Slow;
    }

    private sealed class Emitter
    {
        public float LastX, LastY;
        public double NextTime;
        public bool Placed;
    }

    private readonly record struct EmitterKey(AiSimUnit Unit, string Plume, int Mount);

    public void Clear()
    {
        puffs.Clear();
        emitters.Clear();
        lastTime = -1;
        serial = 0;
    }

    // Leaves new puffs and moves the ones already out. Called before the arena is drawn.
    public void Advance(AiSim sim)
    {
        if (sim.Time + 1e-6 < lastTime) Clear();
        float dt = lastTime < 0 ? 0f : (float)Math.Max(0, sim.Time - lastTime);
        lastTime = sim.Time;

        if (dt > 0f)
        {
            foreach (Puff puff in puffs)
            {
                puff.X += puff.VX * dt;
                puff.Y += puff.VY * dt;
                puff.Spin += puff.SpinRate * dt;
            }
        }
        puffs.RemoveAll(puff => sim.Time - puff.Born >= puff.Life);

        var live = new HashSet<EmitterKey>();
        foreach (AiSimUnit unit in sim.Units)
        {
            string plume = unit.Trail;
            if (plume.Length == 0 || unit.Dead) continue;
            List<(float X, float Y)> mounts = Mounts(unit.Unit.Name, plume);
            for (int i = 0; i < mounts.Count; i++)
            {
                var key = new EmitterKey(unit, plume, i);
                live.Add(key);
                PointF at = MountWorld(unit, mounts[i].X, mounts[i].Y);
                if (!emitters.TryGetValue(key, out Emitter? emitter))
                {
                    emitter = new Emitter();
                    emitters[key] = emitter;
                }
                Emit(plume, emitter, at.X, at.Y, sim.Time);
            }
        }

        if (emitters.Count > live.Count)
        {
            foreach (EmitterKey key in emitters.Keys.Where(key => !live.Contains(key)).ToList())
                emitters.Remove(key);
        }
    }

    // Behind the units: the puffs already left stay where they were born.
    public void DrawTrails(Graphics g, Func<float, float, PointF> screen, float zoom, double now)
    {
        foreach (Puff puff in puffs)
        {
            float age = (float)(now - puff.Born);
            if (age < 0f || age >= puff.Life) continue;
            float t = age / puff.Life;
            // Full width of the smoke mesh at this particle size. The size curve shrinks it to nothing at the end of the life.
            float diameter = puff.Size * MeshWidth * SizeCurve(t) * zoom;
            if (diameter < 1.2f) continue;
            PointF at = screen(puff.X, puff.Y);
            Color color = Shade(puff, t);
            GraphicsState state = g.Save();
            g.TranslateTransform(at.X, at.Y);
            g.RotateTransform(puff.Spin);
            // Soft cloud at the mesh size: a faint rim and a denser middle. The texture of the material is a white square, so the mesh is the shape.
            using (var rim = new SolidBrush(Color.FromArgb(70, color)))
                g.FillEllipse(rim, -diameter * 0.5f, -diameter * 0.42f, diameter, diameter * 0.84f);
            using (var mid = new SolidBrush(Color.FromArgb(150, color)))
                g.FillEllipse(mid, -diameter * 0.34f, -diameter * 0.28f, diameter * 0.68f, diameter * 0.56f);
            using (var core = new SolidBrush(Color.FromArgb(210, color)))
                g.FillEllipse(core, -diameter * 0.18f, -diameter * 0.15f, diameter * 0.36f, diameter * 0.30f);
            g.Restore(state);
        }
    }

    // The picture of a looping effect, centered on the unit and turned with it, at the half the export measured.
    // False when there is no picture: the caller can keep a plain mark.
    public bool DrawEffect(Graphics g, string name, PointF at, float rot, float zoom)
    {
        if (name.Length == 0 || name.Equals("none", StringComparison.OrdinalIgnoreCase)) return false;
        AssetPicture? picture = EditorAssets.Current.EffectPicture(name);
        if (picture == null) return false;
        float half = (float)(picture.Half * zoom);
        if (half < 0.5f || half > 4000f) return false;
        GraphicsState state = g.Save();
        g.TranslateTransform(at.X, at.Y);
        g.RotateTransform(rot);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(picture.Image, -half, -half, half * 2f, half * 2f);
        g.Restore(state);
        return true;
    }

    // The picture of a short warning (or repeated) effect, centered on "at" and turned with the unit when the game turns it.
    public bool DrawWarning(Graphics g, string name, PointF at, float rot, float zoom)
    {
        if (name.Length == 0) return false;
        AssetPicture? picture = EditorAssets.Current.WarningPicture(name);
        if (picture == null) return false;
        float half = (float)(picture.Half * zoom);
        if (half < 0.5f || half > 4000f) return false;
        GraphicsState state = g.Save();
        g.TranslateTransform(at.X, at.Y);
        if (EditorAssets.Current.WarningTurns(name)) g.RotateTransform(rot);
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(picture.Image, -half, -half, half * 2f, half * 2f);
        g.Restore(state);
        return true;
    }

    // True while the picture of a short effect played at "playedAt" is still on the unit.
    public static bool WarningVisible(string name, double playedAt, double now)
    {
        if (name.Length == 0 || playedAt < 0) return false;
        return now + 1e-6 >= playedAt && now - playedAt < EditorAssets.Current.WarningLife(name);
    }

    private void Emit(string plume, Emitter emitter, float x, float y, double now)
    {
        bool slow = plume == EngineTrails.DarkSmokeSlow;
        if (!emitter.Placed)
        {
            emitter.LastX = x;
            emitter.LastY = y;
            emitter.NextTime = now;
            emitter.Placed = true;
            // A plume emitted by time starts at once. One emitted by distance waits until the mount has moved.
            if (!slow) return;
        }

        if (slow)
        {
            const float step = 1f / 12f;
            while (now + 1e-4 >= emitter.NextTime)
            {
                Born(true, x, y, emitter.NextTime);
                emitter.NextTime += step;
            }
            emitter.LastX = x;
            emitter.LastY = y;
            return;
        }

        const float spacing = 0.1f;
        float dx = x - emitter.LastX;
        float dy = y - emitter.LastY;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < spacing) return;
        float ux = dx / dist;
        float uy = dy / dist;
        float walked = 0f;
        while (walked + spacing <= dist + 1e-4f && puffs.Count < MaxPuffs)
        {
            walked += spacing;
            Born(false, emitter.LastX + ux * walked, emitter.LastY + uy * walked, now);
        }
        emitter.LastX += ux * walked;
        emitter.LastY += uy * walked;
    }

    private void Born(bool slow, float x, float y, double now)
    {
        if (puffs.Count >= MaxPuffs) puffs.RemoveAt(0);
        serial++;
        float u = Hash(serial, 1);
        float v = Hash(serial, 2);
        float w = Hash(serial, 3);
        float life = slow ? 0.9f + u * 0.1f : 0.5f + u * 0.1f;
        float speed = slow ? 1f + v * 0.5f : 0.5f + v * 0.25f;
        float angle = w * MathF.PI * 2f;
        // startColor of both plumes, between the two gray-violets of the particle system.
        float mix = Hash(serial, 4);
        int r = (int)MathF.Round(255f * (0.349f + mix * (0.490f - 0.349f)));
        int gch = (int)MathF.Round(255f * (0.333f + mix * (0.467f - 0.333f)));
        int b = (int)MathF.Round(255f * (0.435f + mix * (0.506f - 0.435f)));
        puffs.Add(new Puff
        {
            X = x,
            Y = y,
            VX = MathF.Cos(angle) * speed,
            VY = MathF.Sin(angle) * speed,
            Born = now,
            Life = life,
            Size = 0.1f + Hash(serial, 5) * 0.1f,
            Spin = Hash(serial, 6) * 360f,
            SpinRate = (Hash(serial, 7) - 0.5f) * 30f,
            Tint = Color.FromArgb(255, r, gch, b),
            Slow = slow
        });
    }

    // Size over lifetime of both plumes: 0.5 at birth, 1 at 20%, 0.3 at 80%, 0 at the end.
    private static float SizeCurve(float t)
    {
        if (t <= 0.2f) return 0.5f + (t / 0.2f) * 0.5f;
        if (t <= 0.8f) return 1f - ((t - 0.2f) / 0.6f) * 0.7f;
        return 0.3f * (1f - (t - 0.8f) / 0.2f);
    }

    private static Color Shade(Puff puff, float t)
    {
        // The particle gradient has two color keys and two alpha keys, both alpha 1: the puff goes out by shrinking.
        Color over = puff.Slow ? SlowColor(t) : SmokeColor(t);
        int r = puff.Tint.R * over.R / 255;
        int g = puff.Tint.G * over.G / 255;
        int b = puff.Tint.B * over.B / 255;
        // DamageSmokeMeshFlat adds a gray emission of about 0.45. Without it the product of the two dark colors is nearly black on the simulator grid.
        const int emission = 78;
        return Color.FromArgb(255, Math.Clamp(r + emission, 0, 255), Math.Clamp(g + emission, 0, 255), Math.Clamp(b + emission, 0, 255));
    }

    private static Color SmokeColor(float t)
    {
        float u = Math.Clamp((t - 0.018f) / (0.918f - 0.018f), 0f, 1f);
        return Lerp(Color.FromArgb(30, 31, 32), Color.FromArgb(152, 145, 125), u);
    }

    private static Color SlowColor(float t)
    {
        float u = Math.Clamp(t / 0.909f, 0f, 1f);
        return Lerp(Color.FromArgb(49, 51, 53), Color.FromArgb(131, 127, 108), u);
    }

    private static Color Lerp(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    private static List<(float X, float Y)> Mounts(string unit, string plume)
    {
        var found = new List<(float X, float Y)>();
        foreach (GameConfig.EngineMount mount in EditorAssets.EngineMountsOf(unit))
        {
            if (!string.Equals(mount.Name, plume, StringComparison.OrdinalIgnoreCase)) continue;
            found.Add((mount.X, mount.Y));
        }
        // A unit the game gives no mount of this plume gets one point behind it, as the plugin does.
        if (found.Count == 0) found.Add((0f, -1f));
        return found;
    }

    // Local mount (x right, y ahead) turned with the unit. Angle 0 faces +Y, clockwise.
    private static PointF MountWorld(AiSimUnit unit, float localX, float localY)
    {
        float radians = unit.Rot * MathF.PI / 180f;
        float forwardX = MathF.Sin(radians);
        float forwardY = MathF.Cos(radians);
        float rightX = forwardY;
        float rightY = -forwardX;
        return new PointF(unit.X + rightX * localX + forwardX * localY, unit.Y + rightY * localX + forwardY * localY);
    }

    private static float Hash(int n, int salt)
    {
        unchecked
        {
            int h = n * 374761393 + salt * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }
}
