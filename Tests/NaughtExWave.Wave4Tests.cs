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

        WriteAndRead(wave, red: 0, phase: 0, ox: float.NaN);
        if (wave.initialized)
            throw new InvalidOperationException("NaughtExWave initialized on NaN origin.");

        WriteAndRead(wave, red: 1, phase: PhaseSplit, ox: 12f);
        if (!wave.initialized || !wave.DomainRed || wave.Phase != PhaseSplit)
            throw new InvalidOperationException("NaughtExWave rejected valid state payload.");
    }

    private static void WriteAndRead(NaughtExWave wave, byte red, byte phase, float ox)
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
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        wave.ReadState(reader, accepted: true);
    }
}
