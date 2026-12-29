using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Pure static visual presenter for NaughtCycleSlash direct-pass seams, glints,
/// double-strand jagged lightning hops, and strike/runner sparks.
/// </summary>
internal static class OctoboltCycleSlashVisuals
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct State(
        Vector2 AnchorWorld,
        Vector2 WorldStart,
        Vector2 WorldEnd,
        float SeamAngle,
        float Escalate,
        float Seed,
        int Timer,
        int TravelTicks,
        int StrikeTick,
        int LingerDuration,
        int SrcDirection,
        bool StartWorldFixed,
        bool IsFinalLunge,
        bool DomainRed
    );

    internal static float FlowEase(float rawU)
    {
        float clamped = MathHelper.Clamp(rawU, 0f, 1f);
        return 1f - MathF.Pow(1f - clamped, WeepOctoboltTuning.CollectorFlowEasePower);
    }

    internal static void DrawSlashVfx(ref OctoboltVfxRenderer.PassScope scope, in State state)
    {
        scope.DomainRed = state.DomainRed;

        DrawCollectorCleaveSeam(ref scope, in state);
        DrawCollectorTargetImpact(ref scope, in state);

        if (state.IsFinalLunge)
        {
            DrawFinalTargetCrescent(ref scope, in state);
            return;
        }

        if (
            state.StartWorldFixed
            && state.Escalate <= 0.01f
            && state.Timer <= WeepOctoboltTuning.CollectorLaunchGlintTicks
        )
        {
            float launchProg = MathHelper.Clamp(
                (state.Timer - 1f) / Math.Max(1f, WeepOctoboltTuning.CollectorLaunchGlintTicks),
                0f,
                1f
            );
            float launchAngle =
                (state.WorldEnd - state.WorldStart).LengthSquared() >= 16f
                    ? (state.WorldEnd - state.WorldStart).ToRotation()
                    : state.SeamAngle;
            scope.DrawStarGlint(
                state.WorldStart,
                WeepOctoboltTuning.CollectorLaunchStarHalfSize,
                launchAngle,
                launchProg,
                1f,
                state.Seed + 0.11f
            );
        }

        if ((state.WorldEnd - state.WorldStart).LengthSquared() < 16f)
            return;

        DrawCollectorLightningHop(ref scope, in state);
    }

    internal static void SpawnRunnerSparks(
        int casterSlot,
        Vector2 worldStart,
        Vector2 worldEnd,
        int timer,
        int travelTicks,
        bool domainRed
    )
    {
        if ((worldEnd - worldStart).LengthSquared() < 16f)
            return;

        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, travelTicks), 0f, 1f);
        if (rawU > 0.75f)
            return;

        var pos = Vector2.Lerp(worldStart, worldEnd, FlowEase(rawU));
        Vector2 dir = (worldEnd - worldStart).SafeNormalize(Vector2.UnitX);
        Color col =
            timer % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
        Vector2 vel =
            -dir * Main.rand.NextFloat(2.0f, 4.4f) + Main.rand.NextVector2Circular(1.3f, 1.3f);
        WeepParticles.SpawnNaught<VoidSparkPrt>(
            casterSlot,
            pos,
            vel,
            NaughtDomainAttackVisuals.Tint(col, domainRed),
            Main.rand.NextFloat(0.58f, 0.80f)
        );
    }

    internal static void SpawnStrikeSparks(
        int casterSlot,
        Vector2 anchorWorld,
        float seamAngle,
        float escalate,
        bool domainRed
    )
    {
        Vector2 cutDir = seamAngle.ToRotationVector2();
        int count = 8 + (int)MathF.Round(escalate * 7f);
        float speedScale = 1f + escalate * 0.45f;

        for (int i = 0; i < count; i++)
        {
            Vector2 vel =
                cutDir * Main.rand.NextFloat(4.2f, 8.2f) * speedScale * (i % 2 == 0 ? 1f : -1f)
                + Main.rand.NextVector2Circular(2.0f, 2.0f);
            Color col =
                i < count / 3 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                casterSlot,
                anchorWorld,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.90f + 0.16f * escalate
            );
        }
    }

    private static void DrawCollectorLightningHop(
        ref OctoboltVfxRenderer.PassScope scope,
        in State state
    )
    {
        int totalTicks = state.TravelTicks + WeepOctoboltTuning.CollectorLightningFadeTicks;
        if (state.Timer > totalTicks)
            return;

        float rawU = MathHelper.Clamp(state.Timer / (float)Math.Max(1, state.TravelTicks), 0f, 1f);
        Vector2 boltEnd =
            state.Timer <= state.TravelTicks
                ? Vector2.Lerp(state.WorldStart, state.WorldEnd, FlowEase(rawU))
                : state.WorldEnd;
        float postFade =
            state.Timer <= state.TravelTicks
                ? 1f
                : MathHelper.Clamp(
                    1f
                        - (state.Timer - state.TravelTicks)
                            / (float)Math.Max(1, WeepOctoboltTuning.CollectorLightningFadeTicks),
                    0f,
                    1f
                );
        float prog = MathHelper.Clamp(state.Timer / (float)Math.Max(1, totalTicks), 0f, 1f);
        float widthScale = 0.90f + 0.25f * state.Escalate;

        OctoboltLightningDrawer.DrawAnimeLightningBolt(
            ref scope,
            state.WorldStart,
            boltEnd,
            WeepOctoboltTuning.CollectorLightningHalfWidth * widthScale,
            WeepOctoboltTuning.CollectorLightningBranchHalfWidth * widthScale,
            prog * 0.75f,
            0.14f + 0.24f * postFade,
            0.86f * postFade,
            state.Seed + 0.17f,
            state.Timer / 2,
            includeBranches: true,
            jitterScale: 0.85f
        );

        if (state.Timer <= state.TravelTicks)
        {
            OctoboltLightningDrawer.DrawAnimeLightningBolt(
                ref scope,
                state.WorldStart,
                boltEnd,
                WeepOctoboltTuning.CollectorArcCompanionHalfWidth * widthScale,
                0f,
                prog * 0.55f,
                0.20f,
                0.56f * postFade,
                state.Seed + 0.53f,
                (state.Timer + 1) / 2,
                includeBranches: false,
                jitterScale: 1.05f
            );
        }
    }

    private static void DrawCollectorCleaveSeam(
        ref OctoboltVfxRenderer.PassScope scope,
        in State state
    )
    {
        float ageTicks = MathF.Max(0f, state.Timer - 1f);
        int remaining = state.LingerDuration - state.Timer;
        float snapFade =
            remaining <= WeepOctoboltTuning.CollectorSeamSnapTicks
                ? MathHelper.Clamp(
                    remaining / (float)Math.Max(1, WeepOctoboltTuning.CollectorSeamSnapTicks),
                    0f,
                    1f
                )
                : 1f;
        float halfLen = MathHelper.Lerp(
            WeepOctoboltTuning.CollectorTargetCutHalfLen,
            WeepOctoboltTuning.CollectorTargetCutMaxHalfLen,
            state.Escalate
        );
        float halfWidth = MathHelper.Lerp(
            WeepOctoboltTuning.CollectorTargetCutHalfWidth,
            WeepOctoboltTuning.CollectorTargetCutMaxHalfWidth,
            state.Escalate
        );
        scope.DrawCleaveSeam(
            state.AnchorWorld,
            state.SeamAngle,
            halfLen,
            halfWidth,
            ageTicks,
            snapFade,
            state.Seed + 0.41f,
            flashBoost: state.Escalate * 0.45f
        );
    }

    private static void DrawCollectorTargetImpact(
        ref OctoboltVfxRenderer.PassScope scope,
        in State state
    )
    {
        int impactAge = state.Timer - state.StrikeTick;
        if (impactAge < 0 || impactAge >= WeepOctoboltTuning.CollectorTargetGlintTicks)
            return;

        float prog = MathHelper.Clamp(
            impactAge / (float)Math.Max(1, WeepOctoboltTuning.CollectorTargetGlintTicks),
            0f,
            1f
        );
        float halfSize = MathHelper.Lerp(
            WeepOctoboltTuning.CollectorTargetGlintMinHalfSize,
            WeepOctoboltTuning.CollectorTargetGlintMaxHalfSize,
            state.Escalate
        );
        scope.DrawStarGlint(
            state.AnchorWorld,
            halfSize,
            state.SeamAngle,
            prog,
            1f,
            state.Seed + 0.63f
        );
    }

    private static void DrawFinalTargetCrescent(
        ref OctoboltVfxRenderer.PassScope scope,
        in State state
    )
    {
        int impactAge = state.Timer - state.StrikeTick;
        if (impactAge < 0 || impactAge >= WeepOctoboltTuning.CollectorFinalCrescentTicks)
            return;

        float prog = MathHelper.Clamp(
            impactAge / (float)Math.Max(1, WeepOctoboltTuning.CollectorFinalCrescentTicks),
            0f,
            1f
        );
        float flash = MathHelper.Clamp(1f - prog * 1.6f, 0f, 1f);
        scope.DrawCrescentArc(
            state.AnchorWorld,
            WeepOctoboltTuning.CollectorFinalCrescentRadius,
            state.SeamAngle,
            WeepOctoboltTuning.CollectorFinalCrescentArcSpan,
            WeepOctoboltTuning.CollectorFinalCrescentThick,
            state.SrcDirection,
            prog,
            flash,
            0.96f,
            state.Seed + 0.81f,
            ellipseY: WeepOctoboltTuning.CollectorFinalCrescentEllipseY
        );
    }
}
