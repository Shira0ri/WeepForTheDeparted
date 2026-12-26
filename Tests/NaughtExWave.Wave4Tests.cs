using System;
using System.IO;
using Terraria;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtExWave
{
    internal static void RunWave4ValidationTests()
    {
        var wave = (NaughtExWave)new NaughtExWave().NewInstance(new Projectile());
        WriteAndRead(wave, red: 2, phase: 0, ox: 0f);
        if (wave.initialized)
            throw new InvalidOperationException("NaughtExWave initialized on invalid red byte.");

        WriteAndRead(wave, red: 0, phase: 9, ox: 0f);
        if (wave.initialized)
            throw new InvalidOperationException("NaughtExWave initialized on invalid phase.");

        WriteAndRead(wave, red: 0, phase: 0, ox: float.NaN, splitTick: 0);
        if (wave.initialized)
            throw new InvalidOperationException("NaughtExWave initialized on NaN origin.");

        WriteAndRead(wave, red: 0, phase: PhaseSplit, ox: 0f, splitTick: SplitDurationTicks + 1);
        if (wave.initialized)
            throw new InvalidOperationException(
                "NaughtExWave initialized on out-of-range splitTimer."
            );

        WriteAndRead(wave, red: 1, phase: PhaseSplit, ox: 12f, splitTick: 10, syncedAge: 19);
        if (
            !wave.initialized
            || !wave.DomainRed
            || wave.Phase != PhaseSplit
            || wave.splitTimer != 10
            || wave.age != 19
            || wave.Projectile.timeLeft != SplitDurationTicks - 10
        )
            throw new InvalidOperationException("NaughtExWave rejected valid state payload.");

        if (
            ResolveSplitCueTimeLeft(0, SplitDurationTicks) != SplitDurationTicks
            || ResolveSplitCueTimeLeft(10, SplitDurationTicks) != SplitDurationTicks - 10
            || ResolveSplitCueTimeLeft(SplitDurationTicks, SplitDurationTicks) != 1
        )
            throw new InvalidOperationException(
                "NaughtExWave.ResolveSplitCueTimeLeft did not preserve reconstructed split timeLeft."
            );

        if (
            MathF.Abs(NormalizeSeed(-0.25f) - 0.75f) > 1e-5f
            || MathF.Abs(NormalizeSeed(0.35f) - 0.35f) > 1e-5f
        )
            throw new InvalidOperationException("NaughtExWave.NormalizeSeed returned wrong value.");
    }

    private static void WriteAndRead(
        NaughtExWave wave,
        byte red,
        byte phase,
        float ox,
        ushort splitTick = 0,
        ushort syncedAge = 0
    )
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(red);
        writer.Write(phase);
        writer.Write(ox);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(7u);
        writer.Write(splitTick);
        writer.Write(syncedAge);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        wave.ReadState(reader, accepted: true);
    }
}
