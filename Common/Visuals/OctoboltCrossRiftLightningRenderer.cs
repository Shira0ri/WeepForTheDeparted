using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class OctoboltCrossRiftLightningRenderer
{
    internal static void DrawPerimeterAnimeLightning(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 riftCenter,
        byte tier,
        float tiltAngle,
        float seed,
        float domainBlend,
        float visualHalf,
        Vector4 phase,
        float opacity,
        int riftAge,
        ReadOnlySpan<Vector2> liveShardCenters
    )
    {
        float collapseT = phase.Y;
        float lightningFade =
            opacity
            * (1f - ChrysosEasing.SmoothStep((collapseT - 0.35f) / 0.50f))
            * MathHelper.Clamp(phase.X, 0f, 1f);
        if (lightningFade <= 0.02f)
            return;

        int jitterStep = riftAge / 2;
        float scaleEnv =
            MathHelper.Clamp(phase.X, 0.2f, 1.05f)
            * (1f - ChrysosEasing.SmoothStep(collapseT / 0.85f) * 0.65f);
        float flash = MathHelper.Clamp(1f - riftAge / 18f, 0f, 1f);
        float domainBoost = MathHelper.Lerp(0.92f, 1.05f, domainBlend);

        DrawTipLightning(
            ref scope,
            riftCenter,
            tier,
            tiltAngle,
            seed,
            visualHalf,
            riftAge,
            jitterStep,
            scaleEnv,
            flash,
            lightningFade,
            domainBoost
        );

        DrawBoundaryLightning(
            ref scope,
            riftCenter,
            tiltAngle,
            seed,
            visualHalf,
            riftAge,
            scaleEnv,
            lightningFade,
            domainBoost
        );

        DrawShardLightning(
            ref scope,
            riftCenter,
            tier,
            seed,
            visualHalf,
            riftAge,
            liveShardCenters,
            scaleEnv,
            lightningFade,
            domainBoost
        );
    }

    private static void DrawTipLightning(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 riftCenter,
        byte tier,
        float tiltAngle,
        float seed,
        float visualHalf,
        int riftAge,
        int jitterStep,
        float scaleEnv,
        float flash,
        float lightningFade,
        float domainBoost
    )
    {
        Span<float> armAngles = stackalloc float[4]
        {
            tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle,
            tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle,
            tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle + MathHelper.Pi,
            tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle + MathHelper.Pi,
        };

        for (int k = 0; k < 4; k++)
        {
            float pulse =
                0.62f + 0.38f * MathF.Abs(MathF.Sin(riftAge * 0.22f + k * 1.9f + seed * 17f));
            float jitterAng = MathF.Sin(seed * 19f + k * 3.1f + jitterStep * 1.7f) * 0.075f;
            Vector2 dir = (armAngles[k] + jitterAng).ToRotationVector2();

            float startR = visualHalf * 0.56f * scaleEnv;
            float endR = visualHalf * (WeepOctoboltTuning.RiftArmTipRatios[k] - 0.02f) * scaleEnv;
            OctoboltLightningDrawer.DrawAnimeLightningBolt(
                ref scope,
                riftCenter + dir * startR,
                riftCenter + dir * endR,
                WeepOctoboltTuning.RiftLightningTipHalfWidth + (tier - 1) * 0.45f,
                WeepOctoboltTuning.RiftLightningBranchHalfWidth,
                0.15f,
                flash * 0.35f + 0.08f,
                lightningFade * pulse * 0.74f * domainBoost,
                seed + k * 0.27f + jitterStep * 0.31f,
                jitterStep,
                includeBranches: true,
                jitterScale: 0.70f
            );
        }
    }

    private static void DrawBoundaryLightning(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 riftCenter,
        float tiltAngle,
        float seed,
        float visualHalf,
        int riftAge,
        float scaleEnv,
        float lightningFade,
        float domainBoost
    )
    {
        Span<float> sortedArmAngles = stackalloc float[4]
        {
            tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle,
            tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle,
            tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle + MathHelper.Pi,
            tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle + MathHelper.Pi,
        };
        int perimStep = riftAge / 3;
        for (int p = 0; p < 4; p++)
        {
            float gate = MathF.Sin(perimStep * 2.3f + p * 2.1f + seed * 29f);
            if (gate < -0.15f)
                continue;

            float a0 = sortedArmAngles[p] + 0.18f;
            float a1 = sortedArmAngles[(p + 1) % 4] - 0.18f;
            if (a1 < a0)
                a1 += MathHelper.TwoPi;
            float aMid = (a0 + a1) * 0.5f;
            float rArc =
                visualHalf
                * (0.475f + 0.025f * MathF.Abs(MathF.Cos(perimStep + p * 1.3f)))
                * scaleEnv;

            Vector2 pStart = riftCenter + a0.ToRotationVector2() * rArc;
            Vector2 pMid = riftCenter + aMid.ToRotationVector2() * (rArc * 1.03f);
            Vector2 pEnd = riftCenter + a1.ToRotationVector2() * (rArc * 1.01f);
            float arcAlpha =
                lightningFade
                * MathHelper.Clamp((gate + 0.25f) * 0.60f, 0.18f, 0.62f)
                * domainBoost;
            float arcSeed = seed + 0.55f + p * 0.19f + perimStep * 0.41f;

            OctoboltLightningDrawer.DrawAnimeLightningBolt(
                ref scope,
                pStart,
                pMid,
                WeepOctoboltTuning.RiftLightningArcHalfWidth,
                0f,
                0.20f,
                0.14f,
                arcAlpha,
                arcSeed,
                perimStep,
                includeBranches: false,
                jitterScale: 0.65f
            );
            OctoboltLightningDrawer.DrawAnimeLightningBolt(
                ref scope,
                pMid,
                pEnd,
                WeepOctoboltTuning.RiftLightningArcHalfWidth * 0.92f,
                0f,
                0.20f,
                0.12f,
                arcAlpha * 0.92f,
                arcSeed + 0.11f,
                perimStep,
                includeBranches: false,
                jitterScale: 0.65f
            );
        }
    }

    private static void DrawShardLightning(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 riftCenter,
        byte tier,
        float seed,
        float visualHalf,
        int riftAge,
        ReadOnlySpan<Vector2> liveShardCenters,
        float scaleEnv,
        float lightningFade,
        float domainBoost
    )
    {
        if (liveShardCenters.Length == 0)
            return;

        int maxShardArcs = WeepOctoboltTuning.RiftShardArcCounts[Math.Clamp(tier - 1, 0, 2)];
        int shardStep = riftAge / 3;
        for (int a = 0; a < maxShardArcs; a++)
        {
            int idx = Math.Abs(
                (shardStep * 3 + a * 5 + (int)(seed * 37f)) % liveShardCenters.Length
            );
            Vector2 targetPos = liveShardCenters[idx];
            Vector2 toShard = targetPos - riftCenter;
            float dist = toShard.Length();
            if (dist < visualHalf * 0.58f)
                continue;

            Vector2 dir = toShard / dist;
            Vector2 anchorPos = riftCenter + dir * (visualHalf * 0.48f * scaleEnv);
            float shardRimInset = MathF.Min(dist * 0.24f, visualHalf * 0.11f);
            Vector2 endPos = targetPos - dir * shardRimInset;
            if (Vector2.DistanceSquared(anchorPos, endPos) < 144f)
                continue;

            float arcPulse = 0.55f + 0.45f * MathF.Abs(MathF.Sin(riftAge * 0.31f + a * 2.4f));

            OctoboltLightningDrawer.DrawAnimeLightningBolt(
                ref scope,
                anchorPos,
                endPos,
                WeepOctoboltTuning.RiftLightningArcHalfWidth,
                0f,
                0.18f,
                0.18f,
                lightningFade * arcPulse * 0.65f * domainBoost,
                seed + 0.81f + a * 0.23f + shardStep * 0.37f,
                shardStep,
                includeBranches: false,
                jitterScale: 0.78f
            );
        }
    }
}
