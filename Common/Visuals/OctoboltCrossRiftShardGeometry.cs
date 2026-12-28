using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class OctoboltCrossRiftShardGeometry
{
    internal const int MaxShardCount = 16;
    private const int MaxShardSides = 5;
    private static readonly VertexPositionColorTexture[] shardVertScratch =
        new VertexPositionColorTexture[MaxShardCount * MaxShardSides * 3];

    [StructLayout(LayoutKind.Auto)]
    private struct ShardFrame
    {
        public float S0;
        public float S1;
        public float S2;
        public float S3;
        public float BurstStart;
        public float BurstT;
        public float ImplodeT;
        public float BurstEase;
        public float HoldAge;
        public float ImplodePull;
        public float BaseAng;
        public Vector2 RadialDir;
        public Vector2 PerpDir;
        public float CurrentDist;
        public Vector2 Center;
        public float Scale;
        public float Alpha;
    }

    internal static int BuildShardBatch(
        Vector2 riftCenter,
        byte tier,
        int timer,
        float tiltAngle,
        float seed,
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
            if (
                !TryBuildShardFrame(
                    riftCenter,
                    timer,
                    tiltAngle,
                    seed,
                    i,
                    shardCount,
                    visualHalf,
                    out ShardFrame frame
                )
            )
                continue;

            if (
                liveCenterCount < outLiveCenters.Length
                && frame.ImplodeT < 0.45f
                && frame.CurrentDist > visualHalf * 0.56f
            )
                outLiveCenters[liveCenterCount++] = frame.Center;

            int sides = BuildShardWorldPoints(seed, i, visualHalf, ref frame, worldPts);
            EmitShardPolygon(
                riftCenter,
                seed,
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

    private static float ShardHash(float a, float b)
    {
        float h = MathF.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
        return h - MathF.Floor(h);
    }

    private static bool TryBuildShardFrame(
        Vector2 riftCenter,
        int timer,
        float tiltAngle,
        float seed,
        int i,
        int shardCount,
        float visualHalf,
        out ShardFrame frame
    )
    {
        frame = default;
        frame.S0 = ShardHash(seed * 97.3f + i * 1.37f, 11.1f);
        frame.S1 = ShardHash(seed * 53.7f + i * 2.13f, 23.7f);
        frame.S2 = ShardHash(seed * 71.9f + i * 3.19f, 37.3f);
        frame.S3 = ShardHash(seed * 41.1f + i * 4.71f, 59.9f);

        if (!TryComputeShardTiming(timer, ref frame))
            return false;

        ComputeShardCenter(riftCenter, timer, tiltAngle, i, shardCount, visualHalf, ref frame);

        float scalePop = MathHelper.Lerp(0.18f, 1f, MathF.Min(1f, frame.BurstT * 1.8f));
        float scaleCollapse = 1f - MathF.Pow(frame.ImplodeT, 2.2f);
        frame.Scale = scalePop * scaleCollapse;
        if (frame.Scale <= 0.02f)
            return false;

        frame.Alpha = 1f - ChrysosEasing.SmoothStep((frame.ImplodeT - 0.88f) / 0.12f);
        return frame.Alpha > 0.01f;
    }

    private static bool TryComputeShardTiming(int timer, ref ShardFrame frame)
    {
        frame.BurstStart = WeepOctoboltTuning.RiftPortalStartTick + frame.S0 * 3.5f;
        frame.BurstT = MathHelper.Clamp((timer - frame.BurstStart) / 14f, 0f, 1f);
        if (frame.BurstT <= 0.001f)
            return false;

        float implodeStart =
            WeepOctoboltTuning.RiftCollapseStartTick
            + frame.S1 * WeepOctoboltTuning.RiftShardImplodeStagger;
        frame.ImplodeT = MathHelper.Clamp(
            (timer - implodeStart) / WeepOctoboltTuning.RiftShardImplodeDuration,
            0f,
            1f
        );
        if (frame.ImplodeT >= 0.999f)
            return false;

        frame.BurstEase = 1f - MathF.Pow(1f - frame.BurstT, 3f);
        frame.HoldAge = MathF.Max(0f, timer - (frame.BurstStart + 14f));
        frame.ImplodePull = frame.ImplodeT * frame.ImplodeT * frame.ImplodeT;
        return true;
    }

    private static void ComputeShardCenter(
        Vector2 riftCenter,
        int timer,
        float tiltAngle,
        int i,
        int shardCount,
        float visualHalf,
        ref ShardFrame frame
    )
    {
        frame.BaseAng =
            tiltAngle
            + MathHelper.TwoPi * (i + 0.5f) / shardCount
            + (frame.S1 - 0.5f) * (MathHelper.TwoPi / shardCount) * 0.55f;
        frame.RadialDir = frame.BaseAng.ToRotationVector2();
        frame.PerpDir = new(-frame.RadialDir.Y, frame.RadialDir.X);

        float initDist = visualHalf * (0.34f + 0.14f * frame.S2);
        float restDist = visualHalf * (0.66f + 0.34f * frame.S0);
        float driftDist = frame.HoldAge * (0.14f + 0.16f * frame.S3);
        float zeroGBob =
            MathF.Sin(frame.HoldAge * (0.045f + 0.03f * frame.S2) + frame.S3 * MathHelper.TwoPi)
            * (5f + 7f * frame.S1);
        float zeroGTang =
            MathF.Cos(frame.HoldAge * (0.038f + 0.025f * frame.S0) + frame.S1 * MathHelper.TwoPi)
            * (4f + 6f * frame.S2);

        float shudderEnv =
            MathHelper.Clamp((timer - (WeepOctoboltTuning.RiftCollapseStartTick - 8f)) / 8f, 0f, 1f)
            * (1f - frame.ImplodeT);
        float shudder = shudderEnv * MathF.Sin(timer * 1.9f + i * 4.7f) * 3.5f;

        frame.CurrentDist =
            (MathHelper.Lerp(initDist, restDist, frame.BurstEase) + driftDist + zeroGBob + shudder)
            * (1f - frame.ImplodePull);
        frame.Center =
            riftCenter
            + frame.RadialDir * frame.CurrentDist
            + frame.PerpDir * (zeroGTang * (1f - frame.ImplodePull));
    }

    private static void EmitShardPolygon(
        Vector2 riftCenter,
        float seed,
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
        Vector2 centerSkyUV = (shardCenter - riftCenter) * invHalf;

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
                (pA - riftCenter) * invHalf
            );
            shardVertScratch[vertCursor++] = new VertexPositionColorTexture(
                new Vector3(pB, 0f),
                cEdge,
                (pB - riftCenter) * invHalf
            );
        }
    }

    private static int BuildShardWorldPoints(
        float seed,
        int i,
        float visualHalf,
        ref ShardFrame frame,
        Span<Vector2> worldPts
    )
    {
        float spinSign = (i & 1) == 0 ? 1f : -1f;
        float rot =
            frame.BaseAng
            + (frame.S2 - 0.5f) * 1.8f
            + spinSign * (frame.BurstEase * 0.65f + frame.HoldAge * (0.0045f + 0.0055f * frame.S3));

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

            float localLen = localWorld.Length();
            if (localLen > 0.001f)
                localWorld += (localWorld / localLen) * shadowPad;

            worldPts[v] = frame.Center + localWorld;
        }

        return sides;
    }
}
