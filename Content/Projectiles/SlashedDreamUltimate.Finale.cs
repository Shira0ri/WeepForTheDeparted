using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate : WeepProjectile
{
    private DomainEligibilityParams SnapEligibility =>
        IsPartialDomain ? DomainEligibilityParams.Partial : DomainEligibilityParams.Full;

    private void ExecuteSheathingSnap(NaughtPlayer np)
    {
        DismemberNet.EndCast(OwnerSlot, CastId);

        ShatterPersistentSeams();

        Cue(WeepCueId.UltSnap);
        if (Main.netMode == NetmodeID.SinglePlayer && Owner != null)
            ScreenBreakFinisherSystem.TriggerDetonation(Owner.whoAmI, ResolveFinisherFocal());

        bool hasThunder = np != null && NaughtPlayer.HasThunderCore;
        bool hasSync = np != null && np.HasSynchronizedExecution;
        if (np != null)
        {
            Projectile.CritChance = np.GetNaughtCritChance();
        }

        NPC? primaryTarget = null;

        ApplyPendingResurgeHits(np, ref primaryTarget);
        pendingResurgeHits.Clear();
        if (primaryTarget is not { active: true, life: > 0 })
            primaryTarget = FindPrimaryTarget();

        if (hasThunder && np != null)
        {
            Vector2 strikeOrigin =
                primaryTarget != null
                    ? primaryTarget.Center
                    : np.Player.Center + new Vector2(LockedFacingDir * 200f, 0f);
            np.QueueThunderCoreBarrage(primaryTarget?.whoAmI ?? -1, strikeOrigin, SnapEligibility);
        }

        if (np != null && np.HasVoidHorizon)
        {
            SpawnVoidHorizonFissures(np, primaryTarget);
        }

        if (hasSync)
        {
            PerformCloneSheathingCrossSlash(ref primaryTarget);
        }

        if (np != null && np.HasEmancipatorWill)
        {
            np.EmancipatorCritBuffTimer = 600;
        }

        if (np != null && np.Player.whoAmI == Main.myPlayer && !Main.dedServ)
        {
            np.AddUltCameraRecoil(new Vector2(LockedFacingDir * 14f, 2f));
            np.PunchUltCameraZoom(-0.24f);
        }
        ApplyDomainFlashPulse(0.85f, 0f);
        SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, doubleRing: true);
        hitstopFrames = ScaleUltTicks(8, minTicks: 1);
    }

    private void ShatterPersistentSeams()
    {
        // Shatter persistent dimensional cleave seams upon sheathing snap
        for (int i = ActiveSeams.Count - 1; i >= 0; i--)
        {
            UltCleaveSeam3D seam = ActiveSeams[i];
            if (seam.PersistUntilSnap)
            {
                seam.PersistUntilSnap = false;
                seam.Age = 0;
                seam.MaxAge = 18;
                ActiveSeams[i] = seam;
            }
        }
    }

    private void ApplyPendingResurgeHits(NaughtPlayer? np, ref NPC? primaryTarget)
    {
        for (int i = 0; i < pendingResurgeHits.Count; i++)
        {
            var hit = pendingResurgeHits[i];
            if (hit.NpcWhoAmI >= 0 && hit.NpcWhoAmI < Main.maxNPCs)
            {
                NPC target = Main.npc[hit.NpcWhoAmI];
                if (
                    target.active
                    && target.life > 0
                    && !target.friendly
                    && (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
                    && target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == hit.Generation
                )
                {
                    if (primaryTarget == null || target.boss)
                        primaryTarget = target;

                    if (np != null)
                    {
                        np.StrikeNPC(
                            target,
                            hit.Damage,
                            LockedFacingDir,
                            crit: true,
                            knockBack: 10f,
                            sourceProj: Projectile,
                            isUltimate: true,
                            domainEligibility: SnapEligibility
                        );
                    }
                    else
                    {
                        target.SimpleStrikeNPC(
                            hit.Damage,
                            LockedFacingDir,
                            true,
                            10f,
                            WeepCompatibility.TrueMelee
                        );
                    }

                    SpawnImpactVisuals(CasterProjectile.Slot(Projectile), target.Center, true);
                }
            }
        }
    }

    private void SpawnVoidHorizonFissures(NaughtPlayer np, NPC? primaryTarget)
    {
        int fissureDmg = np.GetNaughtAbilityDamage(WeepBalance.Active.VoidHorizonDamageMult);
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
        {
            SpawnFallbackVoidFissure(primaryTarget, fissureDmg);
        }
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
                {
                    syncClonesScratch.Add(clone);
                }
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
