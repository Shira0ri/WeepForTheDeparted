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
        }
        finally
        {
            Clear();
            Main.netMode = savedMode;
            Main.player[0] = savedPlayer;
        }
    }

    private static void AssertEqual(int actual, int expected, string message)
    {
        if (actual != expected)
            throw new InvalidOperationException(message);
    }
}
