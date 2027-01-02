using System.IO;
using Terraria;
using Terraria.ID;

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
    ) => DomainNetCodec.WriteState(writer, slot, ToPacketState(field, revision), tick);

    internal static void Receive(BinaryReader reader)
    {
        if (!DomainNetCodec.TryReadState(reader, WeepNet.Tick, out byte slot, out var state))
            return;

        Field previous = fields[slot];
        if (
            previous != null
            && (
                previous.Session == state.Session
                    ? !WeepNet.Newer(state.Revision, previous.Revision)
                    : !WeepNet.Newer(state.Session, previous.Session)
            )
        )
            return;

        fields[slot] = FromPacketState(in state);
    }

    internal static DomainNetCodec.PacketState ToPacketState(Field f, uint rev) =>
        new(
            f.Session,
            rev,
            f.IsPartial,
            f.MechanicallyEnded,
            f.Phase,
            f.Start,
            f.PhaseDuration,
            f.Origin,
            f.CloseCenter,
            f.StartRadius,
            f.Wave,
            f.WaveStart,
            f.WaveDuration,
            f.WaveOrigin,
            f.WaveStartRadius,
            f.WaterlineWorldY
        );

    private static Field FromPacketState(in DomainNetCodec.PacketState s) =>
        new()
        {
            Session = s.Session,
            Revision = s.Revision,
            IsPartial = s.IsPartial,
            MechanicallyEnded = s.MechanicallyEnded,
            Phase = s.Phase,
            Start = s.Start,
            PhaseDuration = s.PhaseDuration,
            Origin = s.Origin,
            CloseCenter = s.CloseCenter,
            StartRadius = s.StartRadius,
            Wave = s.Wave,
            WaveStart = s.WaveStart,
            WaveDuration = s.WaveDuration,
            WaveOrigin = s.WaveOrigin,
            WaveStartRadius = s.WaveStartRadius,
            WaterlineWorldY = s.WaterlineWorldY,
        };
}
