using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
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

    internal static void SendCue(
        NaughtPlayer caster,
        WeepCueId cue,
        Vector2 position,
        uint cast = 0,
        byte variant = 0,
        int value = 0,
        ushort target = ushort.MaxValue,
        uint targetGeneration = 0,
        Vector2 impactSize = default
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
        WriteImpactTarget(packet, target, targetGeneration, impactSize);
        packet.Write(variant);
        packet.Write(value);
        int toClient = cue == WeepCueId.RedOniMilestone ? caster.Player.whoAmI : -1;
        packet.Send(toClient);
    }

    internal static void ReceiveCue(BinaryReader reader)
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
        Select();
        if (Main.LocalPlayer is not { active: true } listener)
            return;

        int slot = caster.Player.whoAmI;
        Vector2 audience = IsUltimateCue(cueId)
            ? fields[slot]?.AudienceOrigin(slot) ?? position
            : position;
        bool bypassProximity =
            cueId == WeepCueId.RedOniMilestone && caster.Player.whoAmI == Main.myPlayer;
        if (!bypassProximity && !IsNearby(listener.Center, audience))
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
                    GlobalNPCs.CrimsonKnotGlobalNpc.TriggerMilestoneFeedback(
                        caster.Player,
                        boss,
                        value
                    );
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
                WeepCueRouter.PlayCue(cueId, position, variant);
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
                GlobalNPCs.CrimsonKnotGlobalNpc.PresentCrucibleDetonationClient(
                    position,
                    impactSize,
                    value
                );
                break;
            case WeepCueId.MarionetteSharedHitSpark:
                GlobalNPCs.CrimsonKnotGlobalNpc.PresentMarionetteSharedHitSparksClient(position);
                break;
            case WeepCueId.DashHit:
                WeepCueRouter.PlayCue(cueId, position, variant);
                NaughtDash.PresentDashImpactClient(position);
                break;
            case WeepCueId.FleetingStepTrigger:
                WeepCueRouter.PlayCue(cueId, position, variant);
                NaughtDash.PresentFleetingStepBurstClient(position);
                break;
            case WeepCueId.SlashHit:
                WeepCueRouter.PlayCue(cueId, position, variant);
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
        && Main.npc[target].GetGlobalNPC<GlobalNPCs.CrimsonKnotGlobalNpc>().SpawnGeneration
            == targetGeneration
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
        WeepCueRouter.PlayCue(cueId, position, variant);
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

    internal static void Send(int slot, int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server || fields[slot] is not { } field)
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.DomainState);
        WriteState(packet, slot, field, ++field.Revision, WeepNet.Tick);
        packet.Send(toWho);
    }

    internal static void WriteState(
        BinaryWriter writer,
        int slot,
        Field field,
        uint revision,
        uint tick
    )
    {
        writer.Write((byte)slot);
        writer.Write(field.Session);
        writer.Write(revision);
        writer.Write(tick);
        writer.Write((byte)(field.Phase | (field.IsPartial ? 128 : 0)));
        writer.Write(field.Start);
        writer.Write(field.PhaseDuration);
        writer.WriteVector(field.Origin);
        writer.WriteVector(field.CloseCenter);
        writer.Write(field.StartRadius);
        writer.Write(field.Wave);
        writer.Write(field.WaveStart);
        writer.Write(field.WaveDuration);
        writer.WriteVector(field.WaveOrigin);
        writer.Write(field.WaveStartRadius);
        writer.Write(field.WaterlineWorldY);
    }

    internal static void Receive(BinaryReader reader)
    {
        byte slot = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            revision = reader.ReadUInt32(),
            tick = reader.ReadUInt32();
        byte rawPhase = reader.ReadByte();
        Field field = new()
        {
            Session = session,
            Revision = revision,
            IsPartial = (rawPhase & 128) != 0,
            Phase = (byte)(rawPhase & 127),
            Start = LocalStart(reader.ReadUInt32(), tick),
            PhaseDuration = reader.ReadUInt16(),
            Origin = reader.ReadFiniteVector(),
            CloseCenter = reader.ReadFiniteVector(),
            StartRadius = reader.ReadSingle(),
            Wave = reader.ReadByte(),
            WaveStart = LocalStart(reader.ReadUInt32(), tick),
            WaveDuration = reader.ReadUInt16(),
            WaveOrigin = reader.ReadFiniteVector(),
            WaveStartRadius = reader.ReadSingle(),
            WaterlineWorldY = reader.ReadSingle(),
        };

        if (
            !WeepNet.Complete(reader)
            || slot >= Main.maxPlayers
            || session == 0
            || field.Phase > 3
            || field.Wave > 3
            || !ValidDurations(field)
            || !ValidRadius(field.StartRadius)
            || !ValidRadius(field.WaveStartRadius)
            || !float.IsFinite(field.WaterlineWorldY)
        )
            return;

        Field previous = fields[slot];
        if (
            previous != null
            && (
                previous.Session == session
                    ? !WeepNet.Newer(revision, previous.Revision)
                    : !WeepNet.Newer(session, previous.Session)
            )
        )
            return;

        fields[slot] = field;
    }

    private static bool ValidDurations(Field field) =>
        ValidDuration(
            field.PhaseDuration,
            field.Phase,
            BaseOpenDurationTicks,
            field.Wave == 3 && field.PhaseDuration == field.WaveDuration
                ? BaseUltWaveCloseDurationTicks
                : BaseCloseDurationTicks
        )
        && ValidDuration(
            field.WaveDuration,
            field.Wave,
            BaseUltWaveOpenDurationTicks,
            BaseUltWaveCloseDurationTicks
        );

    private static bool ValidDuration(
        ushort duration,
        byte phase,
        ushort openMax,
        ushort closeMax
    ) =>
        phase switch
        {
            1 => duration >= 1 && duration <= openMax,
            3 => duration >= 1 && duration <= closeMax,
            _ => duration == 0,
        };

    private static bool ValidRadius(float value) =>
        float.IsFinite(value) && value >= 0f && value <= MaxRadius;

    private static uint LocalStart(uint start, uint tick) =>
        unchecked(WeepNet.Tick - Math.Min(tick - start, 3600u));
}
