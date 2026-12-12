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

        NaughtPlayer inflictorData = inflictor.GetModPlayer<NaughtPlayer>();
        if (before == 0)
            targetData.debuffOwners[debuffType] = (inflictorData, inflictorData.DebuffSession);

        bool isCompetingShortRefresh = IsCompetingShortRefresh(
            targetData,
            debuffType,
            inflictorData,
            before,
            after
        );
        ulong now = applicationTick ?? CrimsonKnotSystem.DebuffTick;
        if (IsSourceRewardCapped(inflictorData, source, barrageId, now))
            return false;

        NPC anchor = ResolveKnotAnchor(target) ?? target;
        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            return false;

        bool awarded = TryAwardDebuffReceivers(
            inflictor,
            inflictorData,
            target,
            anchor,
            debuffType,
            source != DebuffRewardSource.Normal,
            isCompetingShortRefresh,
            now
        );
        if (!awarded)
            return false;

        if (!isCompetingShortRefresh)
            targetData.debuffOwners[debuffType] = (inflictorData, inflictorData.DebuffSession);
        if (source == DebuffRewardSource.MirageWeft)
            inflictorData.MirageWeftDebuffReadyAt =
                now + (uint)NaughtPlayer.SelfDebuffCooldownTicks;
        else if (source == DebuffRewardSource.ThunderCore)
            inflictorData.LastRewardedThunderBarrage = barrageId;

        anchorData.SetContributor(inflictorData);
        anchorData.AddCrimsonKnot(1, target.Center, inflictorData.Player.whoAmI);
        anchor.netUpdate = Main.netMode == NetmodeID.Server || anchor.netUpdate;
        return true;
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
            && debuffType != ModContent.BuffType<NihilityDomainDebuff>()
            && before >= 0
            && after > before
            && target.TryGetGlobalNPC(out targetData);
    }

    private static bool IsCompetingShortRefresh(
        CrimsonKnotGlobalNpc targetData,
        int debuffType,
        NaughtPlayer inflictorData,
        int before,
        int after
    ) =>
        targetData.debuffOwners.TryGetValue(debuffType, out var previous)
        && previous.Source != inflictorData
        && previous.Session == previous.Source.DebuffSession
        && previous.Source.Player.active
        && (uint)previous.Source.Player.whoAmI < Main.maxPlayers
        && ReferenceEquals(Main.player[previous.Source.Player.whoAmI], previous.Source.Player)
        && after - before <= 60;

    private static bool IsSourceRewardCapped(
        NaughtPlayer inflictorData,
        DebuffRewardSource source,
        int barrageId,
        ulong now
    ) =>
        (source == DebuffRewardSource.MirageWeft && now < inflictorData.MirageWeftDebuffReadyAt)
        || (
            source == DebuffRewardSource.ThunderCore
            && barrageId <= inflictorData.LastRewardedThunderBarrage
        );

    private static bool TryAwardDebuffReceivers(
        Player inflictor,
        NaughtPlayer inflictorData,
        NPC target,
        NPC anchor,
        int debuffType,
        bool charmCapped,
        bool isCompetingShortRefresh,
        ulong now
    )
    {
        bool awarded = false;
        if (charmCapped)
            awarded = TryRewardReceiver(
                inflictor,
                inflictorData,
                target,
                anchor,
                debuffType,
                isCompetingShortRefresh,
                now
            );

        for (int i = 0; i < Main.maxPlayers && (!charmCapped || !awarded); i++)
        {
            if (charmCapped && i == inflictor.whoAmI)
                continue;
            awarded |= TryRewardReceiver(
                Main.player[i],
                inflictorData,
                target,
                anchor,
                debuffType,
                isCompetingShortRefresh,
                now
            );
        }

        return awarded;
    }

    private static bool TryRewardReceiver(
        Player receiver,
        NaughtPlayer source,
        NPC target,
        NPC anchor,
        int debuffType,
        bool isCompetingShortRefresh,
        ulong applicationTick
    )
    {
        if (receiver is not { active: true, dead: false, ghost: false })
            return false;

        Player inflictor = source.Player;
        if (isCompetingShortRefresh && receiver != inflictor)
            return false;
        if (
            receiver != inflictor
            && receiver.hostile
            && inflictor.hostile
            && (receiver.team == 0 || receiver.team != inflictor.team)
        )
            return false;

        const float rangeSquared = 1800f * 1800f;
        if (
            Vector2.DistanceSquared(receiver.Center, target.Center) > rangeSquared
            && Vector2.DistanceSquared(receiver.Center, anchor.Center) > rangeSquared
        )
            return false;

        NaughtPlayer recipient = receiver.GetModPlayer<NaughtPlayer>();
        if (
            !recipient.IsNaughtActive
            || !recipient.TryAwardDebuffDream(source, debuffType, applicationTick)
        )
            return false;

        WeepNet.SendDebuff(recipient, anchor, debuffType, 1);
        return true;
    }
}
