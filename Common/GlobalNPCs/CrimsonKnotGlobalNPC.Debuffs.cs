using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    internal static bool IsDebuffTarget(NPC npc) => CrimsonKnotTargeting.IsDebuffTarget(npc);

    internal static bool NotifyDebuffApplied(
        Player inflictor,
        NPC target,
        int debuffType,
        int before,
        int after,
        DebuffRewardSource source = DebuffRewardSource.Normal,
        int barrageId = 0,
        ulong? applicationTick = null
    )
    {
        if (
            !CrimsonKnotDebuffCoordinator.CanProcessDebuffReward(
                inflictor,
                target,
                debuffType,
                before,
                after,
                Main.netMode == NetmodeID.MultiplayerClient
            ) || !target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var targetData)
        )
            return false;

        NaughtPlayer data = inflictor.GetModPlayer<NaughtPlayer>();
        ulong now = applicationTick ?? CrimsonKnotSystem.DebuffTick;
        int previousOwner = GetCurrentOwner(targetData, debuffType);
        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            return false;

        var request = new CrimsonKnotDebuffCoordinator.EvalRequest(
            inflictor,
            target,
            anchor,
            debuffType,
            before,
            after,
            previousOwner,
            source,
            barrageId,
            now,
            data.MirageWeftDebuffReadyAt,
            data.LastRewardedThunderBarrage,
            NaughtPlayer.SelfDebuffCooldownTicks,
            Main.netMode == NetmodeID.Server,
            receiver =>
            {
                NaughtPlayer recipient = receiver.GetModPlayer<NaughtPlayer>();
                return recipient.IsNaughtActive
                    && recipient.CanAwardDebuffDream(data, debuffType, now);
            }
        );
        Span<int> receiverBuffer = stackalloc int[Main.maxPlayers];
        DebuffRewardDecision decision = CrimsonKnotDebuffCoordinator.EvaluateReward(
            in request,
            receiverBuffer,
            out int receiverCount
        );
        if (before == 0 || (decision.Accepted && decision.NewOwner == inflictor.whoAmI))
            targetData.debuffOwners[debuffType] = (data, data.DebuffSession);
        data.RecordSelfDebuffApplication(debuffType, now);
        if (!decision.Accepted)
            return false;

        for (int i = 0; i < receiverCount; i++)
        {
            NaughtPlayer receiver = Main.player[receiverBuffer[i]].GetModPlayer<NaughtPlayer>();
            if (receiver.TryAwardDebuffDream(data, debuffType, now))
                WeepNet.SendDebuff(receiver, anchor, debuffType, 1);
        }
        data.ApplyDebuffRewardCounters(decision.MirageReadyAt, decision.LastThunderBarrage);
        anchorData.SetContributor(data);
        anchorData.AddCrimsonKnot(anchor, decision.KnotDelta, inflictor.whoAmI);
        anchor.netUpdate = decision.Sync || anchor.netUpdate;
        return true;
    }

    private static int GetCurrentOwner(CrimsonKnotGlobalNpc targetData, int debuffType)
    {
        if (!targetData.debuffOwners.TryGetValue(debuffType, out var previous))
            return -1;
        Player player = previous.Source.Player;
        return
            previous.Session == previous.Source.DebuffSession
            && player.active
            && (uint)player.whoAmI < Main.maxPlayers
            && ReferenceEquals(Main.player[player.whoAmI], player)
            ? player.whoAmI
            : -1;
    }

    public static float GetAbyssGripVulnerability(NPC npc)
    {
        int debuffCount = CrimsonKnotDebuffCoordinator.GetAbyssGripDebuffCount(npc);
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

        CrimsonKnotDebuffCoordinator.ApplyIncomingWitheredRiverDrPeel(
            npc,
            ref modifiers,
            HasWitheredRiverFallback
        );
    }

    private static bool HasWitheredRiverFallback(NPC npc) =>
        npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var data)
        && data.WitheredRiverFallbackTimer > 0;

    public static bool HasWitheredRiverDebuff(NPC npc) =>
        CrimsonKnotDebuffCoordinator.HasWitheredRiverDebuff(npc, HasWitheredRiverFallback);

    public static bool HasAbyssGripDebuff(NPC npc) =>
        CrimsonKnotDebuffCoordinator.HasAbyssGripDebuff(npc);

    public static int CountUniqueDebuffs(NPC target, int excludeBuffType = -1) =>
        CrimsonKnotTargeting.CountUniqueDebuffs(target, excludeBuffType);
}
