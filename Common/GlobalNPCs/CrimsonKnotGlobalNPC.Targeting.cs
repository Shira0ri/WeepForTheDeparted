using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    public static IReadOnlyList<NPC> FindTopHpEnemies(
        Vector2 searchOrigin,
        int count,
        float maxDistance = 1800f,
        int excludeWhoAmI = -1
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
            excludeAnchorWhoAmI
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
        int excludeAnchorWhoAmI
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

            bool isMaxed =
                anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
                && knotData.CrimsonKnotStacks >= MaxKnotStacks;
            int priority = isBoss ? 2 : 0;
            if (!isBoss && !isDummy)
                priority = 1;
            candidates.Add((anchor, isMaxed, priority, Math.Max(other.life, anchor.life)));
        }

        return candidates;
    }
}
