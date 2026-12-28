using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    private static uint eventId;
    private static uint lastCue;

    internal static void Clear()
    {
        eventId = 0;
        lastCue = 0;
    }

    internal static void WriteImpactTarget(
        BinaryWriter writer,
        ushort target,
        uint generation,
        Vector2 size
    )
    {
        writer.Write(target);
        writer.Write(generation);
        writer.WriteVector(size);
    }

    internal static void ReadImpactTarget(
        BinaryReader reader,
        out ushort target,
        out uint generation,
        out Vector2 size
    )
    {
        target = reader.ReadUInt16();
        generation = reader.ReadUInt32();
        size = reader.ReadFiniteVector();
    }

    private static void SendCue(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        uint cast,
        byte variant,
        int value,
        WeepCueTarget target
    )
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        caster.EnsureSession();
        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.PresentationCue);
        caster.WritePlayerRef(packet);
        packet.Write(cast);
        packet.Write(++eventId);
        packet.Write(WeepNet.Tick);
        packet.Write((byte)cue);
        packet.WriteVector(position);
        WriteImpactTarget(packet, target.WireNpcSlot, target.Generation, target.ImpactSize);
        packet.Write(variant);
        packet.Write(value);
        int toClient = cue == WeepCueId.RedOniMilestone ? caster.Player.whoAmI : -1;
        packet.Send(toClient);
    }

    internal static void Receive(BinaryReader reader)
    {
        NaughtPlayer? caster = WeepNet.ReadPlayer(reader, out uint session);
        uint cast = reader.ReadUInt32();
        uint id = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        var cueId = (WeepCueId)reader.ReadByte();
        Vector2 position = reader.ReadFiniteVector();
        ReadImpactTarget(
            reader,
            out ushort target,
            out uint targetGeneration,
            out Vector2 impactSize
        );
        byte variant = reader.ReadByte();
        int value = reader.ReadInt32();

        if (
            !WeepNet.Complete(reader)
            || Main.dedServ
            || caster == null
            || !caster.MatchesActiveSession(session)
            || !WeepNet.Newer(id, lastCue)
            || !Enum.IsDefined(cueId)
        )
            return;

        lastCue = id;
        DomainNet.Select();
        if (Main.LocalPlayer is not { active: true } listener)
            return;

        int slot = caster.Player.whoAmI;
        Vector2 audience = IsUltimateCue(cueId)
            ? DomainNet.GetAudienceOrigin(slot, position)
            : position;
        bool bypassProximity =
            cueId == WeepCueId.RedOniMilestone && caster.Player.whoAmI == Main.myPlayer;
        if (!bypassProximity && !DomainNet.IsNearby(listener.Center, audience))
            return;

        DispatchReceivedCue(
            cueId,
            caster,
            listener,
            slot,
            cast,
            variant,
            value,
            position,
            target,
            targetGeneration,
            impactSize
        );
    }

    private static bool IsUltimateCue(WeepCueId cueId) =>
        cueId
            is (>= WeepCueId.UltCast and <= WeepCueId.CloneSyncRupture)
                or WeepCueId.UltKatanaVariant
                or WeepCueId.UltRainblade3Audio;

    private static void DispatchReceivedCue(
        WeepCueId cueId,
        NaughtPlayer caster,
        Player listener,
        int slot,
        uint cast,
        byte variant,
        int value,
        Vector2 position,
        ushort target,
        uint targetGeneration,
        Vector2 impactSize
    )
    {
        switch (cueId)
        {
            case WeepCueId.RedOniMilestone:
                if (caster.Player.whoAmI == Main.myPlayer && value > 0)
                {
                    NPC? boss = ResolveValidatedCueTarget(target, targetGeneration);
                    CrimsonKnotGlobalNpc.TriggerMilestoneFeedback(caster.Player, boss, value);
                }
                break;
            case WeepCueId.KnotTransferBeam:
                if (ResolveValidatedCueTarget(target, targetGeneration) != null)
                    CrimsonKnotTransferBeam.SpawnBeam(
                        listener.GetSource_FromThis(),
                        position,
                        target
                    );
                break;
            case WeepCueId.PassiveDreamTick:
                PlayCue(cueId, position, variant);
                NaughtPlayer.SpawnPassiveDreamSparks(slot, position);
                break;
            case WeepCueId.WitheredRiverApply:
                NaughtPlayer.PresentWitheredRiverApplyClient(
                    slot,
                    position,
                    variant != 0,
                    target,
                    targetGeneration
                );
                break;
            case WeepCueId.RedOniOpener:
                NaughtPlayer.PlayRedOniOpenerSoundClient(position);
                break;
            case WeepCueId.OctoboltCycleReward:
                NaughtPlayer.PlayOctoboltCycleRewardSoundClient(position);
                break;
            case WeepCueId.VoidFissureStrike:
                Content.Projectiles.Charms.VoidFissure.PresentStrikeSparksClient(position);
                break;
            case WeepCueId.CrucibleDetonation:
                CrimsonKnotGlobalNpc.PresentCrucibleDetonationClient(position, impactSize, value);
                break;
            case WeepCueId.MarionetteSharedHitSpark:
                CrimsonKnotGlobalNpc.PresentMarionetteSharedHitSparksClient(position);
                break;
            case WeepCueId.DashHit:
                PlayCue(cueId, position, variant);
                NaughtDash.PresentDashImpactClient(position);
                break;
            case WeepCueId.FleetingStepTrigger:
                PlayCue(cueId, position, variant);
                NaughtDash.PresentFleetingStepBurstClient(position);
                break;
            case WeepCueId.SlashHit:
                PlayCue(cueId, position, variant);
                NaughtHeldSwing.PresentSureHitClient(slot, position);
                break;
            default:
                DispatchDefaultCue(
                    cueId,
                    slot,
                    cast,
                    variant,
                    value,
                    position,
                    target,
                    targetGeneration,
                    impactSize
                );
                break;
        }
    }

    private static NPC? ResolveValidatedCueTarget(ushort target, uint targetGeneration) =>
        target < Main.maxNPCs
        && Main.npc[target].active
        && targetGeneration != 0
        && Main.npc[target].GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == targetGeneration
            ? Main.npc[target]
            : null;

    private static void DispatchDefaultCue(
        WeepCueId cueId,
        int slot,
        uint cast,
        byte variant,
        int value,
        Vector2 position,
        ushort target,
        uint targetGeneration,
        Vector2 impactSize
    )
    {
        PlayCue(cueId, position, variant);
        if (
            cueId
                is WeepCueId.UltPreemptiveHit
                    or WeepCueId.UltRainblade
                    or WeepCueId.UltResurge
                    or WeepCueId.UltSnap
            && CasterProjectile.Find<SlashedDreamUltimate>(slot) is { } ultimate
            && (ultimate.CastId == cast || ultimate.CastId == 0)
        )
            ultimate.PresentImpact(
                (byte)cueId,
                variant,
                position,
                target,
                targetGeneration,
                impactSize,
                value
            );
    }
}
