using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class SureHitSectorGeometryTests
{
    public static void RunAll()
    {
        VerifyOpenSpaceRaysReachFullRange();
        VerifySolidTileClipsOnlyOccludedRays();
        VerifyOriginInsideSolidTileReturnsZeroDistance();
        VerifyFanVerticesEncodeUnblockedFlag();
    }

    private static void VerifyOpenSpaceRaysReachFullRange()
    {
        Vector2 origin = new(400f, 400f);
        Span<SectorRayHit> rays = new SectorRayHit[13];
        int count = SureHitSectorGeometry.CastSectorRays(
            origin,
            aimAngle: 0f,
            halfAngleRad: WeepBalance.SureHitConeHalfAngleRad,
            maxRangePx: WeepBalance.SureHitRangePx,
            rayCount: 12,
            isSolidTile: static (_, _) => false,
            destination: rays
        );

        if (count != 13)
            throw new InvalidOperationException($"Expected 13 ray points, got {count}.");

        for (int i = 0; i < count; i++)
        {
            if (!rays[i].ReachedMaxRange)
                throw new InvalidOperationException($"Open ray {i} should reach max range.");
            float dist = Vector2.Distance(origin, rays[i].WorldPoint);
            if (MathF.Abs(dist - WeepBalance.SureHitRangePx) > 0.1f)
                throw new InvalidOperationException(
                    $"Expected distance {WeepBalance.SureHitRangePx}, got {dist}."
                );
            if (MathF.Abs(rays[i].NormalizedDistance - 1f) > 0.001f)
                throw new InvalidOperationException("Normalized distance should be 1.0.");
        }
    }

    private static void VerifySolidTileClipsOnlyOccludedRays()
    {
        // Origin at tile (10.5, 10.5) => (168, 168); wall at tile X = 15, Y in [9..11] (distance ~72px)
        Vector2 origin = new(168f, 168f);
        static bool IsWall(int tx, int ty) => tx == 15 && ty is >= 9 and <= 11;

        Span<SectorRayHit> rays = new SectorRayHit[17];
        int count = SureHitSectorGeometry.CastSectorRays(
            origin,
            aimAngle: 0f,
            halfAngleRad: WeepBalance.SureHitConeHalfAngleRad,
            maxRangePx: WeepBalance.SureHitRangePx,
            rayCount: 16,
            isSolidTile: IsWall,
            destination: rays
        );

        SectorRayHit centerRay = rays[count / 2];
        if (centerRay.ReachedMaxRange)
            throw new InvalidOperationException("Center ray should be blocked by wall.");

        float expectedDist = 15f * 16f - 168f; // 72 px
        float actualDist = Vector2.Distance(origin, centerRay.WorldPoint);
        if (MathF.Abs(actualDist - expectedDist) > 0.25f)
            throw new InvalidOperationException(
                $"Expected wall clip at {expectedDist}px, got {actualDist}px."
            );

        if (!rays[0].ReachedMaxRange || !rays[count - 1].ReachedMaxRange)
            throw new InvalidOperationException(
                "Outer ±30° rays should clear the small wall and reach 1360px."
            );
    }

    private static void VerifyOriginInsideSolidTileReturnsZeroDistance()
    {
        Vector2 origin = new(168f, 168f);
        Span<SectorRayHit> rays = new SectorRayHit[5];
        int count = SureHitSectorGeometry.CastSectorRays(
            origin,
            aimAngle: 0f,
            halfAngleRad: WeepBalance.SureHitConeHalfAngleRad,
            maxRangePx: WeepBalance.SureHitRangePx,
            rayCount: 4,
            isSolidTile: static (_, _) => true,
            destination: rays
        );

        for (int i = 0; i < count; i++)
        {
            if (rays[i].ReachedMaxRange || rays[i].NormalizedDistance > 0.0001f)
                throw new InvalidOperationException(
                    "Origin inside solid tile must immediately clip at distance 0."
                );
        }
    }

    private static void VerifyFanVerticesEncodeUnblockedFlag()
    {
        Vector2 origin = new(100f, 100f);
        SectorRayHit[] rays =
        [
            new(new Vector2(200f, 50f), 1f, -1f, true),
            new(new Vector2(150f, 100f), 0.5f, 0f, false),
            new(new Vector2(200f, 150f), 1f, 1f, true),
        ];
        var verts = new VertexPositionColorTexture[6];
        int prims = SureHitSectorGeometry.BuildFanVertices(origin, rays, verts);

        if (prims != 2)
            throw new InvalidOperationException($"Expected 2 triangles, got {prims}.");
        if (verts[1].Color.R != 255 || verts[2].Color.R != 0)
            throw new InvalidOperationException(
                "Vertex R channel must encode 255 for unblocked max-range and 0 for wall-clipped."
            );
    }
}
