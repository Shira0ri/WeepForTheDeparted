using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.GlobalNPCs;

internal static class CrimsonKnotTargeting
{
    private static readonly HashSet<int> uniqueDebuffScratch = new();

    internal static void ResetScratch() => uniqueDebuffScratch.Clear();

    internal static NPC? ResolveKnotAnchor(NPC? npc)
    {
        if (npc == null || !npc.active)
            return null;

        if (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active)
            return Main.npc[npc.realLife];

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
            if (!n.active)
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

    internal static IReadOnlyList<NPC> FindTopHpEnemies(
        Vector2 searchOrigin,
        int count,
        float maxDistance = 1800f,
        int excludeWhoAmI = -1,
        Func<NPC, bool>? isMaxed = null
    )
    {
        var list = new List<NPC>();
        if (count <= 0)
            return list;

        int excludeAnchorWhoAmI = ResolveExcludedAnchor(excludeWhoAmI);
        var candidates = CollectTopHpCandidates(
            searchOrigin,
            maxDistance,
            excludeWhoAmI,
            excludeAnchorWhoAmI,
            isMaxed
        );

        candidates.Sort(
            static (a, b) =>
            {
                if (a.IsMaxed != b.IsMaxed)
                    return a.IsMaxed.CompareTo(b.IsMaxed);
                if (a.Priority != b.Priority)
                    return b.Priority.CompareTo(a.Priority);
                return b.Life.CompareTo(a.Life);
            }
        );

        for (int i = 0; i < candidates.Count && list.Count < count; i++)
        {
            NPC anchor = candidates[i].Anchor;
            if (!list.Contains(anchor))
                list.Add(anchor);
        }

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

    private static List<(NPC Anchor, bool IsMaxed, int Priority, int Life)> CollectTopHpCandidates(
        Vector2 searchOrigin,
        float maxDistance,
        int excludeWhoAmI,
        int excludeAnchorWhoAmI,
        Func<NPC, bool>? isMaxed
    )
    {
        var candidates = new List<(NPC Anchor, bool IsMaxed, int Priority, int Life)>();
        for (int i = 0; i < Main.maxNPCs; i++)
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
            if (Vector2.Distance(searchOrigin, other.Center) >= maxDistance)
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
            candidates.Add((anchor, maxed, priority, Math.Max(other.life, anchor.life)));
        }

        return candidates;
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
}
