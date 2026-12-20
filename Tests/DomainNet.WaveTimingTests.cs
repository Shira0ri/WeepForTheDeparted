using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunDomainWaveTimingTests()
    {
        Field saved = fields[0];
        try
        {
            foreach (float speed in new[] { 1f, 2f, 2.5f, 10f })
            {
                ushort open = (ushort)
                    ChrysosAnimSpeed.ScaleCinematicTicks(BaseOpenDurationTicks, speed);
                ushort close = (ushort)
                    ChrysosAnimSpeed.ScaleCinematicTicks(BaseCloseDurationTicks, speed);
                if (Math.Abs(speed - 1f) < 0.001f && (open != 300 || close != 150))
                    throw new InvalidOperationException("Normal cinematic timing changed.");
                var field = new Field
                {
                    Phase = 1,
                    PhaseDuration = open,
                    Start = WeepNet.Tick,
                };
                CheckWaveValue(field.Progress, 0f);
                field.Start = unchecked(WeepNet.Tick - open);
                CheckWaveValue(field.Progress, 1f);
                field.Start = unchecked(WeepNet.Tick - open / 2u);
                CheckWaveValue(field.Progress, (open / 2u) / (float)open);
                float radius = field.Radius;
                field.Phase = 3;
                field.PhaseDuration = close;
                field.StartRadius = radius;
                field.Start = WeepNet.Tick;
                CheckWaveValue(field.Radius, radius);
                field.Start = unchecked(WeepNet.Tick - close);
                CheckWaveValue(field.Progress, 0f);
                field.StartRadius = MaxRadius;
                field.Start = WeepNet.Tick;
                CheckWaveValue(field.Progress, 1f);
                field.Start = unchecked(WeepNet.Tick - close);
                CheckWaveValue(field.Progress, 0f);
                VerifyWaveProgress(field, speed);
            }
            VerifyDomainPackets();
        }
        finally
        {
            fields[0] = saved;
        }
    }

    private static void VerifyWaveProgress(Field field, float speed)
    {
        ushort open = (ushort)
            ChrysosAnimSpeed.ScaleCinematicTicks(BaseUltWaveOpenDurationTicks, speed);
        ushort close = (ushort)
            ChrysosAnimSpeed.ScaleCinematicTicks(BaseUltWaveCloseDurationTicks, speed);
        field.Wave = 1;
        field.WaveDuration = open;
        field.WaveStart = WeepNet.Tick;
        CheckWaveValue(field.WaveProgress, 0f);
        field.WaveStart = unchecked(WeepNet.Tick - open / 2u);
        CheckWaveValue(field.WaveProgress, (open / 2u) / (float)open);
        field.WaveStart = unchecked(WeepNet.Tick - open);
        CheckWaveValue(field.WaveProgress, 1f);
        field.Wave = 3;
        field.WaveDuration = close;
        field.WaveStart = WeepNet.Tick;
        CheckWaveValue(field.WaveProgress, 1f);
        field.WaveStart = unchecked(WeepNet.Tick - close / 2u);
        CheckWaveValue(field.WaveProgress, 1f - (close / 2u) / (float)close);
        field.WaveStart = unchecked(WeepNet.Tick - close);
        CheckWaveValue(field.WaveProgress, 0f);
    }

    private static void CheckWaveValue(float actual, float expected)
    {
        if (Math.Abs(actual - expected) > 0.01f)
            throw new InvalidOperationException($"Domain timing mismatch: {actual} != {expected}.");
    }

    private static void VerifyDomainPackets()
    {
        ClearTestField();
        var field = new Field
        {
            Session = 1,
            Phase = 1,
            PhaseDuration = 75,
            Wave = 3,
            WaveDuration = 38,
            Origin = new Vector2(12, 24),
            StartRadius = 20,
        };
        SendTestState(field, 1);
        Field accepted = fields[0];
        if (
            accepted == null
            || accepted.Revision != 1
            || accepted.PhaseDuration != 75
            || accepted.WaveDuration != 38
            || accepted.Origin != field.Origin
        )
            throw new InvalidOperationException("Domain packet roundtrip lost snapshot fields.");
        foreach (
            (byte phase, ushort phaseDuration, byte wave, ushort waveDuration) in new[]
            {
                ((byte)0, (ushort)1, (byte)3, (ushort)38),
                ((byte)2, (ushort)1, (byte)3, (ushort)38),
                ((byte)1, (ushort)75, (byte)0, (ushort)1),
                ((byte)1, (ushort)75, (byte)2, (ushort)1),
                ((byte)1, (ushort)0, (byte)3, (ushort)38),
                ((byte)1, (ushort)301, (byte)3, (ushort)38),
                ((byte)3, (ushort)0, (byte)3, (ushort)38),
                ((byte)3, (ushort)151, (byte)3, (ushort)38),
                ((byte)1, (ushort)75, (byte)1, (ushort)0),
                ((byte)1, (ushort)75, (byte)1, (ushort)181),
                ((byte)1, (ushort)75, (byte)3, (ushort)0),
                ((byte)1, (ushort)75, (byte)3, (ushort)155),
            }
        )
        {
            field.Phase = phase;
            field.PhaseDuration = phaseDuration;
            field.Wave = wave;
            field.WaveDuration = waveDuration;
            SendTestState(field, 2);
            if (ReadTestRevision() != 1)
                throw new InvalidOperationException("Invalid duration replaced a valid revision.");
        }
        field.Phase = 1;
        field.PhaseDuration = 75;
        field.Wave = 3;
        field.WaveDuration = 38;
        SendTestState(field, 2);
        if (ReadTestRevision() != 2)
            throw new InvalidOperationException("Invalid packet consumed revision.");
    }

    private static void ClearTestField() => fields[0] = null!;

    private static uint ReadTestRevision() => fields[0].Revision;

    private static void SendTestState(Field field, uint revision)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        WriteState(writer, 0, field, revision, WeepNet.Tick);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        Receive(reader);
    }
}
