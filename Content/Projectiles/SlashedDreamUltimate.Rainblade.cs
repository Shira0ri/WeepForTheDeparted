using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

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
            Vector2 preRecoil = new(LockedFacingDir * 4.5f, preIndex == 2 ? 4f : -1.5f);
            naughtPlayer.AddUltCameraRecoil(preRecoil);
            naughtPlayer.PunchUltCameraZoom(-0.08f);
        }

        ApplyDomainFlashPulse(0.36f, 0f);
        timeline.ApplyHitstop(1, minTicks: 0);

        NPC? primaryTarget = FindPrimaryTarget();
        Vector2 forwardAnchor =
            UltOrigin + new Vector2(LockedFacingDir * 120f, preIndex == 2 ? 28f : -6f);
        Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : forwardAnchor;
        SendImpact(WeepCueId.UltPreemptiveHit, (byte)preIndex, cutCenter, primaryTarget);

        UltimateChoreoState.AddSeam(
            Scene,
            cutCenter,
            angle,
            Main.screenWidth * 0.42f,
            8.5f,
            0.13f * preIndex,
            20,
            persistUntilSnap: false
        );

        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage =
            Projectile.damage > 0 ? Projectile.damage : naughtPlayer.GetNaughtAbilityDamage();
        int preDamage = UltimateStrikePlanner.ComputePreemptiveDamage(
            profile,
            baseDamage,
            NaughtPlayer.HasEidolon3
        );
        int enemiesHit = 0;

        StrikePreemptiveRainbladeTargets(naughtPlayer, preDamage, angle, ref enemiesHit);

        if (enemiesHit == 0)
        {
            UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(
                CasterProjectile.Slot(Projectile),
                cutCenter,
                angle
            );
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
        timeline.ApplyHitstop(index == 3 ? 5 : 3, minTicks: 0);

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
            timeline.ExtendSlashCooldown(flowerCooldown);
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

        if (enemiesHit == 0)
            UltimateVfxPresenter.SpawnRainbladeEmptyDust(
                CasterProjectile.Slot(Projectile),
                cutCenter,
                angle
            );
    }

    private void PresentSinglePlayerRainblade(
        int index,
        float angle,
        Vector2 cutCenter,
        NPC? primaryTarget,
        float flowerDurationScale
    )
    {
        if (Main.netMode != NetmodeID.SinglePlayer)
            return;

        UltimateChoreoState.AddSeam(
            Scene,
            cutCenter,
            angle,
            Main.screenWidth * 0.72f,
            index == 3 ? 28f : 18f,
            0.23f * index,
            44,
            persistUntilSnap: false
        );
        ushort targetId = primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI;
        UltimateVfxPresenter.SpawnImpactVisuals(
            CasterProjectile.Slot(Projectile),
            cutCenter,
            isResurge: false,
            suppressPetals: UltimateFinisherBridge.ShouldCreateRainbladeFlower(targetId)
        );
        UltimateFinisherBridge.SpawnRainbladeFlower(
            (byte)index,
            CasterProjectile.Slot(Projectile),
            cutCenter,
            targetId,
            primaryTarget?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            primaryTarget == null
                ? Vector2.Zero
                : new Vector2(primaryTarget.width, primaryTarget.height),
            angle,
            flowerDurationScale
        );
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
    ) =>
        UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(
            abilityAnimSpeed,
            cinematicSpeed,
            hasBladesong
        );

    internal static float ComputeFlowerDurationScale(int scaledTotalTicks) =>
        UltimateStrikePlanner.ComputeFlowerDurationScale(scaledTotalTicks);

    internal static int ComputeFlowerLockoutRealTicks(byte variant, float durationScale) =>
        UltimateStrikePlanner.ComputeFlowerLockoutRealTicks(variant, durationScale);

    internal static int ComputeFlowerLockoutCooldownTicks(
        byte variant,
        float durationScale,
        int hitstopTicks
    ) =>
        UltimateStrikePlanner.ComputeFlowerLockoutCooldownTicks(
            variant,
            durationScale,
            hitstopTicks
        );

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
        int originRootWhoAmI = CasterProjectile.RootNpcIndex(target);
        float encodedOrigin = originRootWhoAmI >= 0 ? originRootWhoAmI + 1f : 0f;
        float baseFanAngle = Main.rand.NextFloat(MathHelper.TwoPi);

        for (int n = 0; n < detonated; n++)
        {
            CasterProjectile.EnforceNeedleCap(naughtPlayer.Player.whoAmI);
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
                WeepProjectileKinds.BloodBlossomNeedleType,
                needleDamage,
                2f,
                naughtPlayer.Player.whoAmI,
                ai0: encodedOrigin,
                ai1: launchUpdates
            );
            if (nIdx >= 0 && nIdx < Main.maxProjectiles)
                Main.projectile[nIdx].CritChance = needleCrit;
        }
    }
}
