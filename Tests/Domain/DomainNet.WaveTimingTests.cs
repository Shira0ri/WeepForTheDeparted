using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Players;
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
                VerifyUnifiedClosure(speed, false);
                VerifyUnifiedClosure(speed, true);
            }
            VerifyNoClosureRestart();
            VerifyClosureApi();
            VerifyDomainPackets();
        }
        finally
        {
            fields[0] = saved;
        }
    }

    private static void VerifyNoClosureRestart()
    {
        var player = new Player { whoAmI = 0 };
        var caster = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
        caster.EnsureSession();
        foreach (bool partial in new[] { false, true })
        {
            var field = new Field
            {
                Session = caster.NetworkSession,
                IsPartial = partial,
                Phase = 3,
                Wave = 3,
                PhaseDuration = 154,
                WaveDuration = 154,
                Start = 27,
                WaveStart = 27,
            };
            fields[0] = field;
            EndUlt(caster, partial);
            Field observed = ReadTestField();
            if (
                observed.Phase != 3
                || observed.Wave != 3
                || observed.Start != 27
                || observed.WaveStart != 27
            )
                throw new InvalidOperationException("Ultimate cleanup restarted closure.");
            field.Phase = field.Wave = 0;
            EndUlt(caster, partial);
            observed = ReadTestField();
            if (observed.Phase != 0 || observed.Wave != 0)
                throw new InvalidOperationException(
                    "Ultimate cleanup restarted completed closure."
                );
        }
    }

    private static void VerifyClosureApi()
    {
        bool wasDedicated = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var player = new Player { whoAmI = 0, active = true };
            var caster = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            caster.EnsureSession();
            foreach (bool partial in new[] { false, true })
            {
                foreach (byte initialWave in new byte[] { 0, 2 })
                    VerifyClosureApiCase(caster, partial, initialWave);
            }
        }
        finally
        {
            Main.dedServ = wasDedicated;
        }
    }

    private static void VerifyClosureApiCase(NaughtPlayer caster, bool partial, byte initialWave)
    {
        var field = new Field
        {
            Session = caster.NetworkSession,
            IsPartial = partial,
            Phase = 2,
            Wave = initialWave,
        };
        fields[0] = field;
        var origin = new Vector2(40f, 80f);
        BeginUltClosure(caster, origin, 154);
        Field observed = ReadTestField();
        if (
            observed.Phase != 3
            || observed.Wave != 3
            || observed.WaveStartRadius <= 0f
            || observed.Start != unchecked(WeepNet.Tick - 1)
            || observed.CloseCenter != origin
            || observed.WaveOrigin != origin
        )
            throw new InvalidOperationException("Ultimate close was not initialized coherently.");
        _ = AdvanceFieldPhase(observed, caster);
        if (observed.CloseCenter != origin)
            throw new InvalidOperationException("Ultimate close moved during update.");
        EndUlt(caster, partial, interruptedBeforeClick: true);
        observed = ReadTestField();
        if (
            partial
                ? observed.Phase != 0 || observed.Wave != 0
                : observed.Phase != 3 || observed.Wave != 3
        )
            throw new InvalidOperationException("Interrupted closure cleanup changed.");
    }

    private static void VerifyUnifiedClosure(float speed, bool partial)
    {
        ushort duration = (ushort)
            ChrysosAnimSpeed.ScaleCinematicTicks(BaseUltWaveCloseDurationTicks, speed, minTicks: 6);
        var field = new Field
        {
            IsPartial = partial,
            Phase = 3,
            Wave = 3,
            PhaseDuration = duration,
            WaveDuration = duration,
            WaveOrigin = new Vector2(42f, 33f),
        };
        field.WaveStartRadius = field.ActiveMaxRadius;
        foreach (uint elapsed in new[] { 0u, (uint)duration / 2u, (uint)duration })
        {
            field.Start = field.WaveStart = unchecked(WeepNet.Tick - elapsed);
            CheckWaveValue(field.Radius, field.WaveRadius);
            CheckWaveValue(field.RevealRadius, field.WaveRadius);
            if (field.AudienceOrigin(0) != field.WaveOrigin)
                throw new InvalidOperationException("Closure masks diverged in origin.");
        }
        CheckWaveValue(field.Radius, 0f);
        if (!DomainNetCodec.ValidDurations(ToPacketState(field, field.Revision)))
            throw new InvalidOperationException("Unified closure rejected by packet validation.");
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
        if (!float.IsFinite(actual) || Math.Abs(actual - expected) > 0.01f)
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

    private static Field ReadTestField() => fields[0];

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
