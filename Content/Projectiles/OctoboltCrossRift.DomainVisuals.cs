using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift
{
    private void UpdateDomainFinaleLight()
    {
        if (timer >= NaughtDomainAttackTuning.FinaleVisualTicks)
            return;
        float life = 1f - timer / (float)NaughtDomainAttackTuning.FinaleVisualTicks;
        Lighting.AddLight(Projectile.Center, NaughtDomainAttackTuning.Deep * life);
        if (!Main.dedServ && life > 0.05f)
        {
            float horizonRadius =
                VisualHalfSize
                * NaughtDomainAttackTuning.FinaleSingularityQuadScale
                * NaughtDomainAttackTuning.FinaleSingularityCoreNormRadius
                * MathF.Min(1f, timer / NaughtDomainAttackTuning.FinaleSingularityPopTicks);
            ChrysosBlackHoleLensingSystem.QueueSingularity(
                new ChrysosBlackHoleLensingParams(
                    Projectile.Center,
                    horizonRadius,
                    1.25f * life,
                    0.26f,
                    NaughtDomainAttackTuning.Bright * (0.55f * life)
                )
            );
        }
    }

    private void DrawDomainFinale(ref OctoboltVfxRenderer.PassScope scope)
    {
        scope.DomainRed = true;
        float age = MathF.Max(0f, timer - 1f);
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

        // Exact +8.02 deg downward-right tilt matching BlackHoleSky.fx (d.y == 0 in +Y-down space).
        float domainTilt = MathF.Atan2(
            NihilityDomainVisualTuning.DiskShape.Y,
            NihilityDomainVisualTuning.DiskShape.X
        );

        scope.DrawDomainSingularity(
            Projectile.Center,
            VisualHalfSize * NaughtDomainAttackTuning.FinaleSingularityQuadScale,
            domainTilt,
            progress,
            coreNormRadius,
            accretionBoost,
            coreAlpha,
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
                    CasterProjectile.Slot(Projectile),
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
