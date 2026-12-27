using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Water;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private void ExecutePreemptiveRainblade(int preIndex, float angle)
    {
        if (Owner == null)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(WeepCueId.UltPreemptiveHit, (byte)preIndex);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        if (Owner.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            // Subtle ~30% directional recoil along the forward-depth cut vector (zero random shake)
            Vector2 preRecoil = new(LockedFacingDir * 4.5f, preIndex == 2 ? 4f : -1.5f);
            naughtPlayer.AddUltCameraRecoil(preRecoil);
            naughtPlayer.PunchUltCameraZoom(-0.08f);
        }

        ApplyDomainFlashPulse(0.36f, 0f);
        hitstopFrames = ScaleUltTicks(1, minTicks: 0);

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 forwardAnchor =
            UltOrigin + new Vector2(LockedFacingDir * 120f, preIndex == 2 ? 28f : -6f);
        Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : forwardAnchor;
        SendImpact(WeepCueId.UltPreemptiveHit, (byte)preIndex, cutCenter, primaryTarget);

        AddPreemptiveRainbladeSeam(preIndex, angle, cutCenter);

        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0 ? Projectile.damage : naughtPlayer.GetNaughtAbilityDamage();
        float combinedBaseMult = NaughtPlayer.HasEidolon3
            ? profile.E3RainbladeBaseMult
            : profile.RainbladeBaseMult;
        float preBaseMult = combinedBaseMult * 0.25f;
        int preDamage = Math.Max(1, (int)(baseDamage * preBaseMult));
        int enemiesHit = 0;

        StrikePreemptiveRainbladeTargets(naughtPlayer, preDamage, angle, ref enemiesHit);

        if (enemiesHit == 0)
        {
            SpawnPreemptiveImpactVisuals(CasterProjectile.Slot(Projectile), cutCenter, angle);
        }
    }

    private void ExecuteRainblade(int index, float angle)
    {
        if (Owner == null)
            return;

        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();
        if (Main.netMode == NetmodeID.SinglePlayer)
            Cue(WeepCueId.UltRainblade, (byte)index);

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        ApplyRainbladeCameraRecoil(index, naughtPlayer);

        ApplyDomainFlashPulse(index == 3 ? 1.0f : 0.90f, index == 3 ? 0.50f : 0.38f);

        // Hardest hitstop of the 3 Rainblades on Rainblade 3
        hitstopFrames = ScaleUltTicks(index == 3 ? 5 : 3, minTicks: 0);

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 cutCenter = GetRainbladeCutCenter(primaryTarget, naughtPlayer);
        int flowerTotalTicks = RainbladeFlowerScaledTotalTicks(naughtPlayer);
        float flowerDurationScale = ComputeFlowerDurationScale(flowerTotalTicks);
        if (primaryTarget != null)
        {
            int flowerCooldown = ComputeFlowerLockoutCooldownTicks(
                (byte)index,
                flowerDurationScale,
                hitstopFrames
            );
            slashCooldown = Math.Max(slashCooldown, flowerCooldown);
        }
        SendImpact(WeepCueId.UltRainblade, (byte)index, cutCenter, primaryTarget, flowerTotalTicks);
        PresentSinglePlayerRainblade(index, angle, cutCenter, primaryTarget, flowerDurationScale);

        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0 ? Projectile.damage : naughtPlayer.GetNaughtAbilityDamage();
        int enemiesHit = 0;

        StrikeRainbladeTargets(
            naughtPlayer,
            profile,
            index,
            baseDamage,
            uniqueKnotRootsScratch,
            cutRootsScratch,
            angle,
            ref enemiesHit
        );
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();

        SpawnRainbladeFallbackDust(enemiesHit, cutCenter, angle);
    }

    private void PresentSinglePlayerRainblade(
        int index,
        float angle,
        Vector2 cutCenter,
        NPC? primaryTarget,
        float flowerDurationScale
    )
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            AddRainbladeSeam(index, angle, cutCenter);
            SpawnImpactVisuals(
                CasterProjectile.Slot(Projectile),
                cutCenter,
                false,
                suppressPetals: RainbladeFlowerSystem.ShouldCreate(
                    (byte)WeepCueId.UltRainblade,
                    primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI
                )
            );
            RainbladeFlowerSystem.SpawnFromImpactCue(
                (byte)WeepCueId.UltRainblade,
                (byte)index,
                CasterProjectile.Slot(Projectile),
                cutCenter,
                primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI,
                primaryTarget?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
                primaryTarget == null
                    ? Vector2.Zero
                    : new Vector2(primaryTarget.width, primaryTarget.height),
                angle,
                flowerDurationScale
            );
        }
    }

    private int RainbladeFlowerScaledTotalTicks(NaughtPlayer? naughtPlayer)
    {
        float abilityAnimSpeed = naughtPlayer != null ? naughtPlayer.GetAbilityAnimSpeed() : 1f;
        bool hasBladesong = naughtPlayer != null && naughtPlayer.HasBladesongRain;
        return ComputeFlowerScaledTotalTicks(abilityAnimSpeed, cinematicSpeed, hasBladesong);
    }

    internal static int ComputeFlowerScaledTotalTicks(
        float abilityAnimSpeed,
        float cinematicSpeed,
        bool hasBladesong
    )
    {
        float combinedSpeed = ChrysosAnimSpeed.CombineWithCinematicSpeed(
            abilityAnimSpeed,
            cinematicSpeed
        );
        float bladesongScale = hasBladesong ? RainbladeFlowerTuning.BladesongDurationScale : 1f;
        int totalTicks = (int)MathF.Round(RainbladeFlowerTuning.TotalTicks);
        return ChrysosAnimSpeed.ScaleDurationTicks(
            (int)MathF.Round(totalTicks * bladesongScale),
            combinedSpeed,
            minTicks: 2
        );
    }

    internal static float ComputeFlowerDurationScale(int scaledTotalTicks)
    {
        int clamped = Math.Clamp(scaledTotalTicks, 2, 1000);
        return clamped / RainbladeFlowerTuning.TotalTicks;
    }

    internal static int ComputeFlowerLockoutRealTicks(byte variant, float durationScale)
    {
        float safeScale =
            float.IsFinite(durationScale) && durationScale > 0f
                ? MathF.Max(0.01f, durationScale)
                : 1f;
        float lockoutTicks =
            RainbladeFlowerTuning.SlashLockoutEndTick
            * RainbladeFlowerTuning.HoldScale(variant)
            * safeScale;
        return Math.Max(1, (int)MathF.Ceiling(lockoutTicks));
    }

    internal static int ComputeFlowerLockoutCooldownTicks(
        byte variant,
        float durationScale,
        int hitstopTicks
    )
    {
        int realTicks = ComputeFlowerLockoutRealTicks(variant, durationScale);
        return Math.Max(2, realTicks - Math.Max(0, hitstopTicks) + 1);
    }

    private Vector2 GetRainbladeCutCenter(NPC? primaryTarget, NaughtPlayer naughtPlayer)
    {
        if (primaryTarget != null)
            return primaryTarget.Center;
        if (Main.netMode != NetmodeID.SinglePlayer)
            return UltOrigin + new Vector2(LockedFacingDir * 160f, 0f);
        Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        return naughtPlayer.UltCameraLocked
            ? naughtPlayer.UltLockedScreenPos + screenCenter
            : Main.screenPosition + screenCenter;
    }

    private static void SpawnBladesongNeedles(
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
            BloodBlossomNeedle.EnforceCap(naughtPlayer.Player.whoAmI);
            float fanAngle =
                baseFanAngle
                + MathHelper.TwoPi * (n / (float)detonated)
                + Main.rand.NextFloat(-0.28f, 0.28f);
            Vector2 needleVel = fanAngle.ToRotationVector2() * Main.rand.NextFloat(12f, 16f);
            float launchUpdates = Main.rand.Next(30, 42);
            int nIdx = CasterProjectile.Spawn(
                naughtPlayer.Player.GetSource_FromThis(),
                target.Center,
                needleVel,
                ModContent.ProjectileType<BloodBlossomNeedle>(),
                needleDamage,
                2f,
                naughtPlayer.Player.whoAmI,
                ai0: encodedOrigin,
                ai1: launchUpdates
            );
            if (nIdx >= 0 && nIdx < Main.maxProjectiles)
            {
                Main.projectile[nIdx].CritChance = needleCrit;
            }
        }
    }

    private void SpawnRainbladeEmptyDust(Vector2 cutCenter, float angle)
    {
        Vector2 dir = angle.ToRotationVector2();
        Vector2 slashStart = cutCenter - dir * (Main.screenWidth * 0.65f);
        Vector2 slashEnd = cutCenter + dir * (Main.screenWidth * 0.65f);
        for (int d = 0; !Main.dedServ && d < 20; d++)
        {
            var pos = Vector2.Lerp(slashStart, slashEnd, Main.rand.NextFloat());
            var dust = DomainWater.SpawnReflectedDust(
                CasterProjectile.Slot(Projectile),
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
