using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class UltimateStrikePlanner
{
    internal static bool IsValidUltimateTarget(NPC? npc) => ChrysosTargeting.IsEnemyTarget(npc);

    internal static int ResolveInitialFacingDir(
        NPC? primary,
        Vector2 ownerMountedCenter,
        bool hasAuthorityAim,
        Vector2 aimWorld,
        int ownerDirection
    )
    {
        if (primary != null)
        {
            float dx = primary.Center.X - ownerMountedCenter.X;
            if (MathF.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        if (hasAuthorityAim)
        {
            float dx = aimWorld.X - ownerMountedCenter.X;
            if (MathF.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        return ownerDirection >= 0 ? 1 : -1;
    }

    internal static int ResolveResurgeFacingDir(
        int currentFacing,
        Vector2 referenceWorld,
        NPC? primary
    )
    {
        if (primary != null)
        {
            float dx = primary.Center.X - referenceWorld.X;
            if (MathF.Abs(dx) > 4f)
                return dx >= 0f ? 1 : -1;
        }

        return currentFacing >= 0 ? 1 : -1;
    }

    internal static byte EncodeResurgeFacingVariant(int facingDir) =>
        facingDir < 0 ? (byte)1 : (byte)0;

    internal static int DecodeResurgeFacingVariant(byte variant) => variant == 1 ? -1 : 1;

    internal static bool ShouldAwardKnotBonus(
        int targetWhoAmI,
        int anchorWhoAmI,
        bool anchorInStrikeSet,
        HashSet<int> uniqueKnotRoots
    ) => (targetWhoAmI == anchorWhoAmI || !anchorInStrikeSet) && uniqueKnotRoots.Add(anchorWhoAmI);

    internal static void OrderStrikeTargetsAnchorsFirst(
        IReadOnlyList<int> candidates,
        Func<int, int> resolveAnchorWhoAmI,
        List<int> ordered,
        List<int> segmentsScratch
    )
    {
        ordered.Clear();
        segmentsScratch.Clear();
        try
        {
            for (int i = 0; i < candidates.Count; i++)
            {
                int idx = candidates[i];
                if (idx == resolveAnchorWhoAmI(idx))
                    ordered.Add(idx);
                else
                    segmentsScratch.Add(idx);
            }
            ordered.AddRange(segmentsScratch);
        }
        finally
        {
            segmentsScratch.Clear();
        }
    }

    internal static void OrderUniqueStrikeTargetsAnchorsFirst(
        IReadOnlyList<int> candidates,
        Func<int, int> resolveAnchorWhoAmI,
        List<int> orderedUnique,
        List<int> segmentsScratch,
        HashSet<int> seenRootsScratch
    )
    {
        OrderStrikeTargetsAnchorsFirst(
            candidates,
            resolveAnchorWhoAmI,
            orderedUnique,
            segmentsScratch
        );
        seenRootsScratch.Clear();
        try
        {
            int write = 0;
            for (int i = 0; i < orderedUnique.Count; i++)
            {
                int idx = orderedUnique[i];
                if (seenRootsScratch.Add(resolveAnchorWhoAmI(idx)))
                    orderedUnique[write++] = idx;
            }
            if (write < orderedUnique.Count)
                orderedUnique.RemoveRange(write, orderedUnique.Count - write);
        }
        finally
        {
            seenRootsScratch.Clear();
        }
    }

    internal static void CollectUniqueTargetsInRange(
        Vector2 origin,
        float maxRangePx,
        Func<NPC, int> resolveAnchorWhoAmI,
        List<int> candidatesScratch,
        List<int> orderedUnique,
        List<int> segmentsScratch,
        HashSet<int> seenRootsScratch
    )
    {
        candidatesScratch.Clear();
        orderedUnique.Clear();
        try
        {
            for (int i = 0; i < Main.maxNPCs; i++)
            {
                NPC target = Main.npc[i];
                if (
                    IsValidUltimateTarget(target)
                    && Vector2.Distance(origin, target.Center) < maxRangePx
                )
                    candidatesScratch.Add(i);
            }

            OrderUniqueStrikeTargetsAnchorsFirst(
                candidatesScratch,
                whoAmI => resolveAnchorWhoAmI(Main.npc[whoAmI]),
                orderedUnique,
                segmentsScratch,
                seenRootsScratch
            );
        }
        finally
        {
            candidatesScratch.Clear();
        }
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

    internal static int ComputePreemptiveDamage(
        NaughtBalanceProfile profile,
        int baseDamage,
        bool hasE3
    )
    {
        float combinedBaseMult = hasE3 ? profile.E3RainbladeBaseMult : profile.RainbladeBaseMult;
        return Math.Max(1, (int)(baseDamage * (combinedBaseMult * 0.25f)));
    }

    internal static int ComputeRainbladeDamage(
        NaughtBalanceProfile profile,
        int index,
        int baseDamage,
        int detonated,
        bool hasE3
    )
    {
        float combinedBaseMult = hasE3 ? profile.E3RainbladeBaseMult : profile.RainbladeBaseMult;
        float rainbladeBaseMult = index <= 2 ? combinedBaseMult * 0.75f : combinedBaseMult;
        float rainbladeKnotMult = hasE3 ? profile.E3RainbladeKnotMult : profile.RainbladeKnotMult;
        return (int)(baseDamage * rainbladeBaseMult + detonated * baseDamage * rainbladeKnotMult);
    }

    internal static int ComputeResurgeDamage(
        NaughtBalanceProfile profile,
        int baseDamage,
        int remainingKnots,
        bool hasE5,
        bool hasKarma
    )
    {
        float resurgeBaseMult = hasE5 ? profile.E5ResurgeBaseMult : profile.ResurgeBaseMult;
        float resurgeKnotMult = hasE5 ? profile.E5ResurgeKnotMult : profile.ResurgeKnotMult;
        float resurgeKarmaScale = hasKarma ? profile.KarmaSeverResurgeBonusMult : 1f;
        return (int)(
            (baseDamage * resurgeBaseMult + remainingKnots * baseDamage * resurgeKnotMult)
            * resurgeKarmaScale
        );
    }

    internal static float ResolveImpactCueAngle(
        WeepCueId cueId,
        byte variant,
        int lockedFacingDir
    ) =>
        (cueId, variant) switch
        {
            (WeepCueId.UltPreemptiveHit, 1) => MathHelper.ToRadians(
                lockedFacingDir > 0 ? 8f : 172f
            ),
            (WeepCueId.UltPreemptiveHit, 2) => MathHelper.ToRadians(
                lockedFacingDir > 0 ? 26f : 154f
            ),
            (WeepCueId.UltRainblade, 1) => lockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f,
            (WeepCueId.UltRainblade, 2) => MathHelper.ToRadians(-146f),
            (WeepCueId.UltRainblade, 3) => MathHelper.ToRadians(34f),
            (WeepCueId.UltResurge, _) => MathHelper.Pi,
            _ => 0f,
        };

    internal static (float AnomalyPulse, float NegativeFlash) ResolveImpactCuePulses(
        WeepCueId cueId,
        byte variant
    )
    {
        float anomalyPulse = cueId switch
        {
            WeepCueId.UltPreemptiveHit => 0.36f,
            WeepCueId.UltSnap => 0.85f,
            _ => 1f,
        };
        float rainbladeFlash = variant == 3 ? 0.50f : 0.38f;
        float negativeFlash = cueId switch
        {
            WeepCueId.UltResurge => 1f,
            WeepCueId.UltRainblade => rainbladeFlash,
            _ => 0f,
        };
        return (anomalyPulse, negativeFlash);
    }

    [StructLayout(LayoutKind.Auto)]
    internal struct SwingCueState
    {
        internal bool PreemptiveKatanaCueSent;
        internal bool WindupCueSent;
        internal bool ResurgeWindupFlashCueSent;

        internal void Reset(bool windupAlreadySent = false)
        {
            PreemptiveKatanaCueSent = false;
            WindupCueSent = windupAlreadySent;
            ResurgeWindupFlashCueSent = false;
        }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct AuthorityTiming(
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

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct SwingCueEdges(bool TriggerWindupCue, int KatanaVariantCue);

    internal static SwingCueEdges EvaluateSwingCueEdges(
        ref SwingCueState cueState,
        in AuthorityTiming timing
    )
    {
        if (timing.Timer <= timing.UnsheathDuration || timing.IsSheathing || !timing.IsSwinging)
            return new SwingCueEdges(false, -1);

        if (timing.SwingType is 0 or 1)
        {
            if (timing.SwingTimer <= timing.PrePhaseEndTick)
            {
                if (!cueState.PreemptiveKatanaCueSent)
                {
                    cueState.PreemptiveKatanaCueSent = true;
                    return new SwingCueEdges(false, timing.SwingType);
                }

                return new SwingCueEdges(false, -1);
            }

            if (timing.SwingTimer < timing.CoilEndTick && !cueState.WindupCueSent)
            {
                cueState.WindupCueSent = true;
                return new SwingCueEdges(true, -1);
            }

            return new SwingCueEdges(false, -1);
        }

        if (timing.SwingType == 3 && timing.SwingTimer < timing.CoilEndTick)
        {
            float progress = timing.SwingTimer / (float)Math.Max(1, timing.CoilEndTick);
            bool reachedFlash =
                progress >= 0.70f
                || (timing.IsFastUltimateEnabled && timing.SwingTimer >= timing.CoilEndTick - 1);
            if (reachedFlash && !cueState.ResurgeWindupFlashCueSent)
            {
                cueState.ResurgeWindupFlashCueSent = true;
                return new SwingCueEdges(false, 2);
            }
        }

        return new SwingCueEdges(false, -1);
    }

    internal static int ResolveAuthorityDirection(int lockedFacingDir, in AuthorityTiming timing)
    {
        int dir = lockedFacingDir >= 0 ? 1 : -1;
        if (timing.Timer <= timing.UnsheathDuration || timing.IsSheathing)
            return dir;

        if (!timing.IsSwinging)
            return timing.SlashStage == 2 ? -dir : dir;

        return timing.SwingType switch
        {
            0 => timing.SwingTimer > timing.PrePhaseEndTick
            && timing.SwingTimer < timing.CoilEndTick
                ? -dir
                : dir,
            1 => timing.SwingTimer > timing.PrePhaseEndTick ? -dir : dir,
            _ => dir,
        };
    }

    internal static float ResolvePreemptiveForwardOffset(
        NPC? primary,
        float ultOriginX,
        int lockedFacingDir,
        float fallbackF
    )
    {
        if (primary != null)
        {
            float forwardProj = (primary.Center.X - ultOriginX) * lockedFacingDir;
            if (forwardProj > 12f)
                return MathHelper.Clamp(forwardProj * 0.55f, 44f, 96f);
        }

        return fallbackF;
    }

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
    )
    {
        if (isRemoteSpectator)
        {
            if (!initialized)
            {
                anchorWorld = safeFrameOrigin;
                initialized = true;
            }
            return;
        }

        if (!initialized)
        {
            anchorWorld = primary != null ? primary.Center : safeFrameOrigin;
            initialized = true;
        }

        if (!locked)
        {
            if (primary != null)
                anchorWorld = primary.Center;
            if (isAuthority && swingTimer >= coilEndTick)
                locked = true;
        }
    }
}
