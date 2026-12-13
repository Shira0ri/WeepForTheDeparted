using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash
{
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
            Projectile.owner,
            pos,
            vel,
            NaughtDomainAttackVisuals.Tint(col, domainRed),
            Main.rand.NextFloat(0.58f, 0.80f)
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (!initialized || timer <= 0 || timer >= lingerDuration || Owner == null || !Owner.active)
            return false;

        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);

        DrawCloneSlashAndRibbonVfx(wStart, wEnd);
        DrawMovingCollectorClone(wStart, wEnd);
        return false;
    }

    private void DrawCloneSlashAndRibbonVfx(Vector2 wStart, Vector2 wEnd)
    {
        var scope = OctoboltVfxRenderer.PassScope.Begin();
        scope.DomainRed = domainRed;
        if (!scope.IsValid)
            return;

        try
        {
            UnpackPose(srcPosePacked, out byte srcPose, out int srcDir);
            float g = Owner != null && Owner.gravDir < 0f ? -1f : 1f;
            OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(srcPose, srcDir, g);

            // 1. Local curved odachi crescent swing at the clone's spot + projected diagonal cut on target
            if (timer <= WeepOctoboltTuning.CollectorSlashVisualTicks)
            {
                float slashProg = MathHelper.Clamp(
                    (timer - 1f) / Math.Max(1f, WeepOctoboltTuning.CollectorSlashVisualTicks - 1f),
                    0f,
                    1f
                );
                float fade = 1f - slashProg;
                float flash = MathF.Max(0f, 1f - slashProg * 2.6f);

                float swingAngle = pose.CrescentAngleOffset + (srcDir < 0 ? MathHelper.Pi : 0f);
                scope.DrawCrescentArc(
                    wStart,
                    pose.CrescentRadius * (0.94f + 0.24f * slashProg),
                    swingAngle + srcDir * slashProg * 0.28f,
                    2.65f,
                    0.26f,
                    srcDir,
                    slashProg,
                    flash,
                    fade,
                    seed
                );

                DrawProjectedTargetCut(ref scope, wStart, srcPose, srcDir, slashProg, flash, fade);
            }

            if (!IsFinalLunge && timer <= travelTicks && (wEnd - wStart).LengthSquared() >= 16f)
                DrawCollectorSpeedRibbon(ref scope, wStart, wEnd);
        }
        finally
        {
            scope.End();
        }
    }

    private void DrawCollectorSpeedRibbon(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 wStart,
        Vector2 wEnd
    )
    {
        float rawU = MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f);
        float speedFactor = MathF.Pow(1f - rawU, 1.4f);
        if (speedFactor <= 0.08f)
            return;

        float headU = FlowEase(rawU);
        float tailU = FlowEase(MathF.Max(0f, rawU - 0.22f));
        var tailPos = Vector2.Lerp(wStart, wEnd, tailU);
        var headPos = Vector2.Lerp(wStart, wEnd, headU);
        scope.DrawRazorBeam(
            tailPos,
            headPos,
            WeepOctoboltTuning.CollectorRibbonHalfWidth,
            rawU,
            speedFactor * 0.65f,
            0.72f * speedFactor,
            seed + 0.23f
        );
    }

    private void DrawProjectedTargetCut(
        ref OctoboltVfxRenderer.PassScope scope,
        Vector2 wStart,
        byte srcPose,
        int srcDir,
        float slashProg,
        float flash,
        float fade
    )
    {
        float baseAng = (anchorWorld - wStart).SafeNormalize(Vector2.UnitX * srcDir).ToRotation();
        float poseTilt = ((srcPose % 2 == 0 ? 1f : -1f) * (0.45f + (srcPose % 3) * 0.24f));
        Vector2 cutDir = (baseAng + poseTilt).ToRotationVector2();
        float halfLen = WeepOctoboltTuning.CollectorTargetCutHalfLen * (0.88f + 0.36f * slashProg);

        scope.DrawRazorBeam(
            anchorWorld - cutDir * halfLen,
            anchorWorld + cutDir * halfLen,
            WeepOctoboltTuning.CollectorTargetCutHalfWidth * (0.65f + 0.35f * fade),
            slashProg,
            flash,
            fade * 0.96f,
            seed + 0.41f
        );
    }

    private void SpawnStrikeSparks()
    {
        GetSegmentWorldPoints(out Vector2 wStart, out _, out _);
        UnpackPose(srcPosePacked, out byte srcPose, out int srcDir);
        float baseAng = (anchorWorld - wStart).SafeNormalize(Vector2.UnitX * srcDir).ToRotation();
        float poseTilt = ((srcPose % 2 == 0 ? 1f : -1f) * (0.45f + (srcPose % 3) * 0.24f));
        Vector2 cutDir = (baseAng + poseTilt).ToRotationVector2();

        for (int i = 0; i < 6; i++)
        {
            Vector2 vel =
                cutDir * Main.rand.NextFloat(3.5f, 7.2f) * (i % 2 == 0 ? 1f : -1f)
                + Main.rand.NextVector2Circular(1.8f, 1.8f);
            Color col = i < 2 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Projectile.owner,
                anchorWorld,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.88f
            );
        }
    }
}
