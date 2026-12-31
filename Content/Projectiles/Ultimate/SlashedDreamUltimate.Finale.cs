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
            QueueThunderCoreBarrage: (targetWhoAmI, origin) =>
                np.QueueThunderCoreBarrage(targetWhoAmI, origin, SnapEligibility),
            SpawnVoidHorizonFissures: primary => SpawnVoidHorizonFissures(np, primary),
            PerformCloneCrossSlash: primary =>
            {
                NPC? updated = primary;
                PerformCloneSheathingCrossSlash(ref updated);
            },
            SetEmancipatorCritBuff: () => np.EmancipatorCritBuffTimer = 600,
            AddCameraRecoil: np.AddUltCameraRecoil,
            PunchCameraZoom: zoom => np.PunchUltCameraZoom(zoom),
            ApplyHitstop: ticks => timeline.ApplyHitstop(ticks, minTicks: 1)
        );
        finaleExecutor.ExecuteSheathingSnap(in ctx, in host);
    }

    private void SpawnVoidHorizonFissures(NaughtPlayer np, NPC? primaryTarget)
    {
        int fissureDmg = np.GetNaughtAbilityDamage(UltimateFinaleExecutor.VoidHorizonDamageMult);
        int portalCount = 0;
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == np.Player.whoAmI
                && p.type == cloneType
                && p.ModProjectile is NaughtClone clone
                && !clone.SyncDissipating
                && !clone.IsBeingCollected
            )
            {
                int fIdx = CasterProjectile.Spawn(
                    np.Player.GetSource_FromThis(),
                    p.Center,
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
                        p.Center,
                        seed: 0.37f * (portalCount + 1),
                        rotation: Main.rand.NextFloat(-0.35f, 0.35f),
                        isFallbackPortal: false
                    );
                }
                portalCount++;
            }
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

    private void PerformCloneSheathingCrossSlash(ref NPC? primaryTarget)
    {
        if (Owner == null)
            return;

        if (primaryTarget == null || !primaryTarget.active)
            primaryTarget = FindPrimaryTarget();

        Vector2 fallbackCrossCenter =
            primaryTarget != null && primaryTarget.active
                ? primaryTarget.Center
                : Owner.Center + new Vector2(LockedFacingDir * 200f, 0f);

        int cloneType = ModContent.ProjectileType<NaughtClone>();
        syncClonesScratch.Clear();
        try
        {
            for (int i = 0; i < Main.maxProjectiles; i++)
            {
                Projectile p = Main.projectile[i];
                if (
                    p.active
                    && CasterProjectile.Slot(p) == Owner.whoAmI
                    && p.type == cloneType
                    && p.ModProjectile is NaughtClone clone
                    && !clone.SyncDissipating
                    && !clone.IsBeingCollected
                )
                    syncClonesScratch.Add(clone);
            }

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
