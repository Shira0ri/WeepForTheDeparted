using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private void UpdateDomainFinaleLight()
    {
        if (timer < NaughtDomainAttackTuning.FinaleVisualTicks)
            Lighting.AddLight(
                Projectile.Center,
                NaughtDomainAttackTuning.Deep
                    * (1f - timer / (float)NaughtDomainAttackTuning.FinaleVisualTicks)
            );
    }

    private void DrawDomainFinale(ref OctoboltVfxRenderer.PassScope scope)
    {
        scope.DomainRed = true;
        float progress = MathHelper.Clamp(
            (timer - 1f) / (NaughtDomainAttackTuning.FinaleVisualTicks - 1f),
            0f,
            1f
        );
        float opacity = 1f - progress;
        float flash = MathHelper.Clamp(
            1f - (timer - 1f) / WeepOctoboltTuning.RiftImpactTicks,
            0f,
            1f
        );
        DrawDomainCrossArm(
            ref scope,
            WeepOctoboltTuning.RiftPrimaryArmAngle,
            progress,
            flash,
            opacity
        );
        DrawDomainCrossArm(
            ref scope,
            WeepOctoboltTuning.RiftSecondaryArmAngle,
            progress,
            flash,
            opacity
        );
        scope.DrawStarGlint(
            Projectile.Center,
            VisualHalfSize * NaughtDomainAttackTuning.FinaleGlintScale,
            tiltAngle,
            progress,
            opacity,
            seed
        );
    }

    private void DrawDomainCrossArm(
        ref OctoboltVfxRenderer.PassScope scope,
        float angle,
        float progress,
        float flash,
        float opacity
    )
    {
        Vector2 axis = (angle + tiltAngle).ToRotationVector2() * VisualHalfSize;
        scope.DrawRazorBeam(
            Projectile.Center - axis,
            Projectile.Center + axis,
            NaughtDomainAttackTuning.FinaleBeamHalfWidth,
            progress,
            flash,
            opacity,
            seed
        );
    }

    private void SpawnDomainFinaleSparks()
    {
        int lifetime = Math.Min(
            NaughtDomainAttackTuning.FinaleSparkLifetime,
            NaughtDomainAttackTuning.FinaleVisualTicks - timer
        );
        if (lifetime <= 0)
            return;
        for (int i = 0; i < NaughtDomainAttackTuning.FinaleSparkCount; i++)
        {
            float angle = MathHelper.TwoPi * i / NaughtDomainAttackTuning.FinaleSparkCount;
            Color color =
                (i & 1) == 0 ? NaughtDomainAttackTuning.WhiteHot : NaughtDomainAttackTuning.Crimson;
            WeepParticles
                .SpawnNaught<VoidSparkPrt>(
                    Projectile.owner,
                    Projectile.Center,
                    angle.ToRotationVector2()
                        * Main.rand.NextFloat(
                            NaughtDomainAttackTuning.FinaleSparkMinSpeed,
                            NaughtDomainAttackTuning.FinaleSparkMaxSpeed
                        ),
                    color,
                    1f
                )
                ?.Configure(lifetime, color);
        }
    }
}
