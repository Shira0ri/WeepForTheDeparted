using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal static class OctoboltCrossRiftVisuals
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RiftVisualState(
        Vector2 Center,
        byte Tier,
        float TiltAngle,
        float Seed,
        int Timer,
        bool Initialized,
        bool DomainVisualReady,
        bool DomainRed,
        float DomainBlend,
        float VisualHalfSize,
        float PortalBackgroundFactor
    );

    internal static void DrawPortalBackground(
        ref OctoboltVfxRenderer.PassScope scope,
        in RiftVisualState state
    )
    {
        if (state.DomainRed || !state.DomainVisualReady)
            return;
        if (
            state.PortalBackgroundFactor <= 0.01f
            || !TryComputeRiftPhase(in state, out Vector4 phase, out float riftOpacity, out _)
        )
            return;

        Vector2 parallax = OctoboltVfxRenderer.ComputeRiftParallax(
            state.Center,
            state.VisualHalfSize
        );
        scope.DrawMiniDomainPortal(
            state.Center,
            state.VisualHalfSize,
            state.TiltAngle,
            phase,
            parallax,
            riftOpacity * state.PortalBackgroundFactor,
            state.Seed
        );

        int triCount = OctoboltCrossRiftShardGeometry.BuildShardBatch(
            state.Center,
            state.Tier,
            state.Timer,
            state.TiltAngle,
            state.Seed,
            state.VisualHalfSize,
            out var shardVerts,
            Span<Vector2>.Empty,
            out _
        );
        if (triCount > 0)
            scope.DrawPortalShards(
                shardVerts,
                triCount,
                state.TiltAngle,
                phase,
                parallax,
                riftOpacity,
                state.Seed,
                shardPass: 0f
            );
    }

    internal static void DrawForegroundOverlay(
        ref OctoboltVfxRenderer.PassScope scope,
        in RiftVisualState state
    )
    {
        if (state.DomainRed)
        {
            DrawDomainFinale(ref scope, in state);
            return;
        }

        scope.DomainRed = false;
        DrawImpactFrame(ref scope, in state);

        if (
            TryComputeRiftPhase(in state, out Vector4 phase, out float riftOpacity, out int riftAge)
        )
        {
            scope.DrawCrossRiftOverlay(
                state.Center,
                state.VisualHalfSize,
                state.TiltAngle,
                phase,
                riftOpacity,
                state.Seed
            );

            Span<Vector2> liveShardCenters =
                stackalloc Vector2[OctoboltCrossRiftShardGeometry.MaxShardCount];
            int triCount = OctoboltCrossRiftShardGeometry.BuildShardBatch(
                state.Center,
                state.Tier,
                state.Timer,
                state.TiltAngle,
                state.Seed,
                state.VisualHalfSize,
                out var shardVerts,
                liveShardCenters,
                out int liveShardCount
            );
            if (triCount > 0)
                scope.DrawPortalShards(
                    shardVerts,
                    triCount,
                    state.TiltAngle,
                    phase,
                    Vector2.Zero,
                    riftOpacity,
                    state.Seed,
                    shardPass: 1f
                );

            OctoboltCrossRiftLightningRenderer.DrawPerimeterAnimeLightning(
                ref scope,
                state.Center,
                state.Tier,
                state.TiltAngle,
                state.Seed,
                state.DomainBlend,
                state.VisualHalfSize,
                phase,
                riftOpacity,
                riftAge,
                liveShardCenters.Slice(0, liveShardCount)
            );
        }

        DrawCollapseGlint(ref scope, in state);
    }

    private static bool TryComputeRiftPhase(
        in RiftVisualState state,
        out Vector4 phase,
        out float riftOpacity,
        out int riftAge
    )
    {
        int start = WeepOctoboltTuning.RiftPortalStartTick;
        if (
            !state.Initialized
            || state.Timer < start
            || state.Timer >= WeepOctoboltTuning.RiftLifetime
        )
        {
            phase = Vector4.Zero;
            riftOpacity = 0f;
            riftAge = 0;
            return false;
        }

        riftAge = state.Timer - start;
        float ripNorm = MathHelper.Clamp(
            (state.Timer - start)
                / (float)Math.Max(1, WeepOctoboltTuning.RiftRipOpenEndTick - start),
            0f,
            1f
        );
        float openEase = 1f - MathF.Pow(1f - ripNorm, 3f);
        float overshoot = MathF.Sin(ripNorm * MathHelper.Pi) * 0.045f;
        float breathe =
            ripNorm >= 1f
                ? MathF.Sin(riftAge * 0.085f + state.Seed * MathHelper.TwoPi) * 0.016f
                : 0f;
        float openEnv = MathHelper.Clamp(openEase + overshoot + breathe, 0.05f, 1.06f);

        float collapseT = MathHelper.Clamp(
            (state.Timer - WeepOctoboltTuning.RiftCollapseStartTick)
                / (float)
                    Math.Max(
                        1,
                        WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick
                    ),
            0f,
            1f
        );

        float shockProg = MathHelper.Clamp(
            (state.Timer - WeepOctoboltTuning.RiftShockwaveStartTick)
                / (float)Math.Max(1, WeepOctoboltTuning.RiftShockwaveDuration),
            0f,
            1f
        );

        phase = new Vector4(openEnv, collapseT, shockProg, state.DomainBlend);
        riftOpacity = 1f - ChrysosEasing.SmoothStep((collapseT - 0.90f) / 0.10f);
        return riftOpacity > 0.005f;
    }

    private static void DrawDomainFinale(
        ref OctoboltVfxRenderer.PassScope scope,
        in RiftVisualState state
    )
    {
        scope.DomainRed = true;
        float age = MathF.Max(0f, state.Timer - 1f);
        float total = MathF.Max(1f, NaughtDomainAttackTuning.FinaleVisualTicks - 1f);
        float progress = MathHelper.Clamp(age / total, 0f, 1f);

        float popT = MathHelper.Clamp(
            age / NaughtDomainAttackTuning.FinaleSingularityPopTicks,
            0f,
            1f
        );
        float popScale = MathHelper.Lerp(
            NaughtDomainAttackTuning.FinaleSingularityPopMinScale,
            1f,
            popT
        );

        float holdTicks = NaughtDomainAttackTuning.FinaleSingularityHoldTicks;
        float collapseP =
            age <= holdTicks
                ? 0f
                : MathHelper.Clamp((age - holdTicks) / MathF.Max(1f, total - holdTicks), 0f, 1f);
        float collapseScale =
            1f
            - MathF.Pow(collapseP, NaughtDomainAttackTuning.FinaleSingularityCollapsePower)
                * (1f - NaughtDomainAttackTuning.FinaleSingularityCollapseFloor);
        float coreNormRadius =
            NaughtDomainAttackTuning.FinaleSingularityCoreNormRadius * popScale * collapseScale;
        float coreAlpha =
            1f - MathF.Pow(collapseP, NaughtDomainAttackTuning.FinaleSingularityAlphaPower);
        float accretionBoost = MathF.Pow(
            1f
                - MathHelper.Clamp(
                    progress * NaughtDomainAttackTuning.FinaleSingularityAccretionDecay,
                    0f,
                    1f
                ),
            NaughtDomainAttackTuning.FinaleSingularityAccretionPower
        );

        float domainTilt = MathF.Atan2(
            NihilityDomainVisualTuning.DiskShape.Y,
            NihilityDomainVisualTuning.DiskShape.X
        );

        scope.DrawDomainSingularity(
            state.Center,
            state.VisualHalfSize * NaughtDomainAttackTuning.FinaleSingularityQuadScale,
            domainTilt,
            progress,
            coreNormRadius,
            accretionBoost,
            coreAlpha,
            state.Seed
        );
    }

    private static void DrawCollapseGlint(
        ref OctoboltVfxRenderer.PassScope scope,
        in RiftVisualState state
    )
    {
        if (state.Timer < WeepOctoboltTuning.RiftCollapseGlintStartTick)
            return;

        float glintDur = Math.Max(
            1,
            WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseGlintStartTick
        );
        float glintProg = MathHelper.Clamp(
            (state.Timer - WeepOctoboltTuning.RiftCollapseGlintStartTick) / glintDur,
            0f,
            1f
        );
        scope.DrawStarGlint(
            state.Center,
            state.VisualHalfSize * 0.56f,
            state.TiltAngle + 0.14f,
            glintProg,
            1f,
            state.Seed + 0.41f
        );
        scope.DrawStarGlint(
            state.Center,
            state.VisualHalfSize * 0.30f,
            state.TiltAngle + MathHelper.PiOver4 + 0.14f,
            glintProg,
            0.85f,
            state.Seed + 0.83f
        );
    }

    private static void DrawImpactFrame(
        ref OctoboltVfxRenderer.PassScope scope,
        in RiftVisualState state
    )
    {
        if (state.Timer > WeepOctoboltTuning.RiftImpactTicks)
            return;

        float impactProg = MathHelper.Clamp(
            (state.Timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1),
            0f,
            1f
        );
        scope.DrawImpactShatter(
            state.Center,
            state.VisualHalfSize * 1.08f,
            state.TiltAngle,
            impactProg,
            1f,
            state.Seed
        );
    }
}
