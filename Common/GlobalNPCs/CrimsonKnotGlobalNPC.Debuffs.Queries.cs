using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc
{
    /// <summary>
    /// Registered with ChrysosCombatModifierSystem so Grip of the Abyss participates in the shared 35% Vulnerability cap.
    /// </summary>
    public static float GetAbyssGripVulnerability(NPC npc)
    {
        if (!HasAbyssGripDebuff(npc))
            return 0f;

        int debuffCount = CountUniqueDebuffs(npc);
        if (debuffCount <= 0)
            return 0f;

        NaughtPlayer.GetAbyssGripScaling(out float perDebuff, out int maxDebuffs);
        return Math.Min(debuffCount, maxDebuffs) * perDebuff;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        // Record pre-hit peak HP ratio on the resolved boss anchor so tick-0 one-shots still capture 100% HP
        NPC? anchor = ResolveKnotAnchor(npc);
        if (
            anchor != null
            && anchor.active
            && anchor.lifeMax > 5
            && IsBossTarget(anchor)
            && !IsVanillaEoWSegment(anchor)
            && anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
        )
        {
            float preHitRatio = MathHelper.Clamp(anchor.life / (float)anchor.lifeMax, 0f, 1f);
            if (preHitRatio > anchorData.HighestObservedHpRatio)
                anchorData.HighestObservedHpRatio = preHitRatio;
        }

        if (HasWitheredRiverDebuff(npc))
        {
            WeepCompatibility.ApplyProportionalDrBypass(
                attacker: null,
                npc,
                ref modifiers,
                WeepBalance.Active.WitheredRiverDrPeel
            );
        }
    }

    private static bool HasAnchorOrSelfDebuff(NPC npc, int debuffType)
    {
        if (npc == null || !npc.active)
            return false;

        if (npc.HasBuff(debuffType))
            return true;

        NPC? anchor = ResolveKnotAnchor(npc);
        return anchor != null
            && anchor.active
            && anchor.whoAmI != npc.whoAmI
            && anchor.HasBuff(debuffType);
    }

    public static bool HasWitheredRiverDebuff(NPC npc)
    {
        if (npc == null || !npc.active)
            return false;

        if (npc.HasBuff(ModContent.BuffType<WitheredRiverDebuff>()))
            return true;

        if (
            npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var selfData)
            && selfData.WitheredRiverFallbackTimer > 0
        )
            return true;

        NPC? anchor = ResolveKnotAnchor(npc);
        if (anchor != null && anchor.active && anchor.whoAmI != npc.whoAmI)
        {
            if (anchor.HasBuff(ModContent.BuffType<WitheredRiverDebuff>()))
                return true;

            if (
                anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData)
                && anchorData.WitheredRiverFallbackTimer > 0
            )
                return true;
        }

        return false;
    }

    public static bool HasAbyssGripDebuff(NPC npc) =>
        HasAnchorOrSelfDebuff(npc, ModContent.BuffType<AbyssGripDebuff>());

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

    public static int CountUniqueDebuffs(NPC target, int excludeBuffType = -1)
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
}
