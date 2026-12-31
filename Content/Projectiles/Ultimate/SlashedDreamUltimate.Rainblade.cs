using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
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

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        var ctx = BuildRainbladeContext(naughtPlayer);
        var host = BuildRainbladeHost(naughtPlayer);
        UltimateRainbladeExecutor.ExecutePreemptiveRainblade(in ctx, in host, preIndex, angle);
    }

    private void ExecuteRainblade(int index, float angle)
    {
        if (Owner == null)
            return;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
        var ctx = BuildRainbladeContext(naughtPlayer);
        var host = BuildRainbladeHost(naughtPlayer);
        rainbladeExecutor.ExecuteRainblade(in ctx, in host, index, angle);
    }

    private UltimateRainbladeExecutor.RainbladeContext BuildRainbladeContext(
        NaughtPlayer naughtPlayer
    ) =>
        new(
            OwnerSlot: CasterProjectile.Slot(Projectile),
            OwnerMountedCenter: Owner!.MountedCenter,
            IsLocalOwner: Owner.whoAmI == Main.myPlayer,
            UltOrigin: UltOrigin,
            LockedFacingDir: LockedFacingDir,
            ProjectileDamage: Projectile.damage,
            AbilityDamage: naughtPlayer.GetNaughtAbilityDamage(),
            AbilityAnimSpeed: naughtPlayer.GetAbilityAnimSpeed(),
            CinematicSpeed: cinematicSpeed,
            HasBladesongRain: naughtPlayer.HasBladesongRain,
            HasEidolon3: NaughtPlayer.HasEidolon3,
            CameraLocked: naughtPlayer.UltCameraLocked,
            LockedScreenPos: naughtPlayer.UltLockedScreenPos
        );

    private UltimateRainbladeExecutor.RainbladeHost BuildRainbladeHost(NaughtPlayer naughtPlayer) =>
        new(
            EmitPreemptiveCue: variant => Cue(WeepCueId.UltPreemptiveHit, variant),
            SendPreemptiveImpact: (variant, pos, target) =>
                SendImpact(WeepCueId.UltPreemptiveHit, variant, pos, target),
            EmitRainbladeCue: variant => Cue(WeepCueId.UltRainblade, variant),
            SendRainbladeImpact: (variant, pos, target, flowerTicks) =>
                SendImpact(WeepCueId.UltRainblade, variant, pos, target, flowerTicks),
            AddCameraRecoil: naughtPlayer.AddUltCameraRecoil,
            PunchCameraZoom: zoom => naughtPlayer.PunchUltCameraZoom(zoom),
            ApplyDomainFlashPulse: ApplyDomainFlashPulse,
            ApplyHitstop: ticks => timeline.ApplyHitstop(ticks, minTicks: 0),
            GetHitstopFrames: () => hitstopFrames,
            ExtendSlashCooldown: timeline.ExtendSlashCooldown,
            AddPreemptiveSeam: (cutCenter, angle, preIndex) =>
                UltimateChoreoState.AddSeam(
                    Scene,
                    cutCenter,
                    angle,
                    Main.screenWidth * 0.42f,
                    8.5f,
                    0.13f * preIndex,
                    20,
                    persistUntilSnap: false
                ),
            PresentSinglePlayerRainblade: PresentSinglePlayerRainblade,
            ResolveKnot: ResolveKnotInfo,
            DetonateKnots: (root, max) =>
                root.GetGlobalNPC<CrimsonKnotGlobalNpc>().DetonateKnots(max),
            StrikeNpc: (target, damage, dir, kb) =>
                naughtPlayer.StrikeNPC(
                    target,
                    damage,
                    dir,
                    crit: null,
                    knockBack: kb,
                    sourceProj: Projectile,
                    isUltimate: true
                ),
            TriggerDismember: (target, angle, duration, slices, intensity) =>
                DismemberNet.TriggerGroup(
                    naughtPlayer,
                    CastId,
                    target,
                    angle,
                    duration,
                    slices,
                    intensity
                ),
            TriggerSiphon: (center, knots) => TryTriggerDepartedSiphon(naughtPlayer, center, knots),
            SpawnNeedle: (target, needleVel, damageMult, launchUpdates, needleType) =>
                SpawnBladesongNeedle(
                    naughtPlayer,
                    target,
                    needleVel,
                    damageMult,
                    launchUpdates,
                    needleType
                )
        );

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

        UltimateCuePresenter.PresentSinglePlayerRainblade(
            Scene,
            CasterProjectile.Slot(Projectile),
            (byte)index,
            cutCenter,
            angle,
            primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI,
            primaryTarget?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            primaryTarget == null
                ? Vector2.Zero
                : new Vector2(primaryTarget.width, primaryTarget.height),
            flowerDurationScale
        );
    }

    private void TryTriggerDepartedSiphon(
        NaughtPlayer naughtPlayer,
        Vector2 sourceCenter,
        int knotsDetonated
    )
    {
        int ownerSlot = CasterProjectile.Slot(Projectile);
        var host = new UltimateFinaleExecutor.SiphonHost(
            SendVitals: actualHeal => naughtPlayer.SendVitals(2, actualHeal),
            SpawnTrails: (src, dest, count) =>
                UltimateCuePresenter.SpawnDepartedSiphonTrails(ownerSlot, src, dest, count),
            SpawnHealFeedback: (center, mounted) =>
                UltimateCuePresenter.SpawnSiphonHealFeedback(ownerSlot, center, mounted)
        );
        finaleExecutor.TryTriggerDepartedSiphon(
            naughtPlayer.Player,
            naughtPlayer.HasDepartedSiphon,
            sourceCenter,
            knotsDetonated,
            MaxSiphonKnotsPerUlt,
            in host
        );
    }

    private static UltimateRainbladeExecutor.KnotTargetInfo ResolveKnotInfo(NPC target)
    {
        NPC root = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target;
        var knotNPC = root.GetGlobalNPC<CrimsonKnotGlobalNpc>();
        return new UltimateRainbladeExecutor.KnotTargetInfo(
            root,
            knotNPC != null ? knotNPC.CrimsonKnotStacks : 0
        );
    }

    private static void SpawnBladesongNeedle(
        NaughtPlayer naughtPlayer,
        NPC target,
        Vector2 needleVel,
        float damageMult,
        float launchUpdates,
        int needleType
    )
    {
        CasterProjectile.EnforceNeedleCap(naughtPlayer.Player.whoAmI);
        int originRootWhoAmI = CasterProjectile.RootNpcIndex(target);
        float encodedOrigin = originRootWhoAmI >= 0 ? originRootWhoAmI + 1f : 0f;
        int nIdx = CasterProjectile.Spawn(
            naughtPlayer.Player.GetSource_FromThis(),
            target.Center,
            needleVel,
            needleType,
            naughtPlayer.GetNaughtAbilityDamage(damageMult),
            2f,
            naughtPlayer.Player.whoAmI,
            ai0: encodedOrigin,
            ai1: launchUpdates
        );
        if (nIdx >= 0 && nIdx < Main.maxProjectiles)
            Main.projectile[nIdx].CritChance = naughtPlayer.GetNaughtCritChance();
    }

    private int RainbladeFlowerScaledTotalTicks(NaughtPlayer naughtPlayer) =>
        ComputeFlowerScaledTotalTicks(
            naughtPlayer.GetAbilityAnimSpeed(),
            cinematicSpeed,
            naughtPlayer.HasBladesongRain
        );

    internal static int ComputeFlowerScaledTotalTicks(
        float abilityAnimSpeed,
        float cinematicSpeed,
        bool hasBladesong
    ) =>
        UltimateRainbladeExecutor.ComputeFlowerScaledTotalTicks(
            abilityAnimSpeed,
            cinematicSpeed,
            hasBladesong
        );

    internal static float ComputeFlowerDurationScale(int scaledTotalTicks) =>
        UltimateRainbladeExecutor.ComputeFlowerDurationScale(scaledTotalTicks);

    internal static int ComputeFlowerLockoutRealTicks(byte variant, float durationScale) =>
        UltimateRainbladeExecutor.ComputeFlowerLockoutRealTicks(variant, durationScale);

    internal static int ComputeFlowerLockoutCooldownTicks(
        byte variant,
        float durationScale,
        int hitstopTicks
    ) =>
        UltimateRainbladeExecutor.ComputeFlowerLockoutCooldownTicks(
            variant,
            durationScale,
            hitstopTicks
        );

    internal static bool ShouldAwardKnotBonus(
        int targetWhoAmI,
        int anchorWhoAmI,
        bool anchorInStrikeSet,
        HashSet<int> uniqueKnotRoots
    ) =>
        UltimateRainbladeExecutor.ShouldAwardKnotBonus(
            targetWhoAmI,
            anchorWhoAmI,
            anchorInStrikeSet,
            uniqueKnotRoots
        );

    internal static void OrderStrikeTargetsAnchorsFirst(
        IReadOnlyList<int> candidates,
        Func<int, int> resolveAnchorWhoAmI,
        List<int> ordered,
        List<int> segmentsScratch
    ) =>
        UltimateRainbladeExecutor.OrderStrikeTargetsAnchorsFirst(
            candidates,
            resolveAnchorWhoAmI,
            ordered,
            segmentsScratch
        );
}
