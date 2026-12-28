using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc
{
    public static float GetAbyssGripVulnerability(NPC npc)
    {
        if (!HasAbyssGripDebuff(npc))
            return 0f;

        int debuffCount = CrimsonKnotTargeting.CountUniqueDebuffs(npc);
        if (debuffCount <= 0)
            return 0f;

        NaughtPlayer.GetAbyssGripScaling(out float perDebuff, out int maxDebuffs);
        return Math.Min(debuffCount, maxDebuffs) * perDebuff;
    }

    public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
    {
        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
        if (
            anchor != null
            && anchor.active
            && anchor.lifeMax > 5
            && CrimsonKnotTargeting.IsBossTarget(anchor)
            && !CrimsonKnotTargeting.IsVanillaEoWSegment(anchor)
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

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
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

        NPC? anchor = CrimsonKnotTargeting.ResolveKnotAnchor(npc);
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

    public static int CountUniqueDebuffs(NPC target, int excludeBuffType = -1) =>
        CrimsonKnotTargeting.CountUniqueDebuffs(target, excludeBuffType);
}
