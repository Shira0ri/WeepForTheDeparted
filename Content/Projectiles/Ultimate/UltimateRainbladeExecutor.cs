using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class UltimateRainbladeExecutor
{
    private readonly HashSet<int> uniqueKnotRootsScratch = new();
    private readonly HashSet<int> cutRootsScratch = new();
    private readonly List<int> strikeCandidatesScratch = new(32);
    private readonly List<int> strikeOrderedScratch = new(32);
    private readonly List<int> strikeSegmentsScratch = new(32);
    private UltimateStrikePlanner.SwingCueState swingCueState;

    internal void ResetSwingCueState(bool windupAlreadySent = false) =>
        swingCueState.Reset(windupAlreadySent);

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

    internal static bool ShouldAwardKnotBonus(
        int targetWhoAmI,
        int anchorWhoAmI,
        bool anchorInStrikeSet,
        HashSet<int> uniqueKnotRoots
    ) =>
        UltimateStrikePlanner.ShouldAwardKnotBonus(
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
        UltimateStrikePlanner.OrderStrikeTargetsAnchorsFirst(
            candidates,
            resolveAnchorWhoAmI,
            ordered,
            segmentsScratch
        );

    internal static int ResolveResurgeFacingDir(
        int currentFacing,
        Vector2 referenceWorld,
        NPC? primary
    ) => UltimateStrikePlanner.ResolveResurgeFacingDir(currentFacing, referenceWorld, primary);

    internal static float ResolvePreemptiveForwardOffset(
        NPC? primary,
        float ultOriginX,
        int lockedFacingDir,
        float fallbackF
    ) =>
        UltimateStrikePlanner.ResolvePreemptiveForwardOffset(
            primary,
            ultOriginX,
            lockedFacingDir,
            fallbackF
        );

    internal static void UpdateResurgeAnchor(
        ref Vector2 anchorWorld,
        ref bool initialized,
        ref bool locked,
        bool isRemoteSpectator,
        bool isAuthority,
        int swingTimer,
        int coilEndTick,
        Vector2 safeFrameOrigin,
        NPC? primary
    ) =>
        UltimateStrikePlanner.UpdateResurgeAnchor(
            ref anchorWorld,
            ref initialized,
            ref locked,
            isRemoteSpectator,
            isAuthority,
            swingTimer,
            coilEndTick,
            safeFrameOrigin,
            primary
        );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct AuthorityTimingInput(
        int Timer,
        int UnsheathDuration,
        bool IsSheathing,
        bool IsSwinging,
        int SwingType,
        int SwingTimer,
        int PrePhaseEndTick,
        int CoilEndTick,
        int SlashStage,
        bool IsFastUltimateEnabled
    );

    internal int EvaluateAuthorityCueAndDirection(
        int lockedFacingDir,
        in AuthorityTimingInput input,
        out bool triggerWindupCue,
        out int katanaVariantCue
    )
    {
        var timing = new UltimateStrikePlanner.AuthorityTiming(
            input.Timer,
            input.UnsheathDuration,
            input.IsSheathing,
            input.IsSwinging,
            input.SwingType,
            input.SwingTimer,
            input.PrePhaseEndTick,
            input.CoilEndTick,
            input.SlashStage,
            input.IsFastUltimateEnabled
        );
        UltimateStrikePlanner.SwingCueEdges cueEdges = UltimateStrikePlanner.EvaluateSwingCueEdges(
            ref swingCueState,
            in timing
        );
        triggerWindupCue = cueEdges.TriggerWindupCue;
        katanaVariantCue = cueEdges.KatanaVariantCue;
        return UltimateStrikePlanner.ResolveAuthorityDirection(lockedFacingDir, in timing);
    }

    internal static int SiphonMoveSpeedTicks => WeepBalance.SiphonMoveSpeedTicks;
    internal static int ThunderCoreBuffTicks => WeepBalance.Active.ThunderCoreBuffTicks;
    internal static float SeamIntensity => RainbladeFlowerTuning.SeamIntensity;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct KnotTargetInfo(NPC Root, int Stacks);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RainbladeContext(
        int OwnerSlot,
        Vector2 OwnerMountedCenter,
        bool IsLocalOwner,
        Vector2 UltOrigin,
        int LockedFacingDir,
        int ProjectileDamage,
        int AbilityDamage,
        float AbilityAnimSpeed,
        float CinematicSpeed,
        bool HasBladesongRain,
        bool HasEidolon3,
        bool CameraLocked,
        Vector2 LockedScreenPos
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RainbladeHost(
        Action<byte> EmitPreemptiveCue,
        Action<byte, Vector2, NPC?> SendPreemptiveImpact,
        Action<byte> EmitRainbladeCue,
        Action<byte, Vector2, NPC?, int> SendRainbladeImpact,
        Action<Vector2> AddCameraRecoil,
        Action<float> PunchCameraZoom,
        Action<float, float> ApplyDomainFlashPulse,
        Action<int> ApplyHitstop,
        Func<int> GetHitstopFrames,
        Action<int> ExtendSlashCooldown,
        Action<Vector2, float, int> AddPreemptiveSeam,
        Action<int, float, Vector2, NPC?, float> PresentSinglePlayerRainblade,
        Func<NPC, KnotTargetInfo> ResolveKnot,
        Func<NPC, int, int> DetonateKnots,
        Action<NPC, int, int, float> StrikeNpc,
        Action<NPC, float, int, int, float> TriggerDismember,
        Action<Vector2, int> TriggerSiphon,
        Action<NPC, Vector2, float, float, int> SpawnNeedle
    );

    internal static NPC? FindPrimaryTarget(
        Vector2 ownerMountedCenter,
        Func<NPC, KnotTargetInfo> resolveKnot
    )
    {
        NPC? bestTarget = null;
        int highestPriority = -1;
        int highestKnots = -1;
        int highestHp = -1;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (
                !UltimateStrikePlanner.IsValidUltimateTarget(target)
                || Vector2.Distance(ownerMountedCenter, target.Center) >= 2200f
            )
                continue;

            int knots = resolveKnot(target).Stacks;
            bool isBoss =
                target.boss
                || NPCID.Sets.ShouldBeCountedAsBoss[target.type]
                || (
                    target.realLife >= 0
                    && target.realLife < Main.maxNPCs
                    && Main.npc[target.realLife].boss
                );
            int priority;
            if (isBoss)
                priority = 2;
            else if (target.type != NPCID.TargetDummy)
                priority = 1;
            else
                priority = 0;

            if (
                priority > highestPriority
                || (
                    priority == highestPriority
                    && (knots > highestKnots || (knots == highestKnots && target.life > highestHp))
                )
            )
            {
                highestPriority = priority;
                highestKnots = knots;
                highestHp = target.life;
                bestTarget = target;
            }
        }

        return bestTarget;
    }

    internal static void ExecutePreemptiveRainblade(
        in RainbladeContext ctx,
        in RainbladeHost host,
        int preIndex,
        float angle
    )
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            host.EmitPreemptiveCue((byte)preIndex);

        if (ctx.IsLocalOwner && !Main.dedServ)
        {
            Vector2 preRecoil = new(ctx.LockedFacingDir * 4.5f, preIndex == 2 ? 4f : -1.5f);
            host.AddCameraRecoil(preRecoil);
            host.PunchCameraZoom(-0.08f);
        }

        host.ApplyDomainFlashPulse(0.36f, 0f);
        host.ApplyHitstop(1);

        NPC? primaryTarget = FindPrimaryTarget(ctx.OwnerMountedCenter, host.ResolveKnot);
        Vector2 forwardAnchor =
            ctx.UltOrigin + new Vector2(ctx.LockedFacingDir * 120f, preIndex == 2 ? 28f : -6f);
        Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : forwardAnchor;
        host.SendPreemptiveImpact((byte)preIndex, cutCenter, primaryTarget);
        host.AddPreemptiveSeam(cutCenter, angle, preIndex);

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage = ctx.ProjectileDamage > 0 ? ctx.ProjectileDamage : ctx.AbilityDamage;
        int preDamage = UltimateStrikePlanner.ComputePreemptiveDamage(
            profile,
            baseDamage,
            ctx.HasEidolon3
        );

        int enemiesHit = StrikePreemptiveTargets(ctx, host, preDamage, angle);
        if (enemiesHit == 0)
            UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(ctx.OwnerSlot, cutCenter, angle);
    }

    internal void ExecuteRainblade(
        in RainbladeContext ctx,
        in RainbladeHost host,
        int index,
        float angle
    )
    {
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();
        if (Main.netMode == NetmodeID.SinglePlayer)
            host.EmitRainbladeCue((byte)index);

        ApplyRainbladeCameraRecoil(ctx, host, index);
        host.ApplyDomainFlashPulse(index == 3 ? 1.0f : 0.90f, index == 3 ? 0.50f : 0.38f);
        host.ApplyHitstop(index == 3 ? 5 : 3);

        NPC? primaryTarget = FindPrimaryTarget(ctx.OwnerMountedCenter, host.ResolveKnot);
        Vector2 cutCenter = GetRainbladeCutCenter(ctx, primaryTarget);
        int flowerTotalTicks = UltimateStrikePlanner.ComputeFlowerScaledTotalTicks(
            ctx.AbilityAnimSpeed,
            ctx.CinematicSpeed,
            ctx.HasBladesongRain
        );
        float flowerDurationScale = UltimateStrikePlanner.ComputeFlowerDurationScale(
            flowerTotalTicks
        );
        if (primaryTarget != null)
        {
            int flowerCooldown = UltimateStrikePlanner.ComputeFlowerLockoutCooldownTicks(
                (byte)index,
                flowerDurationScale,
                host.GetHitstopFrames()
            );
            host.ExtendSlashCooldown(flowerCooldown);
        }

        host.SendRainbladeImpact((byte)index, cutCenter, primaryTarget, flowerTotalTicks);
        host.PresentSinglePlayerRainblade(
            index,
            angle,
            cutCenter,
            primaryTarget,
            flowerDurationScale
        );

        NaughtBalanceProfile profile = WeepBalance.Active;
        int baseDamage = ctx.ProjectileDamage > 0 ? ctx.ProjectileDamage : ctx.AbilityDamage;
        int enemiesHit = StrikeRainbladeTargets(ctx, host, profile, index, baseDamage, angle);
        uniqueKnotRootsScratch.Clear();
        cutRootsScratch.Clear();

        if (enemiesHit == 0)
            UltimateVfxPresenter.SpawnRainbladeEmptyDust(ctx.OwnerSlot, cutCenter, angle);
    }

    private static int StrikePreemptiveTargets(
        in RainbladeContext ctx,
        in RainbladeHost host,
        int preDamage,
        float angle
    )
    {
        int enemiesHit = 0;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC target = Main.npc[i];
            if (
                !UltimateStrikePlanner.IsValidUltimateTarget(target)
                || Vector2.Distance(ctx.OwnerMountedCenter, target.Center) >= 1800f
            )
                continue;

            if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
                host.StrikeNpc(target, preDamage, ctx.LockedFacingDir, 2f);

            UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(ctx.OwnerSlot, target.Center, angle);
            enemiesHit++;
        }

        return enemiesHit;
    }

    private static void ApplyRainbladeCameraRecoil(
        in RainbladeContext ctx,
        in RainbladeHost host,
        int index
    )
    {
        if (!ctx.IsLocalOwner || Main.dedServ)
            return;

        Vector2 recoilVec = index switch
        {
            1 => new Vector2(14f, 2f),
            2 => new Vector2(-12f, -15f),
            _ => new Vector2(16f, 22f),
        };
        host.AddCameraRecoil(recoilVec);
        host.PunchCameraZoom(index == 3 ? -0.45f : -0.28f);
    }

    private int StrikeRainbladeTargets(
        in RainbladeContext ctx,
        in RainbladeHost host,
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        float angle
    )
    {
        int enemiesHit = 0;
        strikeCandidatesScratch.Clear();
        strikeOrderedScratch.Clear();
        try
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC target = Main.npc[i];
                if (
                    UltimateStrikePlanner.IsValidUltimateTarget(target)
                    && Vector2.Distance(ctx.OwnerMountedCenter, target.Center) < 1800f
                )
                    strikeCandidatesScratch.Add(i);
            }

            var resolveKnot = host.ResolveKnot;
            UltimateStrikePlanner.OrderStrikeTargetsAnchorsFirst(
                strikeCandidatesScratch,
                whoAmI => resolveKnot(Main.npc[whoAmI]).Root.whoAmI,
                strikeOrderedScratch,
                strikeSegmentsScratch
            );

            for (int i = 0; i < strikeOrderedScratch.Count; i++)
            {
                NPC target = Main.npc[strikeOrderedScratch[i]];
                if (!UltimateStrikePlanner.IsValidUltimateTarget(target))
                    continue;
                ApplyRainbladeTargetHit(
                    ctx,
                    host,
                    profile,
                    index,
                    baseDamage,
                    target,
                    angle,
                    ref enemiesHit
                );
            }
        }
        finally
        {
            strikeCandidatesScratch.Clear();
            strikeOrderedScratch.Clear();
        }

        return enemiesHit;
    }

    private void ApplyRainbladeTargetHit(
        in RainbladeContext ctx,
        in RainbladeHost host,
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        NPC target,
        float angle,
        ref int enemiesHit
    )
    {
        NPC root = host.ResolveKnot(target).Root;
        bool anchorInRange =
            UltimateStrikePlanner.IsValidUltimateTarget(root)
            && Vector2.Distance(ctx.OwnerMountedCenter, root.Center) < 1800f;
        int detonated = UltimateStrikePlanner.ShouldAwardKnotBonus(
            target.whoAmI,
            root.whoAmI,
            anchorInRange,
            uniqueKnotRootsScratch
        )
            ? host.DetonateKnots(root, 3)
            : 0;
        if (detonated > 0)
            host.TriggerSiphon(target.Center, detonated);

        if (ctx.HasBladesongRain && detonated > 0)
            SpawnBladesongNeedles(host, target, detonated, profile.BladesongNeedleMult);

        int strikeDamage = UltimateStrikePlanner.ComputeRainbladeDamage(
            profile,
            index,
            baseDamage,
            detonated,
            ctx.HasEidolon3
        );
        if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
            host.StrikeNpc(target, strikeDamage, ctx.LockedFacingDir, 4f);

        if (cutRootsScratch.Add(root.whoAmI))
            host.TriggerDismember(target, angle, 240, 14, SeamIntensity);

        enemiesHit++;
    }

    private static void SpawnBladesongNeedles(
        in RainbladeHost host,
        NPC target,
        int detonated,
        float damageMult
    )
    {
        float baseFanAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        for (int n = 0; n < detonated; n++)
        {
            float fanAngle =
                baseFanAngle
                + MathHelper.TwoPi * (n / (float)detonated)
                + Main.rand.NextFloat(-0.28f, 0.28f);
            Vector2 needleVel = fanAngle.ToRotationVector2() * Main.rand.NextFloat(12f, 16f);
            float launchUpdates = Main.rand.Next(30, 42);
            host.SpawnNeedle(
                target,
                needleVel,
                damageMult,
                launchUpdates,
                WeepProjectileKinds.BloodBlossomNeedleType
            );
        }
    }

    private static Vector2 GetRainbladeCutCenter(in RainbladeContext ctx, NPC? primaryTarget)
    {
        if (primaryTarget != null)
            return primaryTarget.Center;
        if (Main.netMode != NetmodeID.SinglePlayer)
            return ctx.UltOrigin + new Vector2(ctx.LockedFacingDir * 160f, 0f);
        Vector2 screenCenter = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        return ctx.CameraLocked
            ? ctx.LockedScreenPos + screenCenter
            : Main.screenPosition + screenCenter;
    }
}
