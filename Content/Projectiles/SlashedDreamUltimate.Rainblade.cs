using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void ExecutePreemptiveRainblade(int preIndex, float angle)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(8, (byte)preIndex);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            // Subtle ~30% directional recoil along the forward-depth cut vector (zero random shake)
            Vector2 preRecoil = new(LockedFacingDir * 4.5f, preIndex == 2 ? 4f : -1.5f);
            naughtPlayer.AddUltCameraRecoil(preRecoil);
            naughtPlayer.PunchUltCameraZoom(-0.08f);
        }

        NihilityDomainSystem.AnomalyPulse = Math.Max(NihilityDomainSystem.AnomalyPulse, 0.36f);
        hitstopFrames = 1;

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 forwardAnchor =
            UltOrigin + new Vector2(LockedFacingDir * 120f, preIndex == 2 ? 28f : -6f);
        Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : forwardAnchor;
        SendImpact(8, (byte)preIndex, cutCenter, primaryTarget);

        AddPreemptiveRainbladeSeam(preIndex, angle, cutCenter);

        if (naughtPlayer != null)
        {
            Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        }

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0
                ? Projectile.damage
                : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);
        float combinedBaseMult =
            (naughtPlayer != null && NaughtPlayer.HasEidolon3)
                ? profile.E3RainbladeBaseMult
                : profile.RainbladeBaseMult;
        float preBaseMult = combinedBaseMult * 0.25f;
        int preDamage = Math.Max(1, (int)(baseDamage * preBaseMult));
        int enemiesHit = 0;

        StrikePreemptiveRainbladeTargets(naughtPlayer, preDamage, angle, ref enemiesHit);

        if (enemiesHit == 0)
        {
            SpawnPreemptiveImpactVisuals(cutCenter, angle);
        }
    }

    private void ExecuteRainblade(int index, float angle)
    {
        var uniqueKnotRoots = new HashSet<int>();
        var cutRoots = new HashSet<int>();
        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(9, (byte)index);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        ApplyRainbladeCameraRecoil(index, naughtPlayer);

        NihilityDomainSystem.AnomalyPulse = index == 3 ? 1.0f : 0.90f;
        NihilityDomainSystem.NegativeFlash = index == 3 ? 0.50f : 0.38f;

        // Hardest hitstop of the 3 Rainblades on Rainblade 3
        hitstopFrames = index == 3 ? 5 : 3;

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 lockedCenter;
        if (Main.netMode != NetmodeID.SinglePlayer)
            lockedCenter = UltOrigin + new Vector2(LockedFacingDir * 160f, 0f);
        else if (naughtPlayer != null && naughtPlayer.UltCameraLocked)
            lockedCenter =
                naughtPlayer.UltLockedScreenPos
                + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        else
            lockedCenter =
                Main.screenPosition
                + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : lockedCenter;
        SendImpact(9, (byte)index, cutCenter, primaryTarget);

        // Crisp shader-rendered dimensional scar across cut angle
        AddRainbladeSeam(index, angle, cutCenter);

        SpawnImpactVisuals(cutCenter, false);

        if (naughtPlayer != null)
        {
            Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        }

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0
                ? Projectile.damage
                : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);
        int enemiesHit = 0;

        StrikeRainbladeTargets(
            naughtPlayer,
            profile,
            index,
            baseDamage,
            uniqueKnotRoots,
            cutRoots,
            angle,
            ref enemiesHit
        );

        SpawnRainbladeFallbackDust(enemiesHit, cutCenter, angle);
    }

    private void SpawnBladesongNeedles(
        NaughtPlayer naughtPlayer,
        NaughtBalanceProfile profile,
        NPC target,
        int detonated
    )
    {
        int needleDamage = naughtPlayer.GetNaughtAbilityDamage(profile.BladesongNeedleMult);
        int needleCrit = naughtPlayer.GetNaughtCritChance();
        int originRootWhoAmI = BloodBlossomNeedle.GetRootNpcIndex(target);
        float encodedOrigin = originRootWhoAmI >= 0 ? originRootWhoAmI + 1f : 0f;
        float baseFanAngle = Main.rand.NextFloat(MathHelper.TwoPi);

        for (int n = 0; n < detonated; n++)
        {
            BloodBlossomNeedle.EnforceCap(Owner.whoAmI);
            float fanAngle =
                baseFanAngle
                + MathHelper.TwoPi * (n / (float)detonated)
                + Main.rand.NextFloat(-0.28f, 0.28f);
            Vector2 needleVel = fanAngle.ToRotationVector2() * Main.rand.NextFloat(12f, 16f);
            float launchUpdates = Main.rand.Next(30, 42);
            int nIdx = CasterProjectile.Spawn(
                Owner.GetSource_FromThis(),
                target.Center,
                needleVel,
                ModContent.ProjectileType<BloodBlossomNeedle>(),
                needleDamage,
                2f,
                Owner.whoAmI,
                ai0: encodedOrigin,
                ai1: launchUpdates
            );
            if (nIdx >= 0 && nIdx < Main.maxProjectiles)
            {
                Main.projectile[nIdx].CritChance = needleCrit;
            }
        }
    }

    private static void SpawnRainbladeEmptyDust(Vector2 cutCenter, float angle)
    {
        Vector2 dir = angle.ToRotationVector2();
        Vector2 slashStart = cutCenter - dir * (Main.screenWidth * 0.65f);
        Vector2 slashEnd = cutCenter + dir * (Main.screenWidth * 0.65f);
        for (int d = 0; !Main.dedServ && d < 20; d++)
        {
            var pos = Vector2.Lerp(slashStart, slashEnd, Main.rand.NextFloat());
            var dust = Dust.NewDustPerfect(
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
}
