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
        VerifyLiveBeat3WedgeExpandsMonotonicallyDuringSweep();
        VerifyLiveBeat3WedgeMirrorsFacingAndChecksDirection();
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

    private static void VerifyLiveBeat3WedgeExpandsMonotonicallyDuringSweep()
    {
        NaughtSlashArcDef rightDef = NaughtSlashArcRenderer.BuildBeatDef(3, 0f, 1, 200f, 0.25f);
        if (
            SureHitSectorGeometry.TryComputeLiveBeat3Wedge(
                in rightDef,
                rightDef.GatherFrames - 0.1f,
                out _
            )
        )
        {
            throw new InvalidOperationException(
                "Gather phase should not expose a live sweep wedge."
            );
        }

        if (
            !SureHitSectorGeometry.TryComputeLiveBeat3Wedge(
                in rightDef,
                rightDef.GatherFrames,
                out SectorWedge startWedge
            )
            || !SureHitSectorGeometry.TryComputeLiveBeat3Wedge(
                in rightDef,
                rightDef.GatherFrames + 1.5f,
                out SectorWedge midWedge
            )
            || !SureHitSectorGeometry.TryComputeLiveBeat3Wedge(
                in rightDef,
                rightDef.SweepFrames,
                out SectorWedge fullWedge
            )
        )
        {
            throw new InvalidOperationException("Beat 3 sweep ticks must produce a valid wedge.");
        }

        if (
            !(
                startWedge.HalfAngleRad < midWedge.HalfAngleRad
                && midWedge.HalfAngleRad <= fullWedge.HalfAngleRad
            )
        )
        {
            throw new InvalidOperationException("Expected monotonic Beat 3 wedge expansion.");
        }

        if (fullWedge.HalfAngleRad <= MathF.PI * 0.5f)
            throw new InvalidOperationException("Beat 3 full blade arc must exceed 90 deg half.");

        if (MathF.Abs(MathHelper.WrapAngle(fullWedge.CenterAngle - rightDef.Rot)) > 0.001f)
            throw new InvalidOperationException("Full Beat 3 wedge center must match def.Rot.");
    }

    private static void VerifyLiveBeat3WedgeMirrorsFacingAndChecksDirection()
    {
        NaughtSlashArcDef leftDef = NaughtSlashArcRenderer.BuildBeatDef(3, 0f, -1, 200f, 0.25f);
        if (
            !SureHitSectorGeometry.TryComputeLiveBeat3Wedge(
                in leftDef,
                leftDef.SweepFrames,
                out SectorWedge leftFullWedge
            )
        )
        {
            throw new InvalidOperationException("Left-facing Beat 3 sweep must produce a wedge.");
        }

        if (MathF.Abs(MathHelper.WrapAngle(leftFullWedge.CenterAngle - leftDef.Rot)) > 0.001f)
            throw new InvalidOperationException("Left-facing Beat 3 wedge must mirror AimBias.");

        Vector2 forwardDir = new(
            MathF.Cos(leftFullWedge.CenterAngle),
            MathF.Sin(leftFullWedge.CenterAngle)
        );
        if (!SureHitSectorGeometry.IsDirectionInWedge(forwardDir, in leftFullWedge))
            throw new InvalidOperationException("Center direction must be inside Beat 3 wedge.");
        if (SureHitSectorGeometry.IsDirectionInWedge(-forwardDir, in leftFullWedge))
            throw new InvalidOperationException("Opposite direction must be outside Beat 3 wedge.");
    }
}
