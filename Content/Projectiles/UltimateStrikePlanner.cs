using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class UltimateStrikePlanner
{
    internal static bool IsValidUltimateTarget(NPC? npc)
    {
        if (npc == null || !npc.active || npc.life <= 0 || npc.friendly || npc.isLikeATownNPC)
            return false;

        if (npc.type == NPCID.TargetDummy)
            return true;

        if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0)
            return true;

        return npc.CanBeChasedBy();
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
}
