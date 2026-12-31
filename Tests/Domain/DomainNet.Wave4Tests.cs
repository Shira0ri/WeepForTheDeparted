using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using static WeepForTheDeparted.Common.DomainWaveTuning;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DomainNet
{
    internal static void RunWave4ClampAndSessionTests()
    {
        int savedMode = Main.netMode;
        Player savedPlayer = Main.player[0];
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            Clear();
            Main.player[0] = new Player { active = true, whoAmI = 0 };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);
            naught.EnsureSession();

            SetWave(naught, 1, Vector2.Zero, -50);
            if (fields[0] != null)
                throw new InvalidOperationException("SetWave mutated an inactive field.");

            BeginUlt(naught);
            Field field = fields[0];
            SetWave(naught, 1, Vector2.Zero, -50);
            AssertEqual(field.WaveDuration, 1, "SetWave did not clamp negative duration.");

            SetWave(naught, 3, Vector2.Zero, int.MaxValue);
            AssertEqual(
                field.WaveDuration,
                BaseUltWaveCloseDurationTicks,
                "SetWave did not clamp oversized duration."
            );

            var other = (NaughtPlayer)new NaughtPlayer().NewInstance(Main.player[0]);
            SetWave(other, 1, Vector2.Zero, 10);
            AssertEqual(field.Wave, 3, "SetWave accepted a mismatched session.");

            BeginUltClosure(naught, Vector2.Zero, 999999);
            AssertEqual(
                field.PhaseDuration,
                BaseUltWaveCloseDurationTicks,
                "BeginUltClosure did not clamp oversized duration."
            );

            if (IsFullActive(-1) || IsFullActive(Main.maxPlayers))
                throw new InvalidOperationException("IsFullActive accepted out-of-range slot.");
            if (
                IsActive(-1)
                || IsActive(Main.maxPlayers)
                || Contains(-1, Vector2.Zero)
                || Contains(Main.maxPlayers, Vector2.Zero)
            )
                throw new InvalidOperationException(
                    "IsActive/Contains accepted out-of-range slot."
                );

            VerifyRemoveAndInvalidateField(field, naught);
        }
        finally
        {
            Clear();
            Main.netMode = savedMode;
            Main.player[0] = savedPlayer;
        }
    }

    private static void VerifyRemoveAndInvalidateField(Field field, NaughtPlayer naught)
    {
        field.IsPartial = true;
        field.HoldTicks = 42;
        field.StartRadius = 123f;
        field.WaveStartRadius = 45f;
        naught.DomainHoldTimer = 42;
        Remove(naught);
        if (
            ReadFieldPhase(field) != 0
            || ReadFieldPartial(field)
            || ReadFieldHold(field) != 0
            || ReadDomainHoldTimer(naught) != 0
        )
            throw new InvalidOperationException(
                "DomainNet.Remove did not clear partial/hold state."
            );

        field.Phase = 2;
        field.IsPartial = true;
        field.HoldTicks = 42;
        field.Session = unchecked(naught.NetworkSession + 1u);
        naught.DomainHoldTimer = 42;
        if (!TryInvalidateField(0, field, naught))
            throw new InvalidOperationException(
                "TryInvalidateField did not invalidate mismatched session."
            );
        AssertEqual(ReadFieldPhase(field), 0, "TryInvalidateField did not clear Phase.");
        if (ReadFieldPartial(field))
            throw new InvalidOperationException("TryInvalidateField did not clear IsPartial.");
        AssertEqual(ReadFieldHold(field), 0, "TryInvalidateField did not clear HoldTicks.");
        AssertEqual(
            ReadDomainHoldTimer(naught),
            0,
            "TryInvalidateField did not clear DomainHoldTimer."
        );
    }

    private static int ReadFieldPhase(Field field) => field.Phase;

    private static bool ReadFieldPartial(Field field) => field.IsPartial;

    private static int ReadFieldHold(Field field) => field.HoldTicks;

    private static int ReadDomainHoldTimer(NaughtPlayer naught) => naught.DomainHoldTimer;

    private static void AssertEqual(int actual, int expected, string message)
    {
        if (actual != expected)
            throw new InvalidOperationException(message);
    }
}
