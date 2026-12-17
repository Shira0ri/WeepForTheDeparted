using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class Beat3HitGeometry
{
    [StructLayout(LayoutKind.Auto)]
    private readonly record struct RailShape(
        Vector2 Center,
        Vector2 Aim,
        Vector2 Normal,
        float HalfLength,
        float HalfWidth
    );

    public static bool IsTargetInPrecisionRail(
        Vector2 origin,
        Vector2 aimDir,
        Rectangle targetHitbox,
        float halfWidthPx,
        float maxRangePx
    )
    {
        float aimLengthSquared = aimDir.LengthSquared();
        if (
            !float.IsFinite(aimLengthSquared)
            || aimLengthSquared <= 0f
            || !float.IsFinite(halfWidthPx)
            || halfWidthPx < 0f
            || !float.IsFinite(maxRangePx)
            || maxRangePx < 0f
        )
            return false;

        aimDir /= MathF.Sqrt(aimLengthSquared);
        Vector2 normal = new(-aimDir.Y, aimDir.X);
        float halfExtent = maxRangePx * Beat3HitTuning.RailHalfExtentFactor;
        RailShape rail = new(origin + aimDir * halfExtent, aimDir, normal, halfExtent, halfWidthPx);
        Vector2 targetCenter = new(
            targetHitbox.X + targetHitbox.Width * Beat3HitTuning.RailHalfExtentFactor,
            targetHitbox.Y + targetHitbox.Height * Beat3HitTuning.RailHalfExtentFactor
        );
        Vector2 centerDelta = targetCenter - rail.Center;
        Vector2 targetHalfSize = new(
            targetHitbox.Width * Beat3HitTuning.RailHalfExtentFactor,
            targetHitbox.Height * Beat3HitTuning.RailHalfExtentFactor
        );

        return OverlapsOnAxis(centerDelta, targetHalfSize, rail.Aim, rail)
            && OverlapsOnAxis(centerDelta, targetHalfSize, rail.Normal, rail)
            && OverlapsOnAxis(centerDelta, targetHalfSize, Vector2.UnitX, rail)
            && OverlapsOnAxis(centerDelta, targetHalfSize, Vector2.UnitY, rail);
    }

    private static bool OverlapsOnAxis(
        Vector2 centerDelta,
        Vector2 targetHalfSize,
        Vector2 axis,
        in RailShape rail
    )
    {
        float targetRadius =
            MathF.Abs(axis.X) * targetHalfSize.X + MathF.Abs(axis.Y) * targetHalfSize.Y;
        float railRadius =
            MathF.Abs(Vector2.Dot(axis, rail.Aim)) * rail.HalfLength
            + MathF.Abs(Vector2.Dot(axis, rail.Normal)) * rail.HalfWidth;
        return MathF.Abs(Vector2.Dot(centerDelta, axis)) <= targetRadius + railRadius;
    }
}
