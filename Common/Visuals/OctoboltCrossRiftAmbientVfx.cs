using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

internal static class OctoboltCrossRiftAmbientVfx
{
    internal static bool CaptureDomainRed(int ownerSlot, Vector2 center) =>
        NaughtDomainAttackVisuals.Capture(ownerSlot, center);

    internal static void UpdatePartialDomainBlend(
        Vector2 center,
        ref float domainBlend,
        ref bool domainBlendInitialized
    )
    {
        if (Main.dedServ)
            return;

        bool inDomain =
            NihilityDomainSystem.IsPartialDomain
            && NihilityDomainSystem.DomainIntensity > 0.02f
            && NihilityDomainSystem.IsPositionInsideDomain(center);
        float targetBlend = inDomain
            ? MathHelper.Clamp(NihilityDomainSystem.DomainIntensity, 0f, 1f)
            : 0f;

        if (!domainBlendInitialized)
        {
            domainBlend = targetBlend;
            domainBlendInitialized = true;
            return;
        }

        domainBlend = MathHelper.Lerp(
            domainBlend,
            targetBlend,
            WeepOctoboltTuning.RiftDomainFadeRate
        );
        if (MathF.Abs(domainBlend - targetBlend) < 0.005f)
            domainBlend = targetBlend;
    }

    internal static void UpdateDomainFinaleLight(Vector2 center, int timer, float visualHalfSize)
    {
        if (Main.dedServ || timer >= NaughtDomainAttackTuning.FinaleVisualTicks)
            return;

        float life = 1f - timer / (float)NaughtDomainAttackTuning.FinaleVisualTicks;
        Lighting.AddLight(center, NaughtDomainAttackTuning.Deep * life);
        if (life > 0.05f)
        {
            float horizonRadius =
                visualHalfSize
                * NaughtDomainAttackTuning.FinaleSingularityQuadScale
                * NaughtDomainAttackTuning.FinaleSingularityCoreNormRadius
                * MathF.Min(1f, timer / NaughtDomainAttackTuning.FinaleSingularityPopTicks);
            ChrysosBlackHoleLensing.QueueSingularity(
                new ChrysosBlackHoleLensingParams(
                    center,
                    horizonRadius,
                    1.25f * life,
                    0.26f,
                    NaughtDomainAttackTuning.Bright * (0.55f * life)
                )
            );
        }
    }

    internal static void UpdateAmbientLightAndEmbers(
        int ownerSlot,
        Vector2 center,
        byte tier,
        int timer,
        float halfSize
    )
    {
        if (Main.dedServ)
            return;

        float collapseT = MathHelper.Clamp(
            (timer - WeepOctoboltTuning.RiftCollapseStartTick)
                / (float)
                    Math.Max(
                        1,
                        WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick
                    ),
            0f,
            1f
        );
        float lightEnv = MathHelper.Clamp(timer / 10f, 0.25f, 1f) * (1f - collapseT * collapseT);
        Lighting.AddLight(
            center,
            new Vector3(0.86f, 0.36f, 1.48f) * lightEnv * (0.85f + 0.18f * tier)
        );

        if (timer >= 10 && timer < WeepOctoboltTuning.RiftCollapseStartTick)
        {
            int cadence = tier >= 2 ? 2 : 3;
            if (timer % cadence == 0)
                SpawnHoldEmbers(ownerSlot, center, tier, halfSize);
        }
        else if (
            timer >= WeepOctoboltTuning.RiftCollapseStartTick
            && timer <= WeepOctoboltTuning.RiftCollapseGlintStartTick + 6
            && timer % 2 == 0
        )
        {
            for (int i = 0; i < 2; i++)
            {
                float ang = Main.rand.NextFloat(MathHelper.TwoPi);
                float dist =
                    halfSize * Main.rand.NextFloat(0.42f, 0.88f) * (1f - collapseT * 0.55f);
                Vector2 dir = ang.ToRotationVector2();
                Vector2 spawnPos = center + dir * dist;
                Vector2 vel = -dir * Main.rand.NextFloat(6.5f, 12.5f);
                Color col =
                    i == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
                WeepParticles
                    .SpawnNaught<VoidSparkPrt>(
                        ownerSlot,
                        spawnPos,
                        vel,
                        col,
                        Main.rand.NextFloat(0.65f, 1.05f)
                    )
                    ?.Configure(Main.rand.Next(10, 16), col, 1.25f);
            }
        }
    }

    internal static void SpawnDetonationSparks(
        int ownerSlot,
        Vector2 center,
        byte tier,
        int timer,
        bool domainRed
    )
    {
        if (Main.dedServ)
            return;

        if (domainRed)
        {
            SpawnDomainFinaleSparks(ownerSlot, center, timer);
            return;
        }

        int sparkCount = 16 + tier * 8;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang = MathHelper.TwoPi * i / sparkCount + Main.rand.NextFloat(-0.12f, 0.12f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(6.0f, 15.5f);
            Color col =
                i % 3 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                ownerSlot,
                center,
                vel,
                col,
                Main.rand.NextFloat(0.95f, 1.45f)
            );
        }
    }

    private static void SpawnHoldEmbers(int ownerSlot, Vector2 center, byte tier, float halfSize)
    {
        int count = tier >= 3 ? 2 : 1;
        for (int i = 0; i < count; i++)
        {
            float ang = Main.rand.NextFloat(MathHelper.TwoPi);
            float dist = halfSize * Main.rand.NextFloat(0.56f, 1.04f);
            Vector2 dir = ang.ToRotationVector2();
            Vector2 tangent = new(-dir.Y, dir.X);
            Vector2 spawnPos = center + dir * dist;
            Vector2 vel =
                -dir * Main.rand.NextFloat(1.4f, 2.8f) + tangent * Main.rand.NextFloat(-0.9f, 0.9f);
            Color col = Main.rand.NextBool(3)
                ? WeepOctoboltTuning.HotLavender
                : WeepOctoboltTuning.ElectricViolet;
            WeepParticles
                .SpawnNaught<VoidSparkPrt>(
                    ownerSlot,
                    spawnPos,
                    vel,
                    col,
                    Main.rand.NextFloat(0.45f, 0.78f)
                )
                ?.Configure(Main.rand.Next(24, 38), col, 0.85f);
        }
    }

    private static void SpawnDomainFinaleSparks(int ownerSlot, Vector2 center, int timer)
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
                    ownerSlot,
                    center,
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
