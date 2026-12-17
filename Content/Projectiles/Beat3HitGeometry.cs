using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class Beat3HitGeometry
{
    public static bool TryComputeLiveWedge(
        in NaughtSlashArcDef def,
        float localTick,
        out Beat3HitWedge wedge
    )
    {
        if (localTick < def.GatherFrames)
        {
            wedge = default;
            return false;
        }

        float clampedTick = MathF.Min(localTick, def.SweepFrames);
        float sweepFrac = ChrysosEasing.Clamp01(NaughtSlashArcRenderer.Sweep(in def, clampedTick));
        float currentU = Math.Clamp(
            sweepFrac * Beat3HitTuning.BladeSweepLeadFactor,
            Beat3HitTuning.BladeArcMinU,
            Beat3HitTuning.BladeArcMaxU
        );

        float startLocal = ComputeArcLocalAngle(in def, Beat3HitTuning.BladeArcMinU);
        float endLocal = ComputeArcLocalAngle(in def, currentU);
        float centerAngle = MathHelper.WrapAngle(def.Rot + 0.5f * (startLocal + endLocal));
        float halfAngleRad = Math.Clamp(
            0.5f * MathF.Abs(endLocal - startLocal),
            Beat3HitTuning.MinHalfAngleRad,
            MathF.PI
        );

        wedge = new Beat3HitWedge(centerAngle, halfAngleRad);
        return true;
    }

    public static bool IsDirectionInWedge(Vector2 normalizedDir, in Beat3HitWedge wedge)
    {
        Vector2 centerDir = new(MathF.Cos(wedge.CenterAngle), MathF.Sin(wedge.CenterAngle));
        return Vector2.Dot(normalizedDir, centerDir) >= MathF.Cos(wedge.HalfAngleRad);
    }

    private static float ComputeArcLocalAngle(in NaughtSlashArcDef def, float u)
    {
        float phi = def.Flip * (u - 0.5f) * def.Span;
        return MathF.Atan2(MathF.Sin(phi) * def.HalfY, MathF.Cos(phi) * def.HalfX);
    }
}
