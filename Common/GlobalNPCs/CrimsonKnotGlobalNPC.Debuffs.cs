using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs;

public partial class CrimsonKnotGlobalNpc : GlobalNPC
{
    internal static bool IsDebuffTarget(NPC npc)
    {
        return npc is { active: true, life: > 0 }
            && (uint)npc.whoAmI < Main.maxNPCs
            && ReferenceEquals(Main.npc[npc.whoAmI], npc)
            && (
                npc.type == NPCID.TargetDummy
                || (!npc.friendly && !npc.isLikeATownNPC && !npc.CountsAsACritter)
            );
    }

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
        NPC anchor = ResolveKnotAnchor(target) ?? target;
        bool hasAnchor = anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData);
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
        DebuffRecipientFact[] candidates = hasAnchor
            ? GetRecipients(data, target, anchor, debuffType, now)
            : Array.Empty<DebuffRecipientFact>();
        DebuffRewardDecision decision = DebuffRewardPolicy.Decide(fact, candidates);
        if (before == 0 || (decision.Accepted && decision.NewOwner == inflictor.whoAmI))
            targetData.debuffOwners[debuffType] = (data, data.DebuffSession);
        if (!decision.Accepted)
            return false;
        foreach (int id in decision.Receivers)
        {
            NaughtPlayer receiver = Main.player[id].GetModPlayer<NaughtPlayer>();
            if (receiver.TryAwardDebuffDream(data, debuffType, now))
                WeepNet.SendDebuff(receiver, anchor, debuffType, 1);
        }
        data.MirageWeftDebuffReadyAt = decision.MirageReadyAt;
        data.LastRewardedThunderBarrage = decision.LastThunderBarrage;
        anchorData.SetContributor(data);
        anchorData.AddCrimsonKnotOnAnchor(anchor, decision.KnotDelta, inflictor.whoAmI);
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

    private static DebuffRecipientFact[] GetRecipients(
        NaughtPlayer source,
        NPC target,
        NPC anchor,
        int debuffType,
        ulong now
    )
    {
        var candidates = new List<DebuffRecipientFact>(Main.maxPlayers);
        const float rangeSquared = 1800f * 1800f;
        for (int i = 0; i < Main.maxPlayers; i++)
        {
            Player receiver = Main.player[i];
            if (receiver is not { active: true, dead: false, ghost: false })
                continue;
            NaughtPlayer recipient = receiver.GetModPlayer<NaughtPlayer>();
            candidates.Add(
                new DebuffRecipientFact(
                    i,
                    recipient.IsNaughtActive
                        && recipient.CanAwardDebuffDream(source, debuffType, now),
                    receiver.hostile,
                    receiver.team,
                    Vector2.DistanceSquared(receiver.Center, target.Center) <= rangeSquared
                        || Vector2.DistanceSquared(receiver.Center, anchor.Center) <= rangeSquared
                )
            );
        }
        return candidates.ToArray();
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
            && IsDebuffTarget(target)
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
