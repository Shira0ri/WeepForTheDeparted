using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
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

        // 1. Ult-style straight cleave seam held as a razor lattice until Cross-Rift snaps it
        DrawCollectorCleaveSeam(ref scope);

        if (!IsFinalLunge && timer <= travelTicks && (wEnd - wStart).LengthSquared() >= 16f)
            DrawCollectorSpeedRibbon(ref scope, wStart, wEnd);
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
        scope.DrawCleaveSeam(
            anchorWorld,
            SeamAngle,
            WeepOctoboltTuning.CollectorTargetCutHalfLen,
            WeepOctoboltTuning.CollectorTargetCutHalfWidth,
            ageTicks,
            snapFade,
            seed + 0.41f
        );
    }

    private void SpawnStrikeSparks()
    {
        Vector2 cutDir = SeamAngle.ToRotationVector2();

        for (int i = 0; i < 6; i++)
        {
            Vector2 vel =
                cutDir * Main.rand.NextFloat(3.5f, 7.2f) * (i % 2 == 0 ? 1f : -1f)
                + Main.rand.NextVector2Circular(1.8f, 1.8f);
            Color col = i < 2 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                anchorWorld,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.88f
            );
        }
    }
}
