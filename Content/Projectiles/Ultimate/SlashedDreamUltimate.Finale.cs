using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private DomainEligibilityParams SnapEligibility =>
        IsPartialDomain ? DomainEligibilityParams.Partial : DomainEligibilityParams.Full;

    private void ExecuteStygianResurge(float resurgeAngle)
    {
        if (Owner == null)
            return;

        var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
        var ctx = new UltimateFinaleExecutor.ResurgeContext(
            OwnerSlot: CasterProjectile.Slot(Projectile),
            OwnerMountedCenter: Owner.MountedCenter,
            IsLocalOwner: Owner.whoAmI == Main.myPlayer,
            SafeFrameOrigin: SafeFrameOrigin,
            LockedFacingDir: LockedFacingDir,
            ProjectileDamage: Projectile.damage,
            AbilityDamage: naughtPlayer.GetNaughtAbilityDamage(),
            HasEidolon5: NaughtPlayer.HasEidolon5,
            HasKarmaSever: naughtPlayer.HasKarmaSever,
            HiddenCameraReleased: cameraDirector.HiddenCameraReleased,
            OverflowDream: naughtPlayer.OverflowDream,
            HasEmancipatorWill: naughtPlayer.HasEmancipatorWill,
            OwnerPlayer: naughtPlayer.Player
        );
        var host = BuildResurgeHost(naughtPlayer);
        finaleExecutor.ExecuteStygianResurge(in ctx, in host, resurgeAngle);
    }

    private UltimateFinaleExecutor.ResurgeHost BuildResurgeHost(NaughtPlayer naughtPlayer) =>
        new(
            FindPrimaryTarget: FindPrimaryTarget,
            EmitResurgeCue: () => Cue(WeepCueId.UltResurge),
            SendResurgeImpact: (variant, pos, target) =>
                SendImpact(WeepCueId.UltResurge, variant, pos, target),
            ApplyDomainFlashPulse: UltimateCuePresenter.ApplyDomainFlashPulse,
            ApplyHitstop: ticks => timeline.ApplyHitstop(ticks, minTicks: 0),
            ResolveViewTransform: screenSize =>
            {
                Matrix vt = UltimateCuePresenter.ResolveResurgeViewTransform(
                    naughtPlayer.UltCameraAppliedZoom,
                    screenSize,
                    out float zoom
                );
                return (vt, zoom);
            },
            HoldCameraAt: screenOrigin =>
                naughtPlayer.HoldUltCameraAt(screenOrigin, zoom: 1.00f, vignette: 0.52f),
            SetFinisherFocal: focal => cuePresenter.FinisherFocal = focal,
            PresentAuthorityResurge: PresentAuthorityResurgeImpact,
            ResolveKnot: ResolveKnotInfo,
            ClearKnots: root => root.GetGlobalNPC<CrimsonKnotGlobalNpc>().ClearCrimsonKnot(),
            GetSpawnGeneration: target =>
                target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration,
            TriggerSiphon: (center, knots) => TryTriggerDepartedSiphon(naughtPlayer, center, knots),
            TriggerDismember: (target, angle, duration, slices) =>
                DismemberNet.TriggerGroup(naughtPlayer, CastId, target, angle, duration, slices),
            SpawnTargetDust: targetCenter =>
                UltimateCuePresenter.SpawnResurgeTargetDust(
                    CasterProjectile.Slot(Projectile),
                    targetCenter
                ),
            SetSlashedDream: refunded =>
                naughtPlayer.SlashedDream =
                    refunded == int.MaxValue ? NaughtPlayer.MaxSlashedDream : refunded,
            ClearOverflowDream: () => naughtPlayer.OverflowDream = 0,
            AddSlashedDream: naughtPlayer.AddSlashedDream
        );

    private void PresentAuthorityResurgeImpact(
        Vector2 cleaveCenter,
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        float zoom,
        NPC? primaryTarget,
        bool beginSinglePlayerFracture
    ) =>
        UltimateCuePresenter.PresentAuthorityResurgeImpact(
            Scene,
            CasterProjectile.Slot(Projectile),
            cleaveCenter,
            screenOrigin,
            screenSize,
            viewTransform,
            zoom,
            primaryTarget == null ? ushort.MaxValue : (ushort)primaryTarget.whoAmI,
            primaryTarget?.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration ?? 0,
            LockedFacingDir,
            beginSinglePlayerFracture
        );

    private void ExecuteSheathingSnap(NaughtPlayer np)
    {
        Projectile.CritChance = np.GetNaughtCritChance();
        var ctx = new UltimateFinaleExecutor.SnapContext(
            OwnerSlot: OwnerSlot,
            IsLocalOwner: np.Player.whoAmI == Main.myPlayer,
            LockedFacingDir: LockedFacingDir,
            HasThunderCore: NaughtPlayer.HasThunderCore,
            HasVoidHorizon: np.HasVoidHorizon,
            HasSynchronizedExecution: np.HasSynchronizedExecution,
            HasEmancipatorWill: np.HasEmancipatorWill,
            OwnerCenter: np.Player.Center
        );
        var host = new UltimateFinaleExecutor.SnapHost(
            EndDismemberCast: () => DismemberNet.EndCast(OwnerSlot, CastId),
            EmitSnapCue: () => Cue(WeepCueId.UltSnap),
            PresentFinisherDetonation: () =>
                cuePresenter.PresentFinisherDetonation(
                    Scene,
                    Owner?.whoAmI ?? OwnerSlot,
                    UltOrigin,
                    SafeFrameOrigin,
                    LockedFacingDir,
                    WaterPlaneU,
                    triggerScreenBreakDetonation: Main.netMode == NetmodeID.SinglePlayer
                        && Owner != null,
                    anomalyPulse: 0.85f
                ),
            FindPrimaryTarget: FindPrimaryTarget,
            GetSpawnGeneration: target =>
                target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration,
            StrikeNpcCritical: (target, damage, dir, kb) =>
                np.StrikeNPC(
                    target,
                    damage,
                    dir,
                    crit: true,
                    knockBack: kb,
                    sourceProj: Projectile,
                    isUltimate: true,
                    domainEligibility: SnapEligibility
                ),
            SpawnResurgeImpactVisuals: pos =>
                UltimateCuePresenter.SpawnImpactVisuals(
                    CasterProjectile.Slot(Projectile),
                    pos,
                    isResurge: true
                ),
            QueueThunderCoreBarrage: (targetWhoAmI, stacks) =>
                np.QueueThunderCoreBarrage(targetWhoAmI, stacks, SnapEligibility),
            SpawnVoidHorizonFissures: primary => SpawnVoidHorizonFissures(np, primary),
            PerformCloneCrossSlash: primary => PerformCloneSheathingCrossSlash(primary),
            SetEmancipatorCritBuff: () => np.EmancipatorCritBuffTimer = 600,
            AddCameraRecoil: np.AddUltCameraRecoil,
            PunchCameraZoom: zoom => np.PunchUltCameraZoom(zoom),
            ApplyHitstop: ticks => timeline.ApplyHitstop(ticks, minTicks: 1)
        );
        finaleExecutor.ExecuteSheathingSnap(in ctx, in host);
    }

    private static void CollectActiveSyncClones(int ownerSlot, List<NaughtClone> dest)
    {
        dest.Clear();
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == ownerSlot
                && p.type == cloneType
                && p.ModProjectile is NaughtClone clone
                && !clone.SyncDissipating
                && !clone.IsBeingCollected
            )
                dest.Add(clone);
        }
    }

    private void SpawnVoidHorizonFissures(NaughtPlayer np, NPC? primaryTarget)
    {
        int fissureDmg = np.GetNaughtAbilityDamage(UltimateFinaleExecutor.VoidHorizonDamageMult);
        int portalCount = 0;
        try
        {
            CollectActiveSyncClones(np.Player.whoAmI, syncClonesScratch);
            for (int i = 0; i < syncClonesScratch.Count; i++)
            {
                Vector2 center = syncClonesScratch[i].Projectile.Center;
                int fIdx = CasterProjectile.Spawn(
                    np.Player.GetSource_FromThis(),
                    center,
                    Vector2.Zero,
                    ModContent.ProjectileType<VoidFissure>(),
                    fissureDmg,
                    0f,
                    np.Player.whoAmI,
                    ai0: 0f
                );
                if (
                    fIdx >= 0
                    && fIdx < Main.maxProjectiles
                    && Main.projectile[fIdx].ModProjectile is VoidFissure vf
                )
                {
                    vf.DomainEligibilityParams = SnapEligibility;
                    vf.Init(
                        center,
                        seed: 0.37f * (portalCount + 1),
                        rotation: Main.rand.NextFloat(-0.35f, 0.35f),
                        isFallbackPortal: false
                    );
                }
                portalCount++;
            }
        }
        finally
        {
            syncClonesScratch.Clear();
        }

        if (portalCount == 0)
            SpawnFallbackVoidFissure(primaryTarget, fissureDmg);
    }

    private void SpawnFallbackVoidFissure(NPC? primaryTarget, int fissureDmg)
    {
        if (Owner == null)
            return;

        Vector2 fallbackPos =
            primaryTarget != null
                ? primaryTarget.Center
                : Owner.MountedCenter + new Vector2(LockedFacingDir * 160f, 0f);
        int fIdx = CasterProjectile.Spawn(
            Owner.GetSource_FromThis(),
            fallbackPos,
            Vector2.Zero,
            ModContent.ProjectileType<VoidFissure>(),
            fissureDmg,
            0f,
            Owner.whoAmI,
            ai0: 1f
        );
        if (
            fIdx >= 0
            && fIdx < Main.maxProjectiles
            && Main.projectile[fIdx].ModProjectile is VoidFissure vf
        )
        {
            vf.DomainEligibilityParams = SnapEligibility;
            vf.Init(
                fallbackPos,
                seed: 1.15f,
                rotation: Main.rand.NextFloat(-0.25f, 0.25f),
                isFallbackPortal: true
            );
        }
    }

    private void PerformCloneSheathingCrossSlash(NPC? primaryTarget)
    {
        if (Owner == null)
            return;

        if (primaryTarget == null || !primaryTarget.active)
            primaryTarget = FindPrimaryTarget();

        Vector2 fallbackCrossCenter =
            primaryTarget != null && primaryTarget.active
                ? primaryTarget.Center
                : Owner.Center + new Vector2(LockedFacingDir * 200f, 0f);

        try
        {
            CollectActiveSyncClones(Owner.whoAmI, syncClonesScratch);
            float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClonesScratch.Count);
            for (int i = 0; i < syncClonesScratch.Count; i++)
            {
                syncClonesScratch[i]
                    .PerformSheathingCrossSlash(
                        primaryTarget,
                        fallbackCrossCenter,
                        syncScale,
                        emitRuptureFlash: i == 0,
                        domainEligibility: SnapEligibility
                    );
            }
        }
        finally
        {
            syncClonesScratch.Clear();
        }
    }
}
