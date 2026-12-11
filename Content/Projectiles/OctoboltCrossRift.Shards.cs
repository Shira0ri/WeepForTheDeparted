using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private const int MaxShardCount = 16;
    private const int MaxShardSides = 5;
    private static readonly VertexPositionColorTexture[] shardVertScratch =
        new VertexPositionColorTexture[MaxShardCount * MaxShardSides * 3];

    private static float ShardHash(float a, float b)
    {
        float h = MathF.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
        return h - MathF.Floor(h);
    }

    /// <summary>
    /// Evaluates deterministic 10-16 jagged vector polygon reality shards with 3-phase kinematics
    /// (Burst -> Zero-G Drift -> Gravity Implosion) into a zero-GC batched TriangleList buffer.
    /// Optionally outputs live world centers for perimeter-to-shard lightning arcs.
    /// </summary>
    private int BuildShardBatch(
        float visualHalf,
        out VertexPositionColorTexture[] vertices,
        Span<Vector2> outLiveCenters,
        out int liveCenterCount
    )
    {
        vertices = shardVertScratch;
        liveCenterCount = 0;

        int shardCount = Math.Clamp(
            WeepOctoboltTuning.RiftShardCounts[Math.Clamp(tier - 1, 0, 2)],
            1,
            MaxShardCount
        );
        float invHalf = 1f / MathF.Max(visualHalf, 1f);
        int vertCursor = 0;

        Span<Vector2> worldPts = stackalloc Vector2[MaxShardSides];

        for (int i = 0; i < shardCount; i++)
        {
            if (!TryBuildShardFrame(i, shardCount, visualHalf, out ShardFrame frame))
                continue;

            // Record live shard position during open/hold for perimeter lightning arcs
            if (
                liveCenterCount < outLiveCenters.Length
                && frame.ImplodeT < 0.45f
                && frame.CurrentDist > visualHalf * 0.56f
            )
                outLiveCenters[liveCenterCount++] = frame.Center;

            int sides = BuildShardWorldPoints(i, visualHalf, ref frame, worldPts);
            EmitShardPolygon(
                i,
                sides,
                frame.Center,
                worldPts,
                invHalf,
                frame.S2,
                frame.Alpha,
                ref vertCursor
            );
        }

        return vertCursor / 3;
    }

    private void EmitShardPolygon(
        int shardIndex,
        int sides,
        Vector2 shardCenter,
        ReadOnlySpan<Vector2> worldPts,
        float invHalf,
        float shimmerSeed,
        float shardAlpha,
        ref int vertCursor
    )
    {
        Span<float> triAlts = stackalloc float[MaxShardSides];
        byte shimmerByte = (byte)Math.Clamp((int)(shimmerSeed * 255f), 0, 255);
        byte alphaByte = (byte)Math.Clamp((int)(shardAlpha * 255f), 0, 255);
        Vector2 centerSkyUV = (shardCenter - Projectile.Center) * invHalf;

        // Normalize centroid Color.R by alt_v / maxAlt so screen-space edgeGrad (1 / (maxAlt * zoom))
        // is uniform across every triangle of the shard -> zero shadowW corner discontinuity.
        float maxAlt = 0.001f;
        for (int v = 0; v < sides; v++)
        {
            Vector2 aLocal = worldPts[v] - shardCenter;
            Vector2 bLocal = worldPts[(v + 1) % sides] - shardCenter;
            float edgeLen = Vector2.Distance(aLocal, bLocal);
            float alt =
                MathF.Abs(aLocal.X * bLocal.Y - aLocal.Y * bLocal.X) / MathF.Max(edgeLen, 0.001f);
            triAlts[v] = alt;
            if (alt > maxAlt)
                maxAlt = alt;
        }

        for (int v = 0; v < sides; v++)
        {
            int next = (v + 1) % sides;
            byte facetByte = (byte)
                Math.Clamp(
                    (int)(
                        (0.20f + 0.80f * ShardHash(shardIndex * 3.1f + v * 9.7f, seed * 41f)) * 255f
                    ),
                    0,
                    255
                );
            byte centerR = (byte)Math.Clamp((int)MathF.Round(255f * (triAlts[v] / maxAlt)), 1, 255);

            Color cCenter = new(centerR, facetByte, shimmerByte, alphaByte);
            Color cEdge = new(0, facetByte, shimmerByte, alphaByte);
            Vector2 pA = worldPts[v];
            Vector2 pB = worldPts[next];

            shardVertScratch[vertCursor++] = new VertexPositionColorTexture(
                new Vector3(shardCenter, 0f),
                cCenter,
                centerSkyUV
            );
            shardVertScratch[vertCursor++] = new VertexPositionColorTexture(
                new Vector3(pA, 0f),
                cEdge,
                (pA - Projectile.Center) * invHalf
            );
            shardVertScratch[vertCursor++] = new VertexPositionColorTexture(
                new Vector3(pB, 0f),
                cEdge,
                (pB - Projectile.Center) * invHalf
            );
        }
    }

    private int BuildShardWorldPoints(
        int i,
        float visualHalf,
        ref ShardFrame frame,
        Span<Vector2> worldPts
    )
    {
        // Spin fast during burst, then lazy zero-G tumble, then align radially during implosion
        float spinSign = (i & 1) == 0 ? 1f : -1f;
        float rot =
            frame.BaseAng
            + (frame.S2 - 0.5f) * 1.8f
            + spinSign * (frame.BurstEase * 0.65f + frame.HoldAge * (0.0045f + 0.0055f * frame.S3));

        // Broadened angular reality shard dimensions so Domain sky, stars, rain & water floor read clearly inside
        float lenMajor = visualHalf * (0.118f + 0.078f * frame.S3) * frame.Scale;
        float lenMinor = lenMajor * (0.48f + 0.26f * frame.S1);
        float radialStretch = 1f + frame.ImplodePull * 0.85f;
        float radialSquash = 1f - frame.ImplodePull * 0.45f;
        float shadowPad = WeepOctoboltTuning.RiftShardShadowPadPx * frame.Scale;

        int sides = (i % 3 == 0) ? 5 : 4;
        float cosR = MathF.Cos(rot);
        float sinR = MathF.Sin(rot);

        for (int v = 0; v < sides; v++)
        {
            float vHash = ShardHash(i * 17.3f + v * 5.9f, seed * 83.1f);
            float vAng = MathHelper.TwoPi * v / sides + (vHash - 0.5f) * 0.42f;
            float rMul = 0.74f + 0.44f * ShardHash(v * 13.1f + seed * 29.7f, i * 7.3f);

            float lx = MathF.Cos(vAng) * lenMajor * rMul;
            float ly = MathF.Sin(vAng) * lenMinor * rMul;
            Vector2 localWorld = new(lx * cosR - ly * sinR, lx * sinR + ly * cosR);

            if (frame.ImplodePull > 0.001f)
            {
                float along = Vector2.Dot(localWorld, frame.RadialDir);
                float across = Vector2.Dot(localWorld, frame.PerpDir);
                localWorld =
                    frame.RadialDir * (along * radialStretch)
                    + frame.PerpDir * (across * radialSquash);
            }

            // Pad outer perimeter outward so the outer dark-ink reality shadow rim never eats into the Domain window
            float localLen = localWorld.Length();
            if (localLen > 0.001f)
                localWorld += (localWorld / localLen) * shadowPad;

            worldPts[v] = frame.Center + localWorld;
        }

        return sides;
    }
}
