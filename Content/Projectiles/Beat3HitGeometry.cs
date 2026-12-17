using System;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class Beat3HitGeometry
{
    public static bool IsTargetInPrecisionRail(
        Vector2 origin,
        Vector2 aimDir,
        Vector2 targetPoint,
        float halfWidthPx,
        float maxRangePx
    )
    {
        Vector2 delta = targetPoint - origin;
        float proj = Vector2.Dot(delta, aimDir);
        return proj >= 0f
            && proj <= maxRangePx
            && MathF.Abs(delta.X * -aimDir.Y + delta.Y * aimDir.X) <= halfWidthPx;
    }
}
