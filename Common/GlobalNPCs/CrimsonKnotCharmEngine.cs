using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotCharmEngine
{
    internal static int CrucibleDebuffType => ModContent.BuffType<ShadowCrucibleDebuff>();

    internal static float GetCrucibleDotMultiplier(int overlapCount)
    {
        if (overlapCount <= 0)
            return 1f;

        var amps = WeepBalance.Active.CrucibleDotAmps;
        int idx = Math.Clamp(overlapCount, 1, amps.Length) - 1;
        return amps[idx];
    }

    internal static bool IsEligibleCruciblePlayer(Player? player) =>
        player is { active: true, dead: false, ghost: false };

    internal static bool HasAnchorOrSelfDebuff(NPC npc, int debuffType)
    {
        if (npc == null || !npc.active)
            return false;

        if (npc.HasBuff(debuffType))
            return true;

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        return anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && anchor.HasBuff(debuffType);
    }

    internal static void ClearCruciblePerFrameState(
        ref int overlapCount,
        HashSet<int> crucibleOwners,
        bool preserveLiveOwners,
        Func<int, bool> isValidOwner
    )
    {
        overlapCount = 0;
        if (preserveLiveOwners)
            PruneInvalidCrucibleOwners(crucibleOwners, isValidOwner);
        else
            crucibleOwners.Clear();
    }

    internal static void RegisterCrucibleOverlapOwner(
        HashSet<int> crucibleOwners,
        ref int currentOwner,
        int ownerWhoAmI,
        Func<int, bool> isValidOwner
    )
    {
        crucibleOwners.Add(ownerWhoAmI);
        if (currentOwner < 0 || !isValidOwner(currentOwner))
            currentOwner = ownerWhoAmI;
    }

    internal static void PruneInvalidCrucibleOwners(
        HashSet<int> crucibleOwners,
        Func<int, bool> isValidOwner
    ) => crucibleOwners.RemoveWhere(slot => !isValidOwner(slot));

    internal static int FindLowestValidCrucibleOwner(
        HashSet<int> crucibleOwners,
        Func<int, bool> isValidOwner
    )
    {
        PruneInvalidCrucibleOwners(crucibleOwners, isValidOwner);
        if (crucibleOwners.Count == 0)
            return -1;
        int lowest = int.MaxValue;
        foreach (int owner in crucibleOwners)
            lowest = Math.Min(lowest, owner);
        return lowest;
    }

    internal static float ComputeCrucibleDisplayedChargeRatio(
        float accumulatedDot,
        int otherDebuffs,
        int maxCap,
        int floorPerDebuff,
        float popRatio
    )
    {
        int floorBurst = Math.Min(otherDebuffs, 4) * floorPerDebuff;
        float projected = Math.Max(accumulatedDot * popRatio, floorBurst);
        return MathHelper.Clamp(projected / Math.Max(1, maxCap), 0f, 1f);
    }

    internal static void ClearCrucibleBuffsOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
    {
        if (crucibleDebuffType <= 0)
            return;

        int anchorIdx = anchor.FindBuffIndex(crucibleDebuffType);
        if (anchorIdx >= 0)
            anchor.DelBuff(anchorIdx);

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (seg.active && seg.realLife == anchor.whoAmI)
            {
                int segIdx = seg.FindBuffIndex(crucibleDebuffType);
                if (segIdx >= 0)
                    seg.DelBuff(segIdx);
            }
        }
    }

    internal static bool IsCrucibleOverlapCandidate(NPC npc, Vector2 clonePos, float radiusSq) =>
        npc.active
        && !npc.friendly
        && !npc.isLikeATownNPC
        && npc.lifeMax > 5
        && (!npc.dontTakeDamage || npc.type == NPCID.TargetDummy)
        && Vector2.DistanceSquared(clonePos, npc.Hitbox.ClosestPointInRect(clonePos)) < radiusSq;

    internal static void AmplifyCrucibleLifeRegen(
        NPC npc,
        int overlapCount,
        ref int damage,
        ref float accumulatedDot
    )
    {
        float dotMult = GetCrucibleDotMultiplier(overlapCount);
        int baseNegRegen = npc.lifeRegen == int.MinValue ? int.MaxValue : -npc.lifeRegen;
        float amplifiedRaw = MathF.Round(baseNegRegen * dotMult);
        int amplifiedNegRegen = !float.IsFinite(amplifiedRaw)
            ? int.MaxValue
            : Math.Max(baseNegRegen, (int)MathF.Min(amplifiedRaw, int.MaxValue));
        npc.lifeRegen = -amplifiedNegRegen;

        if (damage > 0)
        {
            float dmgRaw = MathF.Round(damage * dotMult);
            damage = !float.IsFinite(dmgRaw)
                ? int.MaxValue
                : Math.Max(1, (int)MathF.Min(dmgRaw, int.MaxValue));
        }

        accumulatedDot += amplifiedNegRegen / 120f;
    }

    internal static int ComputeCrucibleBurstDamage(
        NPC anchor,
        float accumulatedDot,
        int otherDebuffs,
        NaughtBalanceProfile profile,
        int maxCap,
        int floorPerDebuff
    )
    {
        int dotBurst = (int)MathF.Round(accumulatedDot * profile.CruciblePopRatio);
        int floorBurst = Math.Min(otherDebuffs, 4) * floorPerDebuff;
        int rawBurst = Math.Max(dotBurst, floorBurst);
        if (rawBurst <= 0)
            return 0;

        int finalBurst = Math.Min(rawBurst, maxCap);
        if (CrimsonKnotTargeting.IsBossTarget(anchor) && anchor.type != NPCID.TargetDummy)
        {
            int bossHpCap = Math.Max(1, (int)(anchor.lifeMax * profile.CrucibleBossHpCapRatio));
            finalBurst = Math.Min(finalBurst, bossHpCap);
        }
        return finalBurst;
    }

    internal static NPC? FindCrucibleHitTarget(
        NPC anchor,
        Vector2 casterCenter,
        Vector2 screenPos,
        bool isServer
    ) =>
        isServer
            ? CrimsonKnotTargeting.FindClosestDamageableSegment(anchor, casterCenter)
            : CrimsonKnotTargeting.FindBestDamageableSegment(anchor, screenPos);

    internal static void ClassifyExFollowUpSource(
        Projectile? projectile,
        Item? item,
        out bool isMinionOrSentry,
        out bool isNaughtHit
    )
    {
        isMinionOrSentry =
            projectile != null
            && (
                projectile.minion
                || projectile.sentry
                || ProjectileID.Sets.MinionShot[projectile.type]
                || ProjectileID.Sets.SentryShot[projectile.type]
            );
        isNaughtHit =
            (projectile != null && WeepCompatibility.IsNaughtDamageClass(projectile.DamageType))
            || (item != null && WeepCompatibility.IsNaughtDamageClass(item.DamageType));
    }

    internal static bool CanShareExFollowUpWithPlayer(
        Player candidate,
        Player attacker,
        bool isMinionOrSentry,
        bool isNaughtHit,
        out bool isSamePlayer
    )
    {
        isSamePlayer = candidate.whoAmI == attacker.whoAmI;
        if (candidate.dead || candidate.ghost)
            return false;

        if (isSamePlayer)
            return isMinionOrSentry || isNaughtHit;

        return !(
            candidate.hostile
            && attacker.hostile
            && (candidate.team == 0 || candidate.team != attacker.team)
        );
    }

    internal static int ComputeMarionetteSharedDamage(
        int cloneCount,
        int damageDone,
        bool isTrueUltimateStrike,
        NaughtBalanceProfile profile
    )
    {
        int effectiveClones = Math.Min(cloneCount, WeepBalance.MaxMarionetteClones);
        float shareRatio = Math.Min(
            profile.MarionetteShareCap,
            profile.MarionetteSharePerClone * effectiveClones
        );
        if (isTrueUltimateStrike)
            shareRatio *= profile.MarionetteUltShareScale;

        return (int)MathF.Round(damageDone * shareRatio);
    }

    internal static void ApplyMarionetteKnockbackDampen(NPC target)
    {
        if (
            !CrimsonKnotTargeting.IsBossTarget(target)
            && target.type != NPCID.TargetDummy
            && target.knockBackResist > 0f
        )
            target.velocity.X *= 0.65f;
    }

    internal static int EvaluateRedOniMilestones(
        Dictionary<uint, byte> redOniBySession,
        ref float highestObservedHpRatio,
        float currentRatio,
        bool canAward,
        uint networkSession,
        float[] thresholds
    )
    {
        if (currentRatio > highestObservedHpRatio)
            highestObservedHpRatio = currentRatio;

        redOniBySession.TryGetValue(networkSession, out byte mask);
        int newlyCrossed = 0;
        for (int i = 0; i < thresholds.Length; i++)
        {
            byte bit = (byte)(1 << i);
            float threshold = thresholds[i];
            if (
                (mask & bit) == 0
                && highestObservedHpRatio > threshold
                && currentRatio <= threshold
            )
            {
                mask |= bit;
                if (canAward)
                    newlyCrossed++;
            }
        }

        redOniBySession[networkSession] = mask;
        return newlyCrossed;
    }
}
