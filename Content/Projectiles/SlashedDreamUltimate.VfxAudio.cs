using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void PlayWindupSounds()
    {
        Cue(WeepCueId.UltWindup);
    }

    private static void SpawnImpactVisuals(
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

    private static void SpawnPreemptiveImpactVisuals(int owner, Vector2 impactPos, float angle)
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

    private void StartUltMusic()
    {
        if (Main.dedServ)
            return;

        UltMusicSystem.StartOrClaim(OwnerSlot, CastId);
    }

    private void UpdateUltMusic()
    {
        if (Owner == null || Main.dedServ)
            return;

        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            if (!DomainNet.CanPresent(Owner))
            {
                UltMusicSystem.StopForOwner(OwnerSlot, CastId);
                musicStartedForAudience = false;
                return;
            }
            if (!musicStartedForAudience && Timer >= UnsheathDuration && !isSheathing)
            {
                musicStartedForAudience = true;
                StartUltMusic();
            }
        }

        int fadeTicks = Math.Max(
            1,
            Math.Min(ScaleUltTicks(UltMusicFadeOutTicks, minTicks: 1), SheathSlideDuration)
        );
        UltMusicSystem.Update(OwnerSlot, CastId, isSheathing, fadeTicks);
    }

    internal void StopUltMusic() => UltMusicSystem.StopForOwner(OwnerSlot, CastId);
}
