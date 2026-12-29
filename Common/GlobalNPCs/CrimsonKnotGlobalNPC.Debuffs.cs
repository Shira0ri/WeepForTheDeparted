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
            !CanProcessDebuffReward(
                inflictor,
                target,
                debuffType,
                before,
                after,
                out var targetData
            )
        )
            return false;
        NaughtPlayer data = inflictor.GetModPlayer<NaughtPlayer>();
        ulong now = applicationTick ?? CrimsonKnotSystem.DebuffTick;
        int previousOwner = GetCurrentOwner(targetData, debuffType);
        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            return false;
        var fact = new DebuffApplicationFact(
            true,
            inflictor.whoAmI,
            before,
            after,
            previousOwner,
            source,
            barrageId,
            now,
            data.MirageWeftDebuffReadyAt,
            data.LastRewardedThunderBarrage,
            NaughtPlayer.SelfDebuffCooldownTicks,
            Main.netMode == NetmodeID.Server
        );
        Span<DebuffRecipientFact> candidateBuffer = stackalloc DebuffRecipientFact[Main.maxPlayers];
        int candidateCount = FillRecipients(data, target, anchor, debuffType, now, candidateBuffer);
        Span<int> receiverBuffer = stackalloc int[candidateCount];
        DebuffRewardDecision decision = DebuffRewardPolicy.Decide(
            fact,
            candidateBuffer[..candidateCount],
            receiverBuffer,
            out int receiverCount
        );
        if (before == 0 || (decision.Accepted && decision.NewOwner == inflictor.whoAmI))
            targetData.debuffOwners[debuffType] = (data, data.DebuffSession);
        if (!decision.Accepted)
            return false;
        for (int i = 0; i < receiverCount; i++)
        {
            NaughtPlayer receiver = Main.player[receiverBuffer[i]].GetModPlayer<NaughtPlayer>();
            if (receiver.TryAwardDebuffDream(data, debuffType, now))
                WeepNet.SendDebuff(receiver, anchor, debuffType, 1);
        }
        data.MirageWeftDebuffReadyAt = decision.MirageReadyAt;
        data.LastRewardedThunderBarrage = decision.LastThunderBarrage;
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

    private static int FillRecipients(
        NaughtPlayer source,
        NPC target,
        NPC anchor,
        int debuffType,
        ulong now,
        Span<DebuffRecipientFact> destination
    )
    {
        int count = 0;
        const float rangeSquared = 1800f * 1800f;
        int limit = Math.Min(Main.maxPlayers, destination.Length);
        for (int i = 0; i < limit; i++)
        {
            Player receiver = Main.player[i];
            if (receiver is not { active: true, dead: false, ghost: false })
                continue;
            NaughtPlayer recipient = receiver.GetModPlayer<NaughtPlayer>();
            destination[count++] = new DebuffRecipientFact(
                i,
                recipient.IsNaughtActive && recipient.CanAwardDebuffDream(source, debuffType, now),
                receiver.hostile,
                receiver.team,
                Vector2.DistanceSquared(receiver.Center, target.Center) <= rangeSquared
                    || Vector2.DistanceSquared(receiver.Center, anchor.Center) <= rangeSquared
            );
        }
        return count;
    }

    private static bool CanProcessDebuffReward(
        Player inflictor,
        NPC target,
        int debuffType,
        int before,
        int after,
        out CrimsonKnotGlobalNpc targetData
    )
    {
        targetData = null!;
        return Main.netMode != NetmodeID.MultiplayerClient
            && CrimsonKnotTargeting.IsDebuffTarget(target)
            && inflictor is { active: true, dead: false, ghost: false }
            && (uint)inflictor.whoAmI < Main.maxPlayers
            && ReferenceEquals(Main.player[inflictor.whoAmI], inflictor)
            && debuffType > 0
            && debuffType < Main.debuff.Length
            && Main.debuff[debuffType]
            && before >= 0
            && after > before
            && target.TryGetGlobalNPC(out targetData);
    }
}
