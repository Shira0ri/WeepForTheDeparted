using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtCloneVfx
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct MirrorRainbladeArcSpec(
        float SlashAngle,
        int FlipDir,
        Vector3 ColHot,
        Vector3 ColBright,
        Vector3 ColDeep,
        Vector3 ColDark
    );

    internal static MirrorRainbladeArcSpec BuildMirrorRainbladeArcSpec(int slashStage, Vector2 dir)
    {
        bool facingRight = dir.X >= 0f;
        float slashAngle = slashStage switch
        {
            0 => facingRight ? -0.35f : MathHelper.Pi + 0.35f,
            1 => facingRight ? 0.35f : MathHelper.Pi - 0.35f,
            _ => facingRight ? 0.05f : MathHelper.Pi - 0.05f,
        };
        int baseFlip = facingRight ? 1 : -1;
        int flipDir = slashStage == 1 ? -baseFlip : baseFlip;
        return new MirrorRainbladeArcSpec(
            slashAngle,
            flipDir,
            new Vector3(1.0f, 0.94f, 0.98f),
            slashStage == 2 ? new Vector3(0.95f, 0.14f, 0.32f) : new Vector3(0.84f, 0.18f, 0.98f),
            new Vector3(0.46f, 0.04f, 0.58f),
            new Vector3(0.10f, 0.01f, 0.14f)
        );
    }

    internal static void SpawnCollectionPulseSparks(int ownerSlot, Vector2 center, bool domainRed)
    {
        if (Main.dedServ)
            return;

        int sparkCount = WeepOctoboltTuning.CloneShatterSparkCount;
        for (int i = 0; i < sparkCount; i++)
        {
            float ang =
                (i / (float)sparkCount) * MathHelper.TwoPi + Main.rand.NextFloat(-0.22f, 0.22f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(4.5f, 8.8f);
            Color col =
                i % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                ownerSlot,
                center,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.98f
            );
        }
    }

    internal static void SpawnSyncDissipatePetal(int ownerSlot, Vector2 center)
    {
        if (Main.dedServ)
            return;

        Vector2 pVel = Main.rand.NextVector2Circular(2.4f, 2.4f) - Vector2.UnitY * 0.8f;
        WeepParticles.SpawnNaught<CrimsonPetalPrt>(
            ownerSlot,
            center,
            pVel,
            new Color(245, 30, 55, 220),
            0.85f
        );
    }

    internal static void EmitAmbientEffects(
        int ownerSlot,
        Vector2 position,
        int width,
        int height,
        Vector2 center,
        int age,
        bool domainRed
    )
    {
        if (Main.dedServ)
            return;

        if (age % 18 == 0)
        {
            Vector2 dustPos =
                position + new Vector2(Main.rand.NextFloat(width), Main.rand.NextFloat(height));
            Vector2 vel = -Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.0f);
            Color col = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                ownerSlot,
                dustPos,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.65f
            );
        }

        Lighting.AddLight(
            center,
            domainRed ? NaughtDomainAttackTuning.CloneLight : new Vector3(0.25f, 0.08f, 0.35f)
        );
    }

    internal static void SpawnStrikeMicroArc(
        int ownerSlot,
        Vector2 strikeCenter,
        Vector2 strikeDir,
        bool domainRed
    )
    {
        if (!domainRed)
            return;

        NaughtDomainAttackLightning.SpawnCloneMicroArc(ownerSlot, strikeCenter, strikeDir);
    }

    internal static void SpawnCrossSlashReleaseVfx(
        int ownerSlot,
        Vector2 centerPos,
        Vector2 strikeDir,
        bool domainRed
    )
    {
        SpawnCrossSlashPetals(ownerSlot, centerPos);
        SpawnStrikeMicroArc(ownerSlot, centerPos, strikeDir, domainRed);
    }

    internal static void SpawnCrossSlashPetals(int ownerSlot, Vector2 centerPos)
    {
        if (Main.dedServ)
            return;

        for (int p = 0; p < 6; p++)
        {
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                ownerSlot,
                centerPos,
                Main.rand.NextVector2Circular(4f, 4f),
                new Color(238, 26, 56),
                0.90f
            );
        }
    }

    internal static void SpawnCollectorLaunchSparks(int ownerSlot, Vector2 center, bool domainRed)
    {
        if (Main.dedServ)
            return;

        int count = WeepOctoboltTuning.CloneLaunchSparkCount;
        for (int i = 0; i < count; i++)
        {
            float ang = (i / (float)count) * MathHelper.TwoPi + Main.rand.NextFloat(-0.24f, 0.24f);
            Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(4.2f, 8.2f);
            Color col =
                i % 2 == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                ownerSlot,
                center,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                0.92f
            );
        }
    }

    internal static void PlayDispersionEffects(
        int ownerSlot,
        Vector2 center,
        bool hasCrucible,
        bool crucibleHasBurningTarget,
        bool syncDissipating,
        bool domainRed
    )
    {
        if (Main.dedServ)
            return;

        if (hasCrucible)
        {
            Color burstTint = crucibleHasBurningTarget
                ? new Color(255, 55, 115)
                : new Color(195, 55, 255);
            WeepParticles
                .SpawnNaught<DimensionalExplosionPrt>(
                    ownerSlot,
                    center,
                    Vector2.Zero,
                    Color.White,
                    0.72f
                )
                ?.Configure(20, NaughtDomainAttackVisuals.Tint(burstTint, domainRed));
        }

        int sparkCount = hasCrucible ? 12 : 8;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(
                hasCrucible ? 4.8f : 3.5f,
                hasCrucible ? 4.8f : 3.5f
            );
            Color col = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                ownerSlot,
                center,
                vel,
                NaughtDomainAttackVisuals.Tint(col, domainRed),
                hasCrucible ? 0.95f : 0.85f
            );
        }

        if (syncDissipating)
        {
            for (int p = 0; p < 9; p++)
            {
                Vector2 pVel = Main.rand.NextVector2Circular(3.6f, 3.6f) - Vector2.UnitY * 1.0f;
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    ownerSlot,
                    center,
                    pVel,
                    new Color(245, 30, 55, 220),
                    0.90f
                );
            }
        }
    }
}
