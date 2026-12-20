namespace SteambirdsAi;

// The flight of a harmless dot ("fire.tracerGuns"): it homes in on one plane and cannot miss it. This is the client's own flight of a
// bullet that has a target (BulletScript.Extrapolate): every frame, a curve from where it was fired to where the plane is now, so a plane
// that turns away only bends the line. At the end of the curve the bullet stays on the plane until it is ended.
public static class AiTracers
{
    // How far along its first heading the client bends the curve.
    private const float Lead = 4f;

    // Where the dot is "age" seconds after the shot. Returns true when it has reached the plane.
    public static bool Position(float startX, float startY, float dirX, float dirY, float speed, float age, float targetX, float targetY,
        out float x, out float y)
    {
        float distance = AiMath.Distance(startX, startY, targetX, targetY);
        float flown = Math.Max(0f, age) * speed;
        float t = flown >= distance ? 1f : flown / distance;
        float bendX = startX + dirX * Lead;
        float bendY = startY + dirY * Lead;
        x = AiMath.Lerp(AiMath.Lerp(startX, bendX, t), AiMath.Lerp(bendX, targetX, t), t);
        y = AiMath.Lerp(AiMath.Lerp(startY, bendY, t), AiMath.Lerp(bendY, targetY, t), t);
        return t >= 1f;
    }
}
