using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Pure 2D Amanatides-Woo grid DDA raycaster, live Beat 3 wedge solver, and triangle-fan builder
/// for the out-of-domain Beat 3 Sure-Hit tile-shadowed monochrome sector.
/// </summary>
internal static class SureHitSectorGeometry
{
    public static bool TryComputeLiveBeat3Wedge(
        in NaughtSlashArcDef def,
        float localTick,
        out SectorWedge wedge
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
            sweepFrac * SureHitSectorTuning.BladeSweepLeadFactor,
            SureHitSectorTuning.BladeArcMinU,
            SureHitSectorTuning.BladeArcMaxU
        );

        float startLocal = ComputeArcLocalAngle(in def, SureHitSectorTuning.BladeArcMinU);
        float endLocal = ComputeArcLocalAngle(in def, currentU);
        float centerAngle = MathHelper.WrapAngle(def.Rot + 0.5f * (startLocal + endLocal));
        float halfAngleRad = Math.Clamp(
            0.5f * MathF.Abs(endLocal - startLocal),
            SureHitSectorTuning.MinVisibleHalfAngleRad,
            MathF.PI
        );

        wedge = new SectorWedge(centerAngle, halfAngleRad);
        return true;
    }

    public static bool IsDirectionInWedge(Vector2 normalizedDir, in SectorWedge wedge)
    {
        Vector2 centerDir = new(MathF.Cos(wedge.CenterAngle), MathF.Sin(wedge.CenterAngle));
        return Vector2.Dot(normalizedDir, centerDir) >= MathF.Cos(wedge.HalfAngleRad);
    }

    private static float ComputeArcLocalAngle(in NaughtSlashArcDef def, float u)
    {
        float phi = def.Flip * (u - 0.5f) * def.Span;
        return MathF.Atan2(MathF.Sin(phi) * def.HalfY, MathF.Cos(phi) * def.HalfX);
    }

    public static int CastSectorRays(
        Vector2 origin,
        float aimAngle,
        float halfAngleRad,
        float maxRangePx,
        int rayCount,
        Func<int, int, bool> isSolidTile,
        Span<SectorRayHit> destination
    )
    {
        if (rayCount <= 0 || maxRangePx <= 0f || destination.Length < rayCount + 1)
            return 0;

        int pointCount = rayCount + 1;
        for (int i = 0; i < pointCount; i++)
        {
            float frac = (float)i / rayCount;
            float signedAngleFrac = frac * 2f - 1f;
            float angle = aimAngle + signedAngleFrac * halfAngleRad;
            Vector2 dir = new(MathF.Cos(angle), MathF.Sin(angle));

            float hitDist = RaycastTiles(origin, dir, maxRangePx, isSolidTile, out bool blocked);
            float normDist = Math.Clamp(hitDist / maxRangePx, 0f, 1f);
            destination[i] = new SectorRayHit(
                origin + dir * hitDist,
                normDist,
                signedAngleFrac,
                !blocked
            );
        }

        return pointCount;
    }

    public static int BuildFanVertices(
        Vector2 origin,
        ReadOnlySpan<SectorRayHit> rays,
        Span<VertexPositionColorTexture> vertices
    )
    {
        int segmentCount = rays.Length - 1;
        if (segmentCount <= 0 || vertices.Length < segmentCount * 3)
            return 0;

        int writeIndex = 0;
        for (int i = 0; i < segmentCount; i++)
        {
            SectorRayHit a = rays[i];
            SectorRayHit b = rays[i + 1];
            float midAngleFrac = (a.SignedAngleFrac + b.SignedAngleFrac) * 0.5f;
            bool segmentUnblocked = a.ReachedMaxRange && b.ReachedMaxRange;

            byte flagA = a.ReachedMaxRange ? (byte)255 : (byte)0;
            byte flagB = b.ReachedMaxRange ? (byte)255 : (byte)0;
            byte flagOrigin = segmentUnblocked ? (byte)255 : (byte)0;

            vertices[writeIndex++] = new VertexPositionColorTexture(
                new Vector3(origin.X, origin.Y, 0f),
                new Color(flagOrigin, (byte)255, (byte)255, (byte)255),
                new Vector2(0f, midAngleFrac)
            );
            vertices[writeIndex++] = new VertexPositionColorTexture(
                new Vector3(a.WorldPoint.X, a.WorldPoint.Y, 0f),
                new Color(flagA, (byte)255, (byte)255, (byte)255),
                new Vector2(a.NormalizedDistance, a.SignedAngleFrac)
            );
            vertices[writeIndex++] = new VertexPositionColorTexture(
                new Vector3(b.WorldPoint.X, b.WorldPoint.Y, 0f),
                new Color(flagB, (byte)255, (byte)255, (byte)255),
                new Vector2(b.NormalizedDistance, b.SignedAngleFrac)
            );
        }

        return segmentCount;
    }

    private static float RaycastTiles(
        Vector2 origin,
        Vector2 dir,
        float maxRangePx,
        Func<int, int, bool> isSolidTile,
        out bool blocked
    )
    {
        float invTile = 1f / SureHitSectorTuning.TileSizePx;
        float startX = origin.X * invTile;
        float startY = origin.Y * invTile;
        float maxRangeTiles = maxRangePx * invTile;

        int tileX = (int)MathF.Floor(startX);
        int tileY = (int)MathF.Floor(startY);
        if (isSolidTile(tileX, tileY))
        {
            blocked = true;
            return 0f;
        }

        InitAxis(startX, dir.X, out int stepX, out float tDeltaX, out float tMaxX);
        InitAxis(startY, dir.Y, out int stepY, out float tDeltaY, out float tMaxY);

        float traveled = 0f;
        while (traveled < maxRangeTiles)
        {
            if (tMaxX < tMaxY)
            {
                traveled = tMaxX;
                tMaxX += tDeltaX;
                tileX += stepX;
            }
            else
            {
                traveled = tMaxY;
                tMaxY += tDeltaY;
                tileY += stepY;
            }

            if (traveled >= maxRangeTiles)
                break;

            if (isSolidTile(tileX, tileY))
            {
                blocked = true;
                return traveled * SureHitSectorTuning.TileSizePx;
            }
        }

        blocked = false;
        return maxRangePx;
    }

    private static void InitAxis(
        float startCoord,
        float dirComponent,
        out int step,
        out float tDelta,
        out float tMax
    )
    {
        if (MathF.Abs(dirComponent) <= SureHitSectorTuning.RayEpsilon)
        {
            step = 0;
            tDelta = float.PositiveInfinity;
            tMax = float.PositiveInfinity;
            return;
        }

        tDelta = MathF.Abs(1f / dirComponent);
        if (dirComponent > 0f)
        {
            step = 1;
            tMax = (MathF.Floor(startCoord) + 1f - startCoord) * tDelta;
        }
        else
        {
            step = -1;
            tMax = (startCoord - MathF.Floor(startCoord)) * tDelta;
        }
    }
}
