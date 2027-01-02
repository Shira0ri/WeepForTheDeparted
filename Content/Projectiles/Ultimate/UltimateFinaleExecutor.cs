using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class UltimateFinaleExecutor
{
    [StructLayout(LayoutKind.Auto)]
    private struct PendingResurgeHit
    {
        public int NpcWhoAmI;
        public uint Generation;
        public int Damage;
    }

    private readonly List<PendingResurgeHit> pendingResurgeHits = new();
    private readonly List<int> resurgeCandidatesScratch = new(32);
    private readonly List<int> resurgeOrderedScratch = new(32);
    private readonly List<int> resurgeSegmentsScratch = new(32);
    private readonly HashSet<int> uniqueKnotRootsScratch = new();
    private readonly HashSet<int> cutRootsScratch = new();

    private Vector2 resurgeAnchorWorld;
    private bool resurgeAnchorInitialized;

    private int knottedRainbladeMask;

    internal void ClearPendingHits()
    {
        pendingResurgeHits.Clear();
        knottedRainbladeMask = 0;
    }

    internal bool ResurgeAnchorLocked { get; set; }

    internal Vector2 ResolveResurgeAnchor(Vector2 fallback) =>
        resurgeAnchorInitialized ? resurgeAnchorWorld : fallback;

    internal void PrepareResurgeAnchor(NPC? primary, Vector2 fallback)
    {
        resurgeAnchorWorld = primary != null ? primary.Center : fallback;
        resurgeAnchorInitialized = true;
        ResurgeAnchorLocked = false;
    }

    internal void UpdateResurgeAnchor(
        bool isRemoteSpectator,
        bool isAuthority,
        int swingTimer,
        int coilEndTick,
        Vector2 safeFrameOrigin,
        NPC? primary
    )
    {
        bool locked = ResurgeAnchorLocked;
        UltimateStrikePlanner.UpdateResurgeAnchor(
            ref resurgeAnchorWorld,
            ref resurgeAnchorInitialized,
            ref locked,
            isRemoteSpectator,
            isAuthority,
            swingTimer,
            coilEndTick,
            safeFrameOrigin,
            primary
        );
        ResurgeAnchorLocked = locked;
    }

    internal void ApplyReplicaAnchor(int stage, Vector2 stateResurgeAnchor)
    {
        if (stage >= 4 || ResurgeAnchorLocked)
        {
            resurgeAnchorWorld = stateResurgeAnchor;
            resurgeAnchorInitialized = true;
        }
    }

    internal int TotalKnotsDetonatedInUlt { get; private set; }
    internal int KnottedRainbladeCount =>
        System.Numerics.BitOperations.PopCount((uint)knottedRainbladeMask);
    internal int SiphonHealedHpInUlt { get; private set; }

    internal static float VoidHorizonDamageMult => WeepBalance.Active.VoidHorizonDamageMult;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SiphonHost(
        Action<int> SendVitals,
        Action<Vector2, Vector2, int> SpawnTrails,
        Action<Vector2, Vector2> SpawnHealFeedback
    );

    internal void RecordRainbladeKnotDetonation(int rainbladeIndex)
    {
        if (rainbladeIndex is >= 1 and <= WeepBalance.ThunderCoreMaxStacks)
            knottedRainbladeMask |= 1 << (rainbladeIndex - 1);
    }

    internal void TryTriggerDepartedSiphon(
        Player ownerPlayer,
        bool hasDepartedSiphon,
        Vector2 sourceCenter,
        int knotsDetonated,
        int maxSiphonKnots,
        in SiphonHost host,
        int rainbladeIndex = 0
    )
    {
        if (knotsDetonated > 0)
        {
            TotalKnotsDetonatedInUlt += knotsDetonated;
            RecordRainbladeKnotDetonation(rainbladeIndex);
        }
        if (!hasDepartedSiphon || knotsDetonated <= 0)
            return;

        if (!Main.dedServ)
            host.SpawnTrails(sourceCenter, ownerPlayer.MountedCenter, knotsDetonated);

        int cappedKnots = Math.Min(maxSiphonKnots, TotalKnotsDetonatedInUlt);
        int targetTotalHeal = (int)
            MathF.Round(
                ownerPlayer.statLifeMax2 * (cappedKnots * WeepBalance.Active.SiphonHealPerKnot)
            );
        int healNow = targetTotalHeal - SiphonHealedHpInUlt;
        if (healNow <= 0)
            return;

        SiphonHealedHpInUlt += healNow;
        int before = ownerPlayer.statLife;
        int actualHeal;
        if (Main.netMode == NetmodeID.Server)
        {
            ownerPlayer.statLife = Math.Min(ownerPlayer.statLifeMax2, before + healNow);
            actualHeal = ownerPlayer.statLife - before;
            if (actualHeal > 0)
                host.SendVitals(actualHeal);
        }
        else
        {
            ownerPlayer.Heal(healNow);
            actualHeal = ownerPlayer.statLife - before;
        }

        if (actualHeal > 0)
            host.SpawnHealFeedback(ownerPlayer.Center, ownerPlayer.MountedCenter);
    }

    internal void ApplyPostUltimateSiphonHaste(
        Player owner,
        int ownerSlot,
        bool hasDepartedSiphon,
        Action<int> setSiphonMoveSpeedTimer
    )
    {
        if (
            !owner.active
            || owner.dead
            || owner.ghost
            || !hasDepartedSiphon
            || TotalKnotsDetonatedInUlt <= 0
        )
            return;

        setSiphonMoveSpeedTimer(UltimateRainbladeExecutor.SiphonMoveSpeedTicks);
        if (owner.whoAmI == Main.myPlayer)
            UltimateCuePresenter.SpawnSiphonHasteFeedback(
                ownerSlot,
                owner.Center,
                owner.MountedCenter
            );
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ResurgeContext(
        int OwnerSlot,
        Vector2 OwnerMountedCenter,
        bool IsLocalOwner,
        Vector2 SafeFrameOrigin,
        int LockedFacingDir,
        int ProjectileDamage,
        int AbilityDamage,
        bool HasEidolon5,
        bool HasKarmaSever,
        bool HiddenCameraReleased,
        int OverflowDream,
        bool HasEmancipatorWill,
        Player OwnerPlayer
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ResurgeHost(
        Func<NPC?> FindPrimaryTarget,
        Action EmitResurgeCue,
        Action<byte, Vector2, NPC?> SendResurgeImpact,
        Action<float, float> ApplyDomainFlashPulse,
        Action<int> ApplyHitstop,
        Func<Vector2, (Matrix ViewTransform, float Zoom)> ResolveViewTransform,
        Action<Vector2> HoldCameraAt,
        Action<Vector2> SetFinisherFocal,
        Action<Vector2, Vector2, Vector2, Matrix, float, NPC?, bool> PresentAuthorityResurge,
        Func<NPC, UltimateRainbladeExecutor.KnotTargetInfo> ResolveKnot,
        Action<NPC> ClearKnots,
        Func<NPC, uint> GetSpawnGeneration,
        Action<Vector2, int> TriggerSiphon,
        Action<NPC, float, int, int> TriggerDismember,
        Action<Vector2> SpawnTargetDust,
        Action<int> SetSlashedDream,
        Action ClearOverflowDream,
        Action<int> AddSlashedDream
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SnapContext(
        int OwnerSlot,
        bool IsLocalOwner,
        int LockedFacingDir,
        bool HasThunderCore,
        bool HasVoidHorizon,
        bool HasSynchronizedExecution,
        bool HasEmancipatorWill,
        Vector2 OwnerCenter
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SnapHost(
        Action EndDismemberCast,
        Action EmitSnapCue,
        Action PresentFinisherDetonation,
        Func<NPC?> FindPrimaryTarget,
        Func<NPC, uint> GetSpawnGeneration,
        Action<NPC, int, int, float> StrikeNpcCritical,
        Action<Vector2> SpawnResurgeImpactVisuals,
        Action<int, int> QueueThunderCoreBarrage,
        Action<NPC?> SpawnVoidHorizonFissures,
        Action<NPC?> PerformCloneCrossSlash,
        Action SetEmancipatorCritBuff,
        Action<Vector2> AddCameraRecoil,
        Action<float> PunchCameraZoom,
        Action<int> ApplyHitstop
    );

    internal void ExecuteStygianResurge(
        in ResurgeContext ctx,
        in ResurgeHost host,
        float resurgeAngle
    )
    {
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();
        if (Main.netMode == NetmodeID.SinglePlayer)
            host.EmitResurgeCue();

        host.ApplyDomainFlashPulse(1.0f, 1.0f);
        host.ApplyHitstop(5);

        NPC? primaryTarget = host.FindPrimaryTarget();
        if (!resurgeAnchorInitialized)
        {
            resurgeAnchorWorld = primaryTarget != null ? primaryTarget.Center : ctx.SafeFrameOrigin;
            resurgeAnchorInitialized = true;
        }
        else if (!ResurgeAnchorLocked && primaryTarget != null)
        {
            resurgeAnchorWorld = primaryTarget.Center;
        }
        ResurgeAnchorLocked = true;

        Vector2 anchorWorld = resurgeAnchorWorld;
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        var (viewTransform, zoom) = host.ResolveViewTransform(screenSize);
        Vector2 screenOrigin = Main.screenPosition;
        if (ctx.IsLocalOwner && !Main.dedServ)
        {
            screenOrigin = UltimateCameraDirector.ComputeResurgeFrameScreenPos(
                anchorWorld,
                ctx.LockedFacingDir,
                screenSize,
                viewTransform
            );
            if (!ctx.HiddenCameraReleased)
                host.HoldCameraAt(screenOrigin);
        }

        Vector2 cleaveCenter = anchorWorld;
        bool beginSinglePlayerFracture = Main.netMode == NetmodeID.SinglePlayer;
        if (beginSinglePlayerFracture)
            host.SetFinisherFocal(cleaveCenter);

        byte facingVariant = UltimateStrikePlanner.EncodeResurgeFacingVariant(ctx.LockedFacingDir);
        host.SendResurgeImpact(facingVariant, cleaveCenter, primaryTarget);
        host.PresentAuthorityResurge(
            cleaveCenter,
            screenOrigin,
            screenSize,
            viewTransform,
            zoom,
            primaryTarget,
            beginSinglePlayerFracture
        );

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage = ctx.ProjectileDamage > 0 ? ctx.ProjectileDamage : ctx.AbilityDamage;
        QueueResurgeTargets(ctx, host, profile, baseDamage, resurgeAngle);
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();

        RefundResurgeDream(ctx, host, profile, TotalKnotsDetonatedInUlt);
    }

    internal void ExecuteSheathingSnap(in SnapContext ctx, in SnapHost host)
    {
        host.EndDismemberCast();
        host.EmitSnapCue();
        host.PresentFinisherDetonation();

        NPC? primaryTarget = ApplyPendingResurgeHits(ctx, host);
        pendingResurgeHits.Clear();
        if (primaryTarget is not { active: true, life: > 0 })
            primaryTarget = host.FindPrimaryTarget();

        if (ctx.HasThunderCore)
            host.QueueThunderCoreBarrage(primaryTarget?.whoAmI ?? -1, KnottedRainbladeCount);

        if (ctx.HasVoidHorizon)
            host.SpawnVoidHorizonFissures(primaryTarget);

        if (ctx.HasSynchronizedExecution)
            host.PerformCloneCrossSlash(primaryTarget);

        if (ctx.HasEmancipatorWill)
            host.SetEmancipatorCritBuff();

        if (ctx.IsLocalOwner && !Main.dedServ)
        {
            host.AddCameraRecoil(new Vector2(ctx.LockedFacingDir * 14f, 2f));
            host.PunchCameraZoom(-0.24f);
        }

        host.ApplyHitstop(8);
    }

    private void QueueResurgeTargets(
        in ResurgeContext ctx,
        in ResurgeHost host,
        NaughtBalanceProfile profile,
        int baseDamage,
        float resurgeAngle
    )
    {
        try
        {
            var resolveKnot = host.ResolveKnot;
            UltimateStrikePlanner.CollectUniqueTargetsInRange(
                ctx.OwnerMountedCenter,
                2200f,
                npc => resolveKnot(npc).Root.whoAmI,
                resurgeCandidatesScratch,
                resurgeOrderedScratch,
                resurgeSegmentsScratch,
                uniqueKnotRootsScratch
            );

            for (int i = 0; i < resurgeOrderedScratch.Count; i++)
            {
                NPC target = Main.npc[resurgeOrderedScratch[i]];
                if (!UltimateStrikePlanner.IsValidUltimateTarget(target))
                    continue;

                UltimateRainbladeExecutor.KnotTargetInfo knotInfo = resolveKnot(target);
                NPC root = knotInfo.Root;
                int remainingKnots = uniqueKnotRootsScratch.Add(root.whoAmI) ? knotInfo.Stacks : 0;
                if (remainingKnots > 0)
                {
                    host.ClearKnots(root);
                    host.TriggerSiphon(target.Center, remainingKnots);
                }

                QueueResurgeHit(
                    ctx,
                    host,
                    profile,
                    baseDamage,
                    resurgeAngle,
                    target,
                    root,
                    remainingKnots
                );
            }
        }
        finally
        {
            resurgeOrderedScratch.Clear();
        }
    }

    private void QueueResurgeHit(
        in ResurgeContext ctx,
        in ResurgeHost host,
        NaughtBalanceProfile profile,
        int baseDamage,
        float resurgeAngle,
        NPC target,
        NPC root,
        int remainingKnots
    )
    {
        int resurgeDamage = UltimateStrikePlanner.ComputeResurgeDamage(
            profile,
            baseDamage,
            remainingKnots,
            ctx.HasEidolon5,
            ctx.HasKarmaSever
        );
        pendingResurgeHits.Add(
            new PendingResurgeHit
            {
                NpcWhoAmI = target.whoAmI,
                Generation = host.GetSpawnGeneration(target),
                Damage = resurgeDamage,
            }
        );

        if (cutRootsScratch.Add(root.whoAmI))
            host.TriggerDismember(target, resurgeAngle, 280, 2);

        host.SpawnTargetDust(target.Center);
    }

    private static void RefundResurgeDream(
        in ResurgeContext ctx,
        in ResurgeHost host,
        NaughtBalanceProfile profile,
        int totalKnotsDetonated
    )
    {
        int refundedCharges = ctx.OverflowDream;
        host.SetSlashedDream(ChrysosDebug.InfiniteUltEnergy ? int.MaxValue : refundedCharges);
        host.ClearOverflowDream();

        if (refundedCharges > 0 && !Main.dedServ)
            SoundEngine.PlaySound(
                SoundID.Item4 with
                {
                    Pitch = 0.35f,
                    Volume = 0.85f,
                },
                ctx.OwnerPlayer.Center
            );

        if (!ctx.HasEmancipatorWill)
            return;

        int knotRefund = Math.Min(totalKnotsDetonated / 3, profile.EmancipatorMaxDreamRefund);
        if (knotRefund <= 0)
            return;

        host.AddSlashedDream(knotRefund);
        if (refundedCharges == 0 && !Main.dedServ)
            SoundEngine.PlaySound(
                SoundID.Item4 with
                {
                    Pitch = 0.45f,
                    Volume = 0.85f,
                },
                ctx.OwnerPlayer.Center
            );
        if (ctx.IsLocalOwner && !Main.dedServ)
        {
            CombatText.NewText(
                ctx.OwnerPlayer.Hitbox,
                new Color(255, 195, 75),
                $"+{knotRefund} Slashed Dream",
                dramatic: true
            );
        }
    }

    private NPC? ApplyPendingResurgeHits(in SnapContext ctx, in SnapHost host)
    {
        NPC? primaryTarget = null;
        for (int i = 0; i < pendingResurgeHits.Count; i++)
        {
            PendingResurgeHit hit = pendingResurgeHits[i];
            if (hit.NpcWhoAmI < 0 || hit.NpcWhoAmI >= Main.maxNPCs)
                continue;

            NPC target = Main.npc[hit.NpcWhoAmI];
            if (host.GetSpawnGeneration(target) != hit.Generation)
                continue;

            NPC? strikeTarget = ChrysosTargeting.IsDamageableEnemyTarget(target)
                ? target
                : ChrysosTargeting.FindClosestDamageableSegment(target, ctx.OwnerCenter);
            if (strikeTarget == null)
                continue;

            if (primaryTarget == null || ChrysosTargeting.IsBossTarget(strikeTarget))
                primaryTarget = strikeTarget;

            host.StrikeNpcCritical(strikeTarget, hit.Damage, ctx.LockedFacingDir, 10f);
            host.SpawnResurgeImpactVisuals(strikeTarget.Center);
        }

        return primaryTarget;
    }
}
