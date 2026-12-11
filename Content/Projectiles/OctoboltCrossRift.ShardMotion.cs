using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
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

    private bool TryBuildShardFrame(int i, int shardCount, float visualHalf, out ShardFrame frame)
    {
        frame = default;
        frame.S0 = ShardHash(seed * 97.3f + i * 1.37f, 11.1f);
        frame.S1 = ShardHash(seed * 53.7f + i * 2.13f, 23.7f);
        frame.S2 = ShardHash(seed * 71.9f + i * 3.19f, 37.3f);
        frame.S3 = ShardHash(seed * 41.1f + i * 4.71f, 59.9f);

        if (!TryComputeShardTiming(ref frame))
            return false;

        ComputeShardCenter(i, shardCount, visualHalf, ref frame);

        // Shard scale pops on burst, holds steady, then snaps into singularity
        float scalePop = MathHelper.Lerp(0.18f, 1f, MathF.Min(1f, frame.BurstT * 1.8f));
        float scaleCollapse = 1f - MathF.Pow(frame.ImplodeT, 2.2f);
        frame.Scale = scalePop * scaleCollapse;
        if (frame.Scale <= 0.02f)
            return false;

        // Keep shards 100% solid opaque from first emergence through hold; scale-pop handles emergence cleanly
        frame.Alpha = 1f - ChrysosEasing.SmoothStep((frame.ImplodeT - 0.88f) / 0.12f);
        if (frame.Alpha <= 0.01f)
            return false;

        return true;
    }

    private bool TryComputeShardTiming(ref ShardFrame frame)
    {
        // Staggered Burst (T6-T20) -> Zero-G Drift (T20-T94) -> Gravity Implosion (T94-T115)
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

    private void ComputeShardCenter(int i, int shardCount, float visualHalf, ref ShardFrame frame)
    {
        // Quadrant-balanced angular scatter avoiding overlapping the center event horizon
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

        // Subtle gravitational shudder right before implosion
        float shudderEnv =
            MathHelper.Clamp((timer - (WeepOctoboltTuning.RiftCollapseStartTick - 8f)) / 8f, 0f, 1f)
            * (1f - frame.ImplodeT);
        float shudder = shudderEnv * MathF.Sin(timer * 1.9f + i * 4.7f) * 3.5f;

        frame.CurrentDist =
            (MathHelper.Lerp(initDist, restDist, frame.BurstEase) + driftDist + zeroGBob + shudder)
            * (1f - frame.ImplodePull);
        frame.Center =
            Projectile.Center
            + frame.RadialDir * frame.CurrentDist
            + frame.PerpDir * (zeroGTang * (1f - frame.ImplodePull));
    }
}
