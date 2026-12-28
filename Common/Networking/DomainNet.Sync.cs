using System;
using System.IO;
using Terraria;
using Terraria.ID;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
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
