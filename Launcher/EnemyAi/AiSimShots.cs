using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using SteambirdsAi;
using SteambirdsLauncher.Editor;
using SteambirdsLauncher.UI;
using SteambirdsShared;

namespace SteambirdsLauncher.EnemyAi;

// The shots of the simulator drawn as the game draws them (BulletScript): the sprite of the bullet config colored by its
// palette and hue, spinning and pulsing as the config says, side by side when a type's damage multiplier makes one bullet
// count for several; the particles of its element behind it; the flash at the gun; the sparks of a hit; and the short fade
// at the end of its life. The pictures come from the player's own game files (EditorAssets, plugin 1.36.0). Not drawn here:
// the sounds, and the skins a player's plane may put on its own shots.
internal sealed class AiSimShots : IDisposable
{
    // A picture cut to what is drawn, and where that sits next to the point it is centered on (world units, y down).
    private sealed record Cut(Bitmap Image, RectangleF Box);

    // BulletScript.playAnimations: a bullet that ends fades out over this.
    private const float FadeSeconds = 0.1f;
    // The particles a trail already left stay a moment after their bullet is gone.
    private const float TrailFadeSeconds = 0.4f;
    // Slower than this a bullet counts as staying put (its trail is the one drawn for that).
    private const float StillSpeed = 1f;
    // Seconds after firing until a trail is drawn whole: it grows behind the new bullet.
    private const float TrailGrowSeconds = 1f;
    private const int MaxScaled = 1200;
    // A bullet is never smaller than this on screen (its longest side): zoomed out, the game's size would hide some.
    private const float MinBulletPixels = 8f;

    private readonly Dictionary<AssetPicture, Cut?> cuts = new Dictionary<AssetPicture, Cut?>();
    private readonly Dictionary<(Bitmap, int, int), Bitmap> scaled = new Dictionary<(Bitmap, int, int), Bitmap>();

    public void Dispose()
    {
        foreach (Cut? cut in cuts.Values) cut?.Image.Dispose();
        foreach (Bitmap bitmap in scaled.Values) bitmap.Dispose();
        cuts.Clear();
        scaled.Clear();
    }

    // Under the bullets: the particles of the element.
    public void DrawTrails(Graphics g, AiSim sim, Func<float, float, PointF> screen, float zoom)
    {
        foreach (AiSimBullet b in sim.Bullets) Trail(g, sim, b, screen(b.X, b.Y), zoom, 1f);
        foreach (AiSimFx fx in sim.Effects)
        {
            if (fx.Kind == AiSimFxKind.Muzzle) continue;
            float left = 1f - (float)(sim.Time - fx.Born) / TrailFadeSeconds;
            if (left > 0f) Trail(g, sim, fx.Bullet, screen(fx.X, fx.Y), zoom, left);
        }
    }

    // One bullet. False when the game files have no picture for it: the caller draws its plain dot.
    public bool DrawBullet(Graphics g, AiSim sim, AiSimBullet b, PointF at, float zoom, Color hidden)
    {
        AiBulletLook? look = b.Source?.Look;
        if (look == null) return false;
        BulletPicture? bullet = EditorAssets.Current.Bullet(look);
        if (bullet == null) return false;
        if (bullet.Invisible)
        {
            // The game shows nothing; a faint ring keeps the shot visible to the one who makes the AI.
            using var pen = new Pen(Color.FromArgb(120, hidden), 1f) { DashStyle = DashStyle.Dot };
            g.DrawEllipse(pen, at.X - 4f, at.Y - 4f, 8f, 8f);
            return true;
        }
        Sprites(g, sim, b, look, bullet, at, zoom, 1f);
        return true;
    }

    // The bullets whose life just ended, fading.
    public void DrawExpired(Graphics g, AiSim sim, Func<float, float, PointF> screen, float zoom)
    {
        foreach (AiSimFx fx in sim.Effects)
        {
            if (fx.Kind != AiSimFxKind.Expired) continue;
            float left = 1f - (float)(sim.Time - fx.Born) / FadeSeconds;
            if (left <= 0f) continue;
            AiBulletLook? look = fx.Bullet.Source?.Look;
            BulletPicture? bullet = look == null ? null : EditorAssets.Current.Bullet(look);
            if (bullet != null && !bullet.Invisible) Sprites(g, sim, fx.Bullet, look!, bullet, screen(fx.X, fx.Y), zoom, left);
        }
    }

    // Over everything: the flash of the guns and the sparks of the hits.
    public void DrawFlashes(Graphics g, AiSim sim, Func<float, float, PointF> screen, float zoom)
    {
        EditorAssets assets = EditorAssets.Current;
        foreach (AiSimFx fx in sim.Effects)
        {
            if (fx.Kind == AiSimFxKind.Expired) continue;
            AiBulletLook? look = fx.Bullet.Source?.Look;
            // A bullet the game does not draw neither flashes nor sparks.
            if (look == null || (assets.Bullet(look)?.Invisible ?? false)) continue;
            EffectStrip? strip;
            if (fx.Kind == AiSimFxKind.Muzzle) strip = assets.Effect(BulletArt.Muzzle);
            else strip = (look.Element.Length > 0 ? assets.Effect(look.Element + BulletArt.HitSuffix) : null) ?? assets.Effect(BulletArt.Spark);
            if (strip == null) continue;
            int frame = (int)((sim.Time - fx.Born) / strip.Step);
            if (frame < 0 || frame >= strip.Frames.Length) continue;
            Draw(g, CutOf(strip.Frames[frame]), screen(fx.X, fx.Y), zoom, fx.Bullet.Heading, 1f, 1f, 1f);
        }
    }

    // The bullet of a gun as a small icon (the gun list). False without its picture.
    public bool DrawIcon(Graphics g, AiGunStats gun, Rectangle box, bool on)
    {
        AssetPicture? picture = gun.Look == null ? null : EditorAssets.Current.Bullet(gun.Look)?.Picture;
        if (picture == null) return false;
        Bitmap icon = picture.Thumb(box.Width);
        using var attributes = Faded(on ? 1f : 0.35f);
        g.DrawImage(icon, box, 0, 0, icon.Width, icon.Height, GraphicsUnit.Pixel, attributes);
        return true;
    }

    // The sprite of a bullet, or the several side by side of one that counts for several (BulletScript.ApplyConfig).
    private void Sprites(Graphics g, AiSim sim, AiSimBullet b, AiBulletLook look, BulletPicture bullet, PointF at, float zoom, float alpha)
    {
        Cut? cut = CutOf(bullet.Picture!);
        if (cut == null) return;
        float longest = Math.Max(cut.Box.Width, cut.Box.Height) * zoom * look.Size;
        float grow = longest > 0f && longest < MinBulletPixels ? MinBulletPixels / longest : 1f;
        float pulse = 1f;
        if (bullet.Pulse != 0f && bullet.PulseRate != 0f) pulse += MathF.Sin((float)sim.Time * bullet.PulseRate * 2f) * bullet.Pulse;
        float turn = b.Heading - bullet.Spin * b.Age;
        float spacing = EditorAssets.Current.BulletSpacing;
        int count = Math.Max(1, b.Multiple);
        float radians = b.Heading * AiMath.Rad;
        for (int i = 0; i < count; i++)
        {
            float side = (i - (count - 1) * 0.5f) * spacing * look.Size * zoom;
            var place = new PointF(at.X + MathF.Cos(radians) * side, at.Y + MathF.Sin(radians) * side);
            Draw(g, cut, place, zoom, turn, look.Size * pulse * grow, look.Size * pulse * grow, alpha);
        }
    }

    private void Trail(Graphics g, AiSim sim, AiSimBullet b, PointF at, float zoom, float alpha)
    {
        AiBulletLook? look = b.Source?.Look;
        if (look == null || look.Element.Length == 0) return;
        EditorAssets assets = EditorAssets.Current;
        if (assets.Bullet(look)?.Invisible ?? false) return;
        float speed = MathF.Sqrt(b.VX * b.VX + b.VY * b.VY);
        bool still = speed < StillSpeed;
        EffectStrip? strip = assets.Effect(still ? look.Element + BulletArt.StillSuffix : look.Element);
        if (strip == null) return;
        float size = strip.Scales ? look.Size : 1f;
        // Every bullet starts at its own frame, so a volley does not flicker as one.
        int frame = (int)(sim.Time / strip.Step + Math.Abs(b.Heading) + b.Gun) % strip.Frames.Length;
        if (still)
        {
            Draw(g, CutOf(strip.Frames[frame]), at, zoom, b.Heading, size, size, alpha);
            return;
        }
        // The frames were drawn for one speed: a faster bullet leaves a longer trail, a new one a shorter one.
        float length = Math.Clamp(speed / BulletArt.TrailSpeed, 0.6f, 2.5f) * Math.Clamp((b.Age + 0.15f) / TrailGrowSeconds, 0.15f, 1f);
        Draw(g, CutOf(strip.Frames[frame]), at, zoom, b.Heading, Math.Min(size, 1f), length, alpha);
        // A big bullet has big flames around it: the standing ones at its size (widening the trail would flatten them).
        EffectStrip? around = size > 1f ? assets.Effect(look.Element + BulletArt.StillSuffix) : null;
        if (around != null) Draw(g, CutOf(around.Frames[frame % around.Frames.Length]), at, zoom, b.Heading, size, size, alpha);
    }

    // Draws a cut picture centered on "at", turned clockwise by "degrees" (pictures are nose up).
    private void Draw(Graphics g, Cut? cut, PointF at, float zoom, float degrees, float scaleX, float scaleY, float alpha)
    {
        if (cut == null || alpha <= 0f) return;
        float width = cut.Box.Width * zoom * scaleX;
        float height = cut.Box.Height * zoom * scaleY;
        if (width < 0.5f || height < 0.5f || width > 4000f || height > 4000f) return;
        var place = new RectangleF(cut.Box.X * zoom * scaleX, cut.Box.Y * zoom * scaleY, width, height);
        // Far outside the view: nothing to do.
        float reach = Math.Max(Math.Abs(place.Left), Math.Abs(place.Right)) + Math.Max(Math.Abs(place.Top), Math.Abs(place.Bottom));
        RectangleF view = g.VisibleClipBounds;
        if (at.X + reach < view.Left || at.X - reach > view.Right || at.Y + reach < view.Top || at.Y - reach > view.Bottom) return;

        Bitmap image = Scaled(cut.Image, width, height);
        GraphicsState state = g.Save();
        g.TranslateTransform(at.X, at.Y);
        g.RotateTransform(degrees);
        g.InterpolationMode = InterpolationMode.Bilinear;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        // The game never shows a shot on white, where their light would not be seen: a shadow goes behind it in the light theme.
        if (!Theme.Dark) Image(g, image, place, Shadow(alpha));
        Image(g, image, place, alpha >= 1f ? null : Faded(alpha));
        g.Restore(state);
    }

    // Draws the picture into "place", through the color matrix when there is one (which it disposes).
    private static void Image(Graphics g, Bitmap image, RectangleF place, ImageAttributes? attributes)
    {
        if (attributes == null)
        {
            g.DrawImage(image, place);
            return;
        }
        using (attributes)
        {
            g.DrawImage(image, new[] { new PointF(place.Left, place.Top), new PointF(place.Right, place.Top), new PointF(place.Left, place.Bottom) },
                new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, attributes);
        }
    }

    private static ImageAttributes Shadow(float alpha)
    {
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix
        {
            Matrix00 = 0f, Matrix11 = 0f, Matrix22 = 0f, Matrix33 = 0.6f * Math.Clamp(alpha, 0f, 1f),
            Matrix40 = 0.12f, Matrix41 = 0.13f, Matrix42 = 0.17f
        });
        return attributes;
    }

    private static ImageAttributes Faded(float alpha)
    {
        var attributes = new ImageAttributes();
        attributes.SetColorMatrix(new ColorMatrix { Matrix33 = Math.Clamp(alpha, 0f, 1f) });
        return attributes;
    }

    // The picture reduced to about the size it is drawn at (the sources are 256 pixels; most shots are a few on screen).
    private Bitmap Scaled(Bitmap source, float width, float height)
    {
        int w = Math.Max(2, (int)Math.Ceiling(width / 4f) * 4);
        int h = Math.Max(2, (int)Math.Ceiling(height / 4f) * 4);
        if (w >= source.Width && h >= source.Height) return source;
        if (scaled.TryGetValue((source, w, h), out Bitmap? ready)) return ready;
        if (scaled.Count >= MaxScaled)
        {
            foreach (Bitmap old in scaled.Values) old.Dispose();
            scaled.Clear();
        }
        var small = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        using (Graphics g = Graphics.FromImage(small))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(0, 0, w, h), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
        }
        scaled[(source, w, h)] = small;
        return small;
    }

    private Cut? CutOf(AssetPicture picture)
    {
        if (cuts.TryGetValue(picture, out Cut? ready)) return ready;
        Cut? cut = null;
        Bitmap image = picture.Image;
        Rectangle box = Drawn(image);
        if (box.Width > 0 && box.Height > 0)
        {
            Bitmap part = image.Clone(box, PixelFormat.Format32bppPArgb);
            float unit = (float)(picture.Half * 2 / image.Width);
            cut = new Cut(part, new RectangleF((box.X - image.Width / 2f) * unit, (box.Y - image.Height / 2f) * unit, box.Width * unit, box.Height * unit));
        }
        cuts[picture] = cut;
        return cut;
    }

    // The smallest rectangle with every pixel that shows at all (empty when none does). Lower than the threshold of the list
    // thumbnails: the glow of a shot is faint.
    private static Rectangle Drawn(Bitmap image)
    {
        int minX = image.Width, minY = image.Height, maxX = -1, maxY = -1;
        BitmapData data = image.LockBits(new Rectangle(0, 0, image.Width, image.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var row = new byte[data.Stride];
            for (int y = 0; y < image.Height; y++)
            {
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, data.Stride);
                for (int x = 0; x < image.Width; x++)
                {
                    if (row[x * 4 + 3] < 4) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    maxY = y;
                }
            }
        }
        finally
        {
            image.UnlockBits(data);
        }
        return maxX < 0 ? Rectangle.Empty : new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }
}
