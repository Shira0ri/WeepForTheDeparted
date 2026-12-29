using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotTargeting
{
    private static readonly HashSet<int> uniqueDebuffScratch = new();

    internal static void ResetScratch() => uniqueDebuffScratch.Clear();

    internal static NPC? ResolveKnotAnchor(NPC? npc)
    {
        if (npc == null || !npc.active)
            return null;

        if (
            npc.realLife >= 0
            && npc.realLife < Main.maxNPCs
            && Main.npc[npc.realLife] is { active: true } anchor
        )
            return anchor;

        return npc;
    }

    internal static bool IsVanillaEoWSegment(NPC npc)
    {
        return npc != null
            && npc.realLife < 0
            && (
                npc.type == NPCID.EaterofWorldsHead
                || npc.type == NPCID.EaterofWorldsBody
                || npc.type == NPCID.EaterofWorldsTail
            );
    }

    internal static bool IsBossTarget(NPC npc)
    {
        if (npc == null || !npc.active)
            return false;

        if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || IsVanillaEoWSegment(npc))
            return true;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs)
        {
            NPC anchor = Main.npc[npc.realLife];
            if (anchor.active && (anchor.boss || NPCID.Sets.ShouldBeCountedAsBoss[anchor.type]))
                return true;
        }

        return false;
    }

    internal static bool IsKnotBoss(NPC npc) =>
        npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0;

    internal static bool IsDebuffTarget([NotNullWhen(true)] NPC? npc)
    {
        return npc is { active: true, life: > 0 }
            && (uint)npc.whoAmI < Main.maxNPCs
            && ReferenceEquals(Main.npc[npc.whoAmI], npc)
            && (
                npc.type == NPCID.TargetDummy
                || (!npc.friendly && !npc.isLikeATownNPC && !npc.CountsAsACritter)
            );
    }

    internal static int CountUniqueDebuffs(NPC target, int excludeBuffType = -1)
    {
        if (target == null || !target.active)
            return 0;

        uniqueDebuffScratch.Clear();

        NPC? anchor = ResolveKnotAnchor(target);
        int anchorWhoAmI = anchor != null && anchor.active ? anchor.whoAmI : target.whoAmI;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (n is not { active: true })
                continue;

            if (
                n.whoAmI == target.whoAmI
                || n.whoAmI == anchorWhoAmI
                || (n.realLife >= 0 && n.realLife == anchorWhoAmI)
            )
            {
                CollectUniqueDebuffsOnNpc(n, uniqueDebuffScratch, excludeBuffType);
            }
        }

        return uniqueDebuffScratch.Count;
    }

    private static void CollectUniqueDebuffsOnNpc(
        NPC npc,
        HashSet<int> output,
        int excludeBuffType = -1
    )
    {
        if (npc == null || !npc.active)
            return;

        int buffSlots = Math.Min(npc.buffType.Length, npc.buffTime.Length);
        for (int b = 0; b < buffSlots; b++)
        {
            int buff = npc.buffType[b];
            if (
                buff > 0
                && buff != excludeBuffType
                && buff < Main.debuff.Length
                && Main.debuff[buff]
                && npc.buffTime[b] > 0
            )
            {
                output.Add(buff);
            }
        }
    }

    private readonly record struct TopHpCandidate(
        int AnchorWhoAmI,
        bool IsMaxed,
        int Priority,
        int Life
    );

    private readonly struct TopHpCandidateComparer : IComparer<TopHpCandidate>
    {
        public int Compare(TopHpCandidate a, TopHpCandidate b)
        {
            if (a.IsMaxed != b.IsMaxed)
                return a.IsMaxed.CompareTo(b.IsMaxed);
            if (a.Priority != b.Priority)
                return b.Priority.CompareTo(a.Priority);
            return b.Life.CompareTo(a.Life);
        }
    }

    internal static int FindTopHpEnemyIds(
        Vector2 searchOrigin,
        Span<int> destination,
        float maxDistance = 1800f,
        int excludeWhoAmI = -1,
        Func<NPC, bool>? isMaxed = null
    )
    {
        if (destination.IsEmpty || maxDistance <= 0f)
            return 0;

        int excludeAnchorWhoAmI = ResolveExcludedAnchor(excludeWhoAmI);
        Span<TopHpCandidate> candidates = stackalloc TopHpCandidate[Main.maxNPCs];
        int candidateCount = CollectTopHpCandidates(
            searchOrigin,
            maxDistance * maxDistance,
            excludeWhoAmI,
            excludeAnchorWhoAmI,
            isMaxed,
            candidates
        );
        candidates[..candidateCount].Sort(default(TopHpCandidateComparer));

        Span<bool> seen = stackalloc bool[Main.maxNPCs];
        int found = 0;
        for (int i = 0; i < candidateCount && found < destination.Length; i++)
        {
            int anchorId = candidates[i].AnchorWhoAmI;
            if ((uint)anchorId < (uint)seen.Length && !seen[anchorId])
            {
                seen[anchorId] = true;
                destination[found++] = anchorId;
            }
        }

        return found;
    }

    internal static IReadOnlyList<NPC> FindTopHpEnemies(
        Vector2 searchOrigin,
        int count,
        float maxDistance = 1800f,
        int excludeWhoAmI = -1,
        Func<NPC, bool>? isMaxed = null
    )
    {
        if (count <= 0)
            return Array.Empty<NPC>();

        int limit = Math.Min(count, Main.maxNPCs);
        Span<int> ids = stackalloc int[limit];
        int found = FindTopHpEnemyIds(searchOrigin, ids, maxDistance, excludeWhoAmI, isMaxed);
        var list = new List<NPC>(found);
        for (int i = 0; i < found; i++)
            list.Add(Main.npc[ids[i]]);
        return list;
    }

    private static int ResolveExcludedAnchor(int excludeWhoAmI)
    {
        if ((uint)excludeWhoAmI >= Main.maxNPCs)
            return excludeWhoAmI;

        NPC excluded = Main.npc[excludeWhoAmI];
        return excluded.realLife >= 0 && excluded.realLife < Main.maxNPCs
            ? excluded.realLife
            : excludeWhoAmI;
    }

    private static int CollectTopHpCandidates(
        Vector2 searchOrigin,
        float maxDistanceSq,
        int excludeWhoAmI,
        int excludeAnchorWhoAmI,
        Func<NPC, bool>? isMaxed,
        Span<TopHpCandidate> destination
    )
    {
        int count = 0;
        for (int i = 0; i < Main.maxNPCs && count < destination.Length; i++)
        {
            NPC other = Main.npc[i];
            if (
                !other.active
                || other.whoAmI == excludeWhoAmI
                || other.life <= 0
                || other.friendly
                || other.isLikeATownNPC
                || other.lifeMax <= 5
            )
                continue;

            bool isDummy = other.type == NPCID.TargetDummy;
            bool isBoss = IsBossTarget(other);
            if (!other.CanBeChasedBy() && !isDummy && !isBoss)
                continue;
            if (Vector2.DistanceSquared(searchOrigin, other.Center) >= maxDistanceSq)
                continue;

            NPC? anchor = ResolveKnotAnchor(other);
            if (
                anchor == null
                || !anchor.active
                || anchor.life <= 0
                || anchor.whoAmI == excludeAnchorWhoAmI
            )
                continue;

            bool maxed = isMaxed != null && isMaxed(anchor);
            int priority = isBoss ? 2 : 0;
            if (!isBoss && !isDummy)
                priority = 1;
            destination[count++] = new TopHpCandidate(
                anchor.whoAmI,
                maxed,
                priority,
                Math.Max(other.life, anchor.life)
            );
        }

        return count;
    }

    internal static NPC? FindClosestDamageableSegment(NPC? anchor, Vector2 origin)
    {
        if (anchor == null)
            return null;

        NPC? best = null;
        float bestDistSq = float.MaxValue;
        if (anchor.active && (!anchor.dontTakeDamage || anchor.type == NPCID.TargetDummy))
        {
            best = anchor;
            bestDistSq = Vector2.DistanceSquared(anchor.Center, origin);
        }

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (
                !seg.active
                || seg.realLife != anchor.whoAmI
                || (seg.dontTakeDamage && seg.type != NPCID.TargetDummy)
            )
                continue;

            float dSq = Vector2.DistanceSquared(seg.Center, origin);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = seg;
            }
        }

        return best;
    }

    internal static NPC FindBestVisibleSegment(NPC anchor, Vector2 screenPos)
    {
        var screenRect = new Rectangle(
            (int)screenPos.X,
            (int)screenPos.Y,
            Main.screenWidth,
            Main.screenHeight
        );
        Vector2 screenCenter =
            screenPos + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        NPC? best = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC n = Main.npc[i];
            if (
                n.active
                && (n.whoAmI == anchor.whoAmI || n.realLife == anchor.whoAmI)
                && n.Hitbox.Intersects(screenRect)
            )
            {
                float dSq = Vector2.DistanceSquared(n.Center, screenCenter);
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = n;
                }
            }
        }

        return best ?? anchor;
    }

    internal static NPC? FindBestDamageableSegment(NPC? anchor, Vector2 screenPos)
    {
        if (anchor == null)
            return null;

        NPC? visible = FindBestVisibleSegment(anchor, screenPos);
        if (
            visible != null
            && visible.active
            && (!visible.dontTakeDamage || visible.type == NPCID.TargetDummy)
        )
            return visible;

        if (anchor.active && (!anchor.dontTakeDamage || anchor.type == NPCID.TargetDummy))
            return anchor;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC seg = Main.npc[i];
            if (
                seg.active
                && seg.realLife == anchor.whoAmI
                && (!seg.dontTakeDamage || seg.type == NPCID.TargetDummy)
            )
                return seg;
        }

        return null;
    }

    internal static NPC ResolveIndicatorDrawTarget(
        NPC anchor,
        Vector2 screenPos,
        Rectangle screenRect
    )
    {
        if (
            (anchor.realLife >= 0 || anchor.aiStyle == NPCAIStyleID.Worm)
            && !anchor.Hitbox.Intersects(screenRect)
        )
            return FindBestVisibleSegment(anchor, screenPos) ?? anchor;
        return anchor;
    }

    internal static bool IsAnyBossAliveInWorld()
    {
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (npc.active && npc.lifeMax > 5 && IsBossTarget(npc))
                return true;
        }

        return false;
    }

    internal static bool IsAnyBossAliveNearby(Vector2 origin, float maxDist)
    {
        float maxDistSq = maxDist * maxDist;
        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC npc = Main.npc[i];
            if (
                npc.active
                && IsBossTarget(npc)
                && Vector2.DistanceSquared(origin, npc.Center) <= maxDistSq
            )
                return true;
        }

        return false;
    }

    internal static bool IsValidCycleSlashTarget(NPC? npc)
    {
        if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.life <= 0)
            return false;

        if (npc.type == NPCID.TargetDummy)
            return true;

        if (npc.dontTakeDamage)
            return false;

        return IsBossTarget(npc) || npc.CanBeChasedBy();
    }

    internal static NPC? FindPrioritizedEnemy(
        Vector2 searchOrigin,
        float maxDistance = 1800f,
        bool ignoreMaxedKnots = false,
        bool ignoreInvulnerable = false,
        Dictionary<WeepNpcRef, int>? dashHitCounts = null,
        NPC? excludedAnchor = null,
        Func<NPC, bool>? isKnotMaxed = null
    )
    {
        NPC? target = null;
        int highestPriority = -1;
        int highestDashHits = -1;
        int highestHp = 0;

        for (int i = 0; i < Main.maxNPCs; i++)
        {
            NPC other = Main.npc[i];
            if (
                !TryGetEnemyPriority(
                    other,
                    ignoreMaxedKnots,
                    ignoreInvulnerable,
                    isKnotMaxed,
                    out NPC? knotAnchor,
                    out int priority
                )
            )
                continue;

            if (knotAnchor != null && (knotAnchor == excludedAnchor || knotAnchor.life <= 0))
                continue;

            if (Vector2.Distance(searchOrigin, other.Center) >= maxDistance)
                continue;

            int dashHits = 0;
            if (dashHitCounts is { Count: > 0 })
            {
                NPC anchorForHits = knotAnchor ?? other;
                dashHitCounts.TryGetValue(WeepNpcRef.Of(anchorForHits.whoAmI), out dashHits);
            }

            if (
                IsBetterEnemyTarget(
                    priority,
                    dashHits,
                    other.life,
                    highestPriority,
                    highestDashHits,
                    highestHp
                )
            )
            {
                highestPriority = priority;
                highestDashHits = dashHits;
                highestHp = other.life;
                target = other;
            }
        }

        return target != null ? ResolveKnotAnchor(target) : null;
    }

    private static bool TryGetEnemyPriority(
        NPC other,
        bool ignoreMaxedKnots,
        bool ignoreInvulnerable,
        Func<NPC, bool>? isKnotMaxed,
        out NPC? knotAnchor,
        out int priority
    )
    {
        knotAnchor = null;
        priority = -1;
        if (!other.active || other.friendly || other.isLikeATownNPC || other.lifeMax <= 5)
            return false;

        bool isDummy = other.type == NPCID.TargetDummy;
        bool isBoss = IsBossTarget(other);
        if (!other.CanBeChasedBy() && !isDummy && !isBoss)
            return false;

        if (ignoreInvulnerable && other.dontTakeDamage && !isDummy)
            return false;

        knotAnchor = ResolveKnotAnchor(other);
        if (
            ignoreInvulnerable
            && knotAnchor != null
            && knotAnchor.dontTakeDamage
            && knotAnchor.type != NPCID.TargetDummy
        )
            return false;

        if (
            ignoreMaxedKnots
            && knotAnchor != null
            && isKnotMaxed != null
            && isKnotMaxed(knotAnchor)
        )
            return false;

        if (isBoss)
            priority = 2;
        else if (!isDummy)
            priority = 1;
        else
            priority = 0;
        return true;
    }

    private static bool IsBetterEnemyTarget(
        int priority,
        int dashHits,
        int hp,
        int bestPriority,
        int bestDashHits,
        int bestHp
    ) =>
        priority > bestPriority
        || (
            priority == bestPriority
            && (dashHits > bestDashHits || (dashHits == bestDashHits && hp > bestHp))
        );
}
