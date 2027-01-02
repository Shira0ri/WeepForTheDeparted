using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static class DomainNetCodec
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct PacketState(
        uint Session,
        uint Revision,
        bool IsPartial,
        bool MechanicallyEnded,
        byte Phase,
        uint Start,
        ushort PhaseDuration,
        Vector2 Origin,
        Vector2 CloseCenter,
        float StartRadius,
        byte Wave,
        uint WaveStart,
        ushort WaveDuration,
        Vector2 WaveOrigin,
        float WaveStartRadius,
        float WaterlineWorldY
    );

    internal static void WriteState(BinaryWriter writer, int slot, in PacketState state, uint tick)
    {
        writer.Write((byte)slot);
        writer.Write(state.Session);
        writer.Write(state.Revision);
        writer.Write(tick);
        byte flags = (byte)(
            state.Phase | (state.MechanicallyEnded ? 64 : 0) | (state.IsPartial ? 128 : 0)
        );
        writer.Write(flags);
        writer.Write(state.Start);
        writer.Write(state.PhaseDuration);
        WriteVec(writer, state.Origin);
        WriteVec(writer, state.CloseCenter);
        writer.Write(state.StartRadius);
        writer.Write(state.Wave);
        writer.Write(state.WaveStart);
        writer.Write(state.WaveDuration);
        WriteVec(writer, state.WaveOrigin);
        writer.Write(state.WaveStartRadius);
        writer.Write(state.WaterlineWorldY);
    }

    internal static bool TryReadState(
        BinaryReader reader,
        uint currentTick,
        out byte slot,
        out PacketState state
    )
    {
        slot = reader.ReadByte();
        uint session = reader.ReadUInt32(),
            revision = reader.ReadUInt32(),
            tick = reader.ReadUInt32();
        byte rawPhase = reader.ReadByte();
        uint start = LocalStart(currentTick, reader.ReadUInt32(), tick);
        ushort phaseDuration = reader.ReadUInt16();
        Vector2 origin = ReadVec(reader);
        Vector2 closeCenter = ReadVec(reader);
        float startRadius = reader.ReadSingle();
        byte wave = reader.ReadByte();
        uint waveStart = LocalStart(currentTick, reader.ReadUInt32(), tick);
        ushort waveDuration = reader.ReadUInt16();
        Vector2 waveOrigin = ReadVec(reader);
        float waveStartRadius = reader.ReadSingle();
        float waterlineWorldY = reader.ReadSingle();

        state = new PacketState(
            session,
            revision,
            IsPartial: (rawPhase & 128) != 0,
            MechanicallyEnded: (rawPhase & 64) != 0,
            Phase: (byte)(rawPhase & 63),
            start,
            phaseDuration,
            origin,
            closeCenter,
            startRadius,
            wave,
            waveStart,
            waveDuration,
            waveOrigin,
            waveStartRadius,
            waterlineWorldY
        );

        bool complete =
            !reader.BaseStream.CanSeek || reader.BaseStream.Position == reader.BaseStream.Length;
        return complete
            && slot < Main.maxPlayers
            && session != 0
            && state.Phase <= 3
            && state.Wave <= 3
            && ValidDurations(in state)
            && ValidRadius(state.StartRadius)
            && ValidRadius(state.WaveStartRadius)
            && IsFiniteVec(state.Origin)
            && IsFiniteVec(state.CloseCenter)
            && IsFiniteVec(state.WaveOrigin)
            && float.IsFinite(state.WaterlineWorldY);
    }

    private static void WriteVec(BinaryWriter writer, Vector2 v)
    {
        writer.Write(v.X);
        writer.Write(v.Y);
    }

    private static Vector2 ReadVec(BinaryReader reader) =>
        new(reader.ReadSingle(), reader.ReadSingle());

    private static bool IsFiniteVec(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    internal static bool ValidDurations(in PacketState state) =>
        ValidDuration(
            state.PhaseDuration,
            state.Phase,
            BaseOpenDurationTicks,
            state.Wave == 3 && state.PhaseDuration == state.WaveDuration
                ? BaseUltWaveCloseDurationTicks
                : BaseCloseDurationTicks
        )
        && ValidDuration(
            state.WaveDuration,
            state.Wave,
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
        float.IsFinite(value) && value >= 0f && value <= MaxDomainRadius;

    private static uint LocalStart(uint currentTick, uint start, uint tick) =>
        unchecked(currentTick - Math.Min(tick - start, 3600u));
}
