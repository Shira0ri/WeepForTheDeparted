using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash : ICycleSlashRenderable, IDomainWaterReflectable
{
    bool ICycleSlashRenderable.IsRenderActive => Projectile.active;
    int ICycleSlashRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    bool ICycleSlashRenderable.IsSlashVfxVisible => IsSlashVfxVisible;

    void ICycleSlashRenderable.DrawSlashVfxDirect()
    {
        if (OctoboltVfxRenderer.HasActiveScope)
            DrawSlashVfxDirect(ref OctoboltVfxRenderer.ActiveScopeRef);
    }

    int IDomainWaterReflectable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);

    bool IDomainWaterReflectable.DrawWaterReflection(ref Color lightColor) =>
        PreDraw(ref lightColor);

    private static float FlowEase(float rawU)
    {
        float clamped = MathHelper.Clamp(rawU, 0f, 1f);
        return 1f - MathF.Pow(1f - clamped, WeepOctoboltTuning.CollectorFlowEasePower);
    }

    private void GetSegmentWorldPoints(
        out Vector2 worldStart,
        out Vector2 worldMid,
        out Vector2 worldEnd
    )
    {
        worldStart = StartWorldFixed ? startOffset : anchorWorld + startOffset;
        worldEnd = EndWorldFixed ? endOffset : anchorWorld + endOffset;
        worldMid = anchorWorld + midOffset;
    }

    private void SpawnRunnerSparks()
    {
        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        if ((wEnd - wStart).LengthSquared() < 16f)
            return;

        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f);
        if (rawU > 0.75f)
            return;

        var pos = Vector2.Lerp(wStart, wEnd, FlowEase(rawU));
        Vector2 dir = (wEnd - wStart).SafeNormalize(Vector2.UnitX);
        Color col =
            timer % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
        Vector2 vel =
            -dir * Main.rand.NextFloat(2.0f, 4.4f) + Main.rand.NextVector2Circular(1.3f, 1.3f);
        WeepParticles.SpawnNaught<VoidSparkPrt>(
            CasterProjectile.Slot(Projectile),
            pos,
            vel,
            NaughtDomainAttackVisuals.Tint(col, domainRed),
            Main.rand.NextFloat(0.58f, 0.80f)
        );
    }

    internal bool IsSlashVfxVisible =>
        initialized && timer > 0 && timer < lingerDuration && Owner != null && Owner.active;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !IsSlashVfxVisible)
            return false;

        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        DrawMovingCollectorClone(wStart, wEnd);
        return false;
    }

    internal void DrawSlashVfxDirect(ref OctoboltVfxRenderer.PassScope scope)
    {
        if (!IsSlashVfxVisible)
            return;

        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        scope.DomainRed = domainRed;

        // 1. Escalating straight cleave seam held as a razor lattice until Cross-Rift snaps it
        DrawCollectorCleaveSeam(ref scope);
        DrawCollectorTargetImpact(ref scope);

        if (IsFinalLunge)
        {
            DrawFinalTargetCrescent(ref scope);
            return;
        }

        if (
            StartWorldFixed
            && Escalate <= 0.01f
            && timer <= WeepOctoboltTuning.CollectorLaunchGlintTicks
        )
        {
            float launchProg = MathHelper.Clamp(
                (timer - 1f) / Math.Max(1f, WeepOctoboltTuning.CollectorLaunchGlintTicks),
                0f,
                1f
            );
            float launchAngle =
                (wEnd - wStart).LengthSquared() >= 16f ? (wEnd - wStart).ToRotation() : SeamAngle;
            scope.DrawStarGlint(
                wStart,
                WeepOctoboltTuning.CollectorLaunchStarHalfSize,
                launchAngle,
                launchProg,
                1f,
                seed + 0.11f
            );
        }

        if ((wEnd - wStart).LengthSquared() < 16f)
            return;

        if (timer <= travelTicks)
            DrawCollectorSpeedRibbon(ref scope, wStart, wEnd);

        DrawCollectorLightningHop(ref scope, wStart, wEnd);
    }

    private void DrawCollectorSpeedRibbon(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 wStart,
        Vector2 wEnd
    )
    {
        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f);
        float speedFactor = MathF.Pow(1f - rawU, 1.15f);
        if (speedFactor <= 0.06f)
            return;

        float headU = FlowEase(rawU);
        float tailU = FlowEase(MathF.Max(0f, rawU - WeepOctoboltTuning.CollectorRibbonTailSpan));
        var tailPos = Vector2.Lerp(wStart, wEnd, tailU);
        var headPos = Vector2.Lerp(wStart, wEnd, headU);
        scope.DrawRazorBeam(
            tailPos,
            headPos,
            WeepOctoboltTuning.CollectorRibbonHalfWidth * (0.85f + 0.30f * Escalate),
            rawU * 0.72f,
            0.35f + 0.65f * speedFactor,
            0.94f * MathF.Min(1f, speedFactor * 1.15f),
            seed + 0.23f
        );
    }

    private void DrawCollectorLightningHop(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 wStart,
        Vector2 wEnd
    )
    {
        int totalTicks = travelTicks + WeepOctoboltTuning.CollectorLightningFadeTicks;
        if (timer > totalTicks)
            return;

        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f);
        Vector2 boltEnd = timer <= travelTicks ? Vector2.Lerp(wStart, wEnd, FlowEase(rawU)) : wEnd;
        float postFade =
            timer <= travelTicks
                ? 1f
                : MathHelper.Clamp(
                    1f
                        - (timer - travelTicks)
                            / (float)Math.Max(1, WeepOctoboltTuning.CollectorLightningFadeTicks),
                    0f,
                    1f
                );
        float prog = MathHelper.Clamp(timer / (float)Math.Max(1, totalTicks), 0f, 1f);
        float widthScale = 0.90f + 0.28f * Escalate;
        scope.DrawAnimeLightningBolt(
            wStart,
            boltEnd,
            WeepOctoboltTuning.CollectorLightningHalfWidth * widthScale,
            WeepOctoboltTuning.CollectorLightningBranchHalfWidth * widthScale,
            prog * 0.75f,
            0.45f + 0.55f * postFade,
            0.92f * postFade,
            seed + 0.17f,
            timer / 2,
            includeBranches: true
        );
    }

    private void DrawCollectorCleaveSeam(ref OctoboltVfxRenderer.PassScope scope)
    {
        float ageTicks = MathF.Max(0f, timer - 1f);
        int remaining = lingerDuration - timer;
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
            Escalate
        );
        float halfWidth = MathHelper.Lerp(
            WeepOctoboltTuning.CollectorTargetCutHalfWidth,
            WeepOctoboltTuning.CollectorTargetCutMaxHalfWidth,
            Escalate
        );
        scope.DrawCleaveSeam(
            anchorWorld,
            SeamAngle,
            halfLen,
            halfWidth,
            ageTicks,
            snapFade,
            seed + 0.41f,
            flashBoost: Escalate * 0.45f
        );
    }

    private void DrawCollectorTargetImpact(ref OctoboltVfxRenderer.PassScope scope)
    {
        int impactAge = timer - strikeTick;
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
            Escalate
        );
        scope.DrawStarGlint(anchorWorld, halfSize, SeamAngle, prog, 1f, seed + 0.63f);
    }

    private void DrawFinalTargetCrescent(ref OctoboltVfxRenderer.PassScope scope)
    {
        int impactAge = timer - strikeTick;
        if (impactAge < 0 || impactAge >= WeepOctoboltTuning.CollectorFinalCrescentTicks)
            return;

        float prog = MathHelper.Clamp(
            impactAge / (float)Math.Max(1, WeepOctoboltTuning.CollectorFinalCrescentTicks),
            0f,
            1f
        );
        UnpackPose(srcPosePacked, out _, out int srcDir);
        float flash = MathHelper.Clamp(1f - prog * 1.6f, 0f, 1f);
        scope.DrawCrescentArc(
            anchorWorld,
            WeepOctoboltTuning.CollectorFinalCrescentRadius,
            SeamAngle,
            WeepOctoboltTuning.CollectorFinalCrescentArcSpan,
            WeepOctoboltTuning.CollectorFinalCrescentThick,
            srcDir,
            prog,
            flash,
            0.96f,
            seed + 0.81f,
            ellipseY: WeepOctoboltTuning.CollectorFinalCrescentEllipseY
        );
    }

    private void SpawnStrikeSparks()
    {
        Vector2 cutDir = SeamAngle.ToRotationVector2();
        int count = 8 + (int)MathF.Round(Escalate * 7f);
        float speedScale = 1f + Escalate * 0.45f;

        for (int i = 0; i < count; i++)
        {
            Vector2 vel =
                cutDir * Main.rand.NextFloat(4.2f, 8.2f) * speedScale * (i % 2 == 0 ? 1f : -1f)
                + Main.rand.NextVector2Circular(2.0f, 2.0f);
            Color col =
                i < count / 3 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                anchorWorld,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.90f + 0.16f * Escalate
            );
        }
    }
}
