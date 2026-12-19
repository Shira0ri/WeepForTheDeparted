using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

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
        using ModPacket packet = WeepNet.Packet(WeepPacketType.PresentationCue);
        caster.WritePlayerRef(packet);
        packet.Write(cast);
        packet.Write(++eventId);
        packet.Write(WeepNet.Tick);
        packet.Write((byte)cue);
        packet.WriteVector(position);
        WriteImpactTarget(packet, target, targetGeneration, impactSize);
        packet.Write(variant);
        packet.Write(value);
        packet.Send();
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
            || (caster.NetworkSession != 0 && !caster.MatchesSession(session))
            || !WeepNet.Newer(id, lastCue)
            || !Enum.IsDefined(cueId)
        )
            return;

        lastCue = id;
        if (cueId == WeepCueId.CritFeedback)
        {
            CritFeedbackSystem.Receive(target, targetGeneration, value);
            return;
        }

        Select();
        if (Main.LocalPlayer is not { active: true } listener)
            return;

        int slot = caster.Player.whoAmI;
        Vector2 audience = IsUltimateCue(cueId)
            ? fields[slot]?.AudienceOrigin(slot) ?? position
            : position;
        if (!IsNearby(listener.Center, audience))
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
                or WeepCueId.UltKatanaVariant;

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
                if (caster.Player.whoAmI == Main.myPlayer && target < Main.maxNPCs && value > 0)
                    GlobalNPCs.CrimsonKnotGlobalNpc.TriggerMilestoneFeedback(
                        caster.Player,
                        Main.npc[target],
                        value
                    );
                break;
            case WeepCueId.KnotTransferBeam:
                if (
                    target < Main.maxNPCs
                    && Main.npc[target].active
                    && Main.npc[target]
                        .GetGlobalNPC<GlobalNPCs.CrimsonKnotGlobalNpc>()
                        .SpawnGeneration == targetGeneration
                )
                    CrimsonKnotTransferBeam.SpawnBeam(
                        listener.GetSource_FromThis(),
                        position,
                        target
                    );
                break;
            default:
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
                        impactSize
                    );
                break;
        }
    }

    internal static void Send(int slot, int toWho = -1)
    {
        if (Main.netMode != NetmodeID.Server || fields[slot] is not { } field)
            return;

        using ModPacket packet = WeepNet.Packet(WeepPacketType.DomainState);
        packet.Write((byte)slot);
        packet.Write(field.Session);
        packet.Write(++field.Revision);
        packet.Write(WeepNet.Tick);
        packet.Write((byte)(field.Phase | (field.IsPartial ? 128 : 0)));
        packet.Write(field.Start);
        packet.WriteVector(field.Origin);
        packet.WriteVector(field.CloseCenter);
        packet.Write(field.StartRadius);
        packet.Write(field.Wave);
        packet.Write(field.WaveStart);
        packet.WriteVector(field.WaveOrigin);
        packet.Write(field.WaveStartRadius);
        packet.Write(field.WaterlineWorldY);
        packet.Send(toWho);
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
            Origin = reader.ReadFiniteVector(),
            CloseCenter = reader.ReadFiniteVector(),
            StartRadius = reader.ReadSingle(),
            Wave = reader.ReadByte(),
            WaveStart = LocalStart(reader.ReadUInt32(), tick),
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

    private static bool ValidRadius(float value) =>
        float.IsFinite(value) && value >= 0f && value <= MaxRadius;

    private static uint LocalStart(uint start, uint tick) =>
        unchecked(WeepNet.Tick - Math.Min(tick - start, 3600u));
}
