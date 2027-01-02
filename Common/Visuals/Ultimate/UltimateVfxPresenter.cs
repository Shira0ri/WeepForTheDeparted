using System;
using System.Runtime.InteropServices;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateVfxPresenter
{
    internal static void SpawnImpactVisuals(
        int owner,
        Vector2 impactPos,
        bool isResurge,
        bool suppressPetals = false
    )
    {
        if (Main.dedServ)
            return;
        float expScale = (isResurge ? 1.8f : 1.25f) * Main.rand.NextFloat(0.95f, 1.30f);
        WeepParticles.SpawnNaught<DimensionalExplosionPrt>(
            owner,
            impactPos,
            Vector2.Zero,
            new Color(255, 45, 75),
            expScale
        );

        if (!suppressPetals)
        {
            int petalCount = isResurge ? 16 : 8;
            for (int i = 0; i < petalCount; i++)
            {
                Vector2 pVel =
                    Main.rand.NextVector2Circular(6f, 5f)
                    - Vector2.UnitY * Main.rand.NextFloat(1f, 3.5f);
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    owner,
                    impactPos,
                    pVel,
                    new Color(245, 30, 55, 230),
                    Main.rand.NextFloat(0.75f, 1.25f)
                );
            }
        }

        int sparkCount = isResurge ? 24 : 10;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 sVel = Main.rand.NextVector2Circular(8f, 8f);
            Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                impactPos,
                sVel,
                sCol,
                Main.rand.NextFloat(0.8f, 1.6f)
            );
        }
    }

    internal static void SpawnPreemptiveImpactVisuals(int owner, Vector2 impactPos, float angle)
    {
        if (Main.dedServ)
            return;

        Vector2 cutDir = angle.ToRotationVector2();
        for (int i = 0; i < 4; i++)
        {
            Vector2 sparkVel =
                cutDir * Main.rand.NextFloat(5.5f, 10.5f)
                + Main.rand.NextVector2Circular(2.5f, 2.5f);
            Color sparkCol = i % 2 == 0 ? new Color(255, 65, 95) : new Color(255, 200, 215);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                impactPos + Main.rand.NextVector2Circular(10f, 10f),
                sparkVel,
                sparkCol,
                Main.rand.NextFloat(0.65f, 1.05f)
            );
        }

        for (int i = 0; i < 2; i++)
        {
            Vector2 petalVel =
                cutDir * Main.rand.NextFloat(3.5f, 6.5f) + Main.rand.NextVector2Circular(2f, 2f);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                impactPos,
                petalVel,
                new Color(245, 35, 70, 220),
                Main.rand.NextFloat(0.65f, 0.95f)
            );
        }

        for (int d = 0; d < 5; d++)
        {
            Vector2 dustVel =
                cutDir * Main.rand.NextFloat(4f, 8f) + Main.rand.NextVector2Circular(2f, 2f);
            var dust = DomainWater.SpawnReflectedDust(
                owner,
                impactPos,
                DustID.CrimsonTorch,
                dustVel,
                100,
                default,
                1.15f
            );
            dust.noGravity = true;
        }
    }

    internal static void SpawnUnsheathPetals(int owner)
    {
        if (Main.dedServ)
            return;

        for (int i = 0; i < 35; i++)
        {
            Vector2 randPos =
                Main.screenPosition
                + new Vector2(
                    Main.rand.NextFloat(Main.screenWidth),
                    Main.rand.NextFloat(Main.screenHeight)
                );
            Vector2 randVel = new(
                Main.rand.NextFloat(-1.8f, -0.4f),
                Main.rand.NextFloat(0.6f, 1.8f)
            );
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                randPos,
                randVel,
                new Color(245, 30, 55, 230),
                Main.rand.NextFloat(0.7f, 1.2f)
            );
        }
    }

    internal static void SpawnRainbladeEmptyDust(int owner, Vector2 cutCenter, float angle)
    {
        if (Main.dedServ)
            return;

        Vector2 dir = angle.ToRotationVector2();
        Vector2 slashStart = cutCenter - dir * (Main.screenWidth * 0.65f);
        Vector2 slashEnd = cutCenter + dir * (Main.screenWidth * 0.65f);
        for (int d = 0; d < 20; d++)
        {
            var pos = Vector2.Lerp(slashStart, slashEnd, Main.rand.NextFloat());
            var dust = DomainWater.SpawnReflectedDust(
                owner,
                pos,
                DustID.CrimsonTorch,
                Main.rand.NextVector2Circular(3f, 3f),
                100,
                default,
                1.4f
            );
            dust.noGravity = true;
        }
    }

    internal static void SpawnResurgeTargetDust(int owner, Vector2 targetCenter)
    {
        if (Main.dedServ)
            return;

        for (int d = 0; d < 25; d++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(8f, 8f);
            var dust = DomainWater.SpawnReflectedDust(
                owner,
                targetCenter,
                DustID.CrimsonTorch,
                vel,
                100,
                default,
                1.8f
            );
            dust.noGravity = true;
        }
    }

    internal static void EmitWaterSprayAndWake(
        int owner,
        Vector2 p0,
        Vector2 p1,
        int visualDrawDirection,
        int sprayCount,
        ref ulong nextWaterWakeTick
    )
    {
        if (Main.dedServ)
            return;

        Vector2 velDir = (p1 - p0).SafeNormalize(new Vector2(visualDrawDirection, 0f));
        if (Main.GameUpdateCount >= nextWaterWakeTick)
        {
            nextWaterWakeTick = Main.GameUpdateCount + DomainWaterWakeTuning.UltimateSlashInterval;
            DomainWater.EnqueueSlashWake(
                p0,
                velDir,
                DomainWaterWakeTuning.SlashStrength,
                DomainWaterWakeTuning.SlashLength
            );
        }

        for (int i = 0; i < sprayCount; i++)
        {
            float t = Main.rand.NextFloat();
            Vector2 pos = Vector2.Lerp(p0, p1, t) + Main.rand.NextVector2Circular(18f, 18f);
            Vector2 vel =
                velDir * Main.rand.NextFloat(3.5f, 9f)
                + new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-4f, 1f));
            if (i % 2 == 0)
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    owner,
                    pos,
                    vel,
                    new Color(255, 45, 80),
                    Main.rand.NextFloat(0.7f, 1.25f)
                );
            else
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    owner,
                    pos,
                    vel * 0.7f,
                    new Color(245, 30, 55, 230),
                    Main.rand.NextFloat(0.7f, 1.15f)
                );
        }
    }

    internal static void EnqueueWaterRippleRing(
        Vector2 world,
        float radius,
        float opacity,
        bool doubleRing
    )
    {
        if (!Main.dedServ)
            DomainWater.EnqueueConcentricRing(world, radius, opacity, true, doubleRing);
    }

    internal static void SpawnReadyStanceSpark(
        int owner,
        Vector2 tipWorld,
        int visualDrawDirection,
        bool isInitialStage
    )
    {
        if (Main.dedServ)
            return;

        Vector2 vel = isInitialStage
            ? new Vector2(-visualDrawDirection * 0.8f, -0.6f)
            : new Vector2(0f, -0.7f);
        Color color = isInitialStage ? new Color(245, 35, 70) : new Color(255, 50, 85);
        float scale = isInitialStage ? 0.55f : 0.50f;
        WeepParticles.SpawnNaught<VoidSparkPrt>(owner, tipWorld, vel, color, scale);
    }

    internal static void SpawnResurgeWindupSpark(int owner, Vector2 hiltWorld, Vector2 tipWorld)
    {
        if (Main.dedServ)
            return;

        var edgePos = Vector2.Lerp(hiltWorld, tipWorld, Main.rand.NextFloat());
        WeepParticles.SpawnNaught<VoidSparkPrt>(
            owner,
            edgePos + Main.rand.NextVector2Circular(12f, 12f),
            (hiltWorld - edgePos).SafeNormalize(Vector2.Zero) * 1.8f,
            new Color(255, 65, 95),
            0.65f
        );
    }

    internal static void SpawnDepartedSiphonTrails(
        int owner,
        Vector2 sourceCenter,
        Vector2 ownerMountedCenter,
        int knotsDetonated
    )
    {
        if (Main.dedServ)
            return;

        int trailCount = Math.Clamp(knotsDetonated * 3, 4, 14);
        Vector2 toOwner = ownerMountedCenter - sourceCenter;
        float dist = toOwner.Length();
        Vector2 dir = dist > 1f ? toOwner / dist : Vector2.Zero;
        for (int i = 0; i < trailCount; i++)
        {
            float t = Main.rand.NextFloat(0.05f, 0.85f);
            Vector2 pos =
                Vector2.Lerp(sourceCenter, ownerMountedCenter, t)
                + Main.rand.NextVector2Circular(14f, 14f);
            Vector2 vel =
                dir * Main.rand.NextFloat(5f, 10f) + Main.rand.NextVector2Circular(1.5f, 1.5f);
            Color col = i % 3 == 0 ? new Color(255, 95, 130) : new Color(235, 25, 65);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                pos,
                vel,
                col,
                Main.rand.NextFloat(0.65f, 1.05f)
            );
        }

        for (int p = 0; p < Math.Min(knotsDetonated + 1, 5); p++)
        {
            Vector2 pVel =
                dir * Main.rand.NextFloat(3.5f, 7f) + Main.rand.NextVector2Circular(2f, 2f);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                sourceCenter + Main.rand.NextVector2Circular(16f, 16f),
                pVel,
                new Color(245, 35, 75, 230),
                Main.rand.NextFloat(0.65f, 0.95f)
            );
        }
    }

    internal static void SpawnSiphonHealFeedback(
        int owner,
        Vector2 ownerCenter,
        Vector2 ownerMountedCenter
    )
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.55f, Volume = 0.55f }, ownerCenter);
        for (int i = 0; i < 6; i++)
        {
            Vector2 burstVel = Main.rand.NextVector2Circular(3.2f, 3.2f);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                ownerMountedCenter + Main.rand.NextVector2Circular(8f, 12f),
                burstVel,
                new Color(255, 110, 145),
                0.75f
            );
        }
    }

    internal static void SpawnSiphonHasteFeedback(
        int owner,
        Vector2 ownerCenter,
        Vector2 ownerMountedCenter
    )
    {
        if (Main.dedServ)
            return;

        SoundEngine.PlaySound(SoundID.Run with { Pitch = 0.35f, Volume = 0.7f }, ownerCenter);
        for (int i = 0; i < 10; i++)
        {
            float ang = MathHelper.TwoPi * i / 10f;
            Vector2 dir = ang.ToRotationVector2();
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                ownerMountedCenter + dir * 8f,
                dir * 3.5f,
                new Color(255, 80, 120),
                0.75f
            );
        }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct UltBladeLightningFrame(
        int OwnerSlot,
        UltCoord3D Hilt3D,
        UltCoord3D Tip3D,
        float BladeMidZ,
        float PlayerPosZ,
        float BladeGlowIntensity,
        int VisualDrawDirection,
        Vector2 SafeFrameOrigin,
        int LockedFacingDir,
        bool IsSheathPoseActive,
        bool IsSheathing,
        bool IsScreenBreakActive,
        bool StrikeReleased
    );

    internal static void UpdateUltBladeLightning(in UltBladeLightningFrame frame, ref int cooldown)
    {
        if (Main.dedServ || Main.gamePaused)
            return;

        if (
            !NaughtDomainAttackLightningPolicy.ShouldEmitUltBladeLightning(
                frame.IsSheathPoseActive,
                frame.IsSheathing,
                frame.IsScreenBreakActive,
                frame.StrikeReleased
            )
            || frame.BladeGlowIntensity <= RedBladeLightningTuning.UltMinGlowIntensity
        )
        {
            cooldown = 0;
            return;
        }

        Vector2 hilt2D = Ult3DProjection.Project(
            frame.Hilt3D,
            frame.SafeFrameOrigin,
            frame.LockedFacingDir,
            out _
        );
        Vector2 tip2D = Ult3DProjection.Project(
            frame.Tip3D,
            frame.SafeFrameOrigin,
            frame.LockedFacingDir,
            out _
        );
        ChrysosTrailLayer layer = NaughtDomainAttackLightningPolicy.ResolveUltBladeLayer(
            frame.BladeMidZ,
            frame.PlayerPosZ
        );

        if (frame.StrikeReleased)
        {
            NaughtDomainAttackLightning.SpawnUltPeakBurst(frame.OwnerSlot, hilt2D, tip2D, layer);
            cooldown = Main.rand.Next(
                RedBladeLightningTuning.UltCoilCooldownMin,
                RedBladeLightningTuning.UltCoilCooldownMax + 1
            );
            return;
        }

        if (cooldown > 0)
        {
            cooldown--;
            return;
        }

        var style = NaughtDomainAttackLightningPolicy.CoilStyle.UltBlade(
            frame.BladeGlowIntensity,
            frame.VisualDrawDirection < 0 ? -1f : 1f
        );
        NaughtDomainAttackLightning.SpawnBladeCoil(frame.OwnerSlot, hilt2D, tip2D, layer, in style);
        cooldown = Main.rand.Next(
            RedBladeLightningTuning.UltCoilCooldownMin,
            RedBladeLightningTuning.UltCoilCooldownMax + 1
        );
    }

    internal static void PlayKatanaVariantSound(Vector2 center, int variant)
    {
        if (Main.dedServ)
            return;

        SoundStyle sound = variant switch
        {
            0 => WeepSound.KatanaA with { Volume = 0.62f, Pitch = 0.25f },
            1 => WeepSound.KatanaB with { Volume = 0.62f, Pitch = 0.28f },
            _ => SoundID.Item29 with { Pitch = 0.65f, Volume = 0.65f },
        };
        SoundEngine.PlaySound(sound, center);
    }
}
