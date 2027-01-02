using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotTargeting
{
    private static readonly HashSet<int> uniqueDebuffScratch = new();

    internal static void ResetScratch() => uniqueDebuffScratch.Clear();

    internal static NPC? ResolveKnotAnchor(NPC? npc) => ChrysosTargeting.ResolveTargetAnchor(npc);

    internal static bool IsBossTarget(NPC npc) => ChrysosTargeting.IsBossTarget(npc);

    internal static bool IsKnotBoss(NPC npc) =>
        ChrysosTargeting.IsBossTarget(npc) || (npc is not null && npc.realLife >= 0);

    internal static bool IsDebuffTarget([NotNullWhen(true)] NPC? npc) =>
        ChrysosTargeting.IsEnemyTarget(npc);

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
                && !WeepVoidAfflictions.IsVoidAffliction(buff)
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
                other.whoAmI == excludeWhoAmI
                || !ChrysosTargeting.IsEnemyTarget(other)
                || Vector2.DistanceSquared(searchOrigin, other.Center) >= maxDistanceSq
            )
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
            int priority = ChrysosTargeting.GetTargetPriorityTier(anchor);
            destination[count++] = new TopHpCandidate(
                anchor.whoAmI,
                maxed,
                priority,
                Math.Max(other.life, anchor.life)
            );
        }

        return count;
    }

    internal static NPC? FindClosestDamageableSegment(NPC? anchor, Vector2 origin) =>
        ChrysosTargeting.FindClosestDamageableSegment(anchor, origin);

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

    internal static NPC? FindBestDamageableSegment(NPC? anchor, Vector2 screenPos) =>
        ChrysosTargeting.FindBestDamageableSegment(anchor, screenPos);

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
            if (npc.active && npc.life > 0 && npc.lifeMax > 5 && ChrysosTargeting.IsBossTarget(npc))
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
                && ChrysosTargeting.IsBossTarget(npc)
                && Vector2.DistanceSquared(origin, npc.Center) <= maxDistSq
            )
                return true;
        }

        return false;
    }

    internal static bool IsValidCycleSlashTarget(NPC? npc) =>
        ChrysosTargeting.IsDamageableEnemyTarget(npc);

    internal static NPC? SelectOctoboltBlastTarget(
        Vector2 searchOrigin,
        Dictionary<WeepNpcRef, int>? dashHitCounts
    )
    {
        if (dashHitCounts is { Count: > 0 })
        {
            NPC? dashed = ChrysosTargeting.SelectPrimaryTarget(
                searchOrigin,
                1800f,
                requireDamageable: true,
                tieBreaker: anchor =>
                    dashHitCounts.TryGetValue(WeepNpcRef.Of(anchor.whoAmI), out int hits)
                        ? hits
                        : 0,
                anchorFilter: anchor =>
                    dashHitCounts.TryGetValue(WeepNpcRef.Of(anchor.whoAmI), out int hits)
                    && hits > 0,
                routeToClosestDamageableSegment: true
            );
            if (dashed != null)
                return dashed;
        }

        return ChrysosTargeting.SelectBlastAnchor(searchOrigin, 1800f, requireDamageable: true);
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
        Func<NPC, int>? tieBreaker = dashHitCounts is { Count: > 0 }
            ? anchor =>
                dashHitCounts.TryGetValue(WeepNpcRef.Of(anchor.whoAmI), out int hits) ? hits : 0
            : null;
        Predicate<NPC>? anchorFilter =
            ignoreMaxedKnots && isKnotMaxed != null ? anchor => !isKnotMaxed(anchor) : null;

        return ChrysosTargeting.SelectPrimaryTarget(
            searchOrigin,
            maxDistance,
            requireDamageable: ignoreInvulnerable,
            tieBreaker: tieBreaker,
            anchorFilter: anchorFilter,
            excludeAnchorWhoAmI: excludedAnchor?.whoAmI ?? -1,
            routeToClosestDamageableSegment: ignoreInvulnerable
        );
    }

    internal static NPC? SelectRedOniRailWinner(
        IReadOnlyList<NPC> struckTargets,
        Vector2 ownerMountedCenter
    )
    {
        if (struckTargets == null || struckTargets.Count == 0)
            return null;

        NPC? bestAnchor = null;
        bool bestIsBoss = false;
        int bestLife = -1;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < struckTargets.Count; i++)
        {
            NPC? npc = struckTargets[i];
            if (!ChrysosTargeting.IsEnemyTarget(npc))
                continue;

            NPC anchor = ResolveKnotAnchor(npc) ?? npc;
            if (!ChrysosTargeting.IsEnemyTarget(anchor))
                continue;

            bool isBoss = IsBossTarget(npc) || IsBossTarget(anchor);
            int life = anchor.life;
            float distSq = Vector2.DistanceSquared(ownerMountedCenter, anchor.Center);

            if (
                bestAnchor == null
                || (isBoss != bestIsBoss && isBoss)
                || (
                    isBoss == bestIsBoss
                    && (life > bestLife || (life == bestLife && distSq < bestDistSq))
                )
            )
            {
                bestAnchor = anchor;
                bestIsBoss = isBoss;
                bestLife = life;
                bestDistSq = distSq;
            }
        }

        return bestAnchor;
    }
}
