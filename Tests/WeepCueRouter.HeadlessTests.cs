using System;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class WeepCueRouter
{
    internal static void RunAuthoredCueTests()
    {
        int mode = Main.netMode;
        UnifiedRandom saved = Main.rand;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            CheckSound(WeepCueId.CycleSlashWhoosh, 16, null, 0.22f, 0.42f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 0, 0f, 0.05f, 0.55f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 3, 1f / 3f, 0.10333334f, 0.55f);
            CheckSound(WeepCueId.CycleSlashHit, 0, 1f, 0.15f, 0.48f);
            CheckSound(WeepCueId.CycleSlashHit, 0, 1f / 3f, 0.083333336f, 0.48f);
            if (
                BitConverter.SingleToInt32Bits(
                    GetAuthoredCombatSound(WeepCueId.DashHit, 2, null).Pitch
                ) != BitConverter.SingleToInt32Bits(0.11f)
            )
                throw new InvalidOperationException("Dash charge pitch was lost.");
            Main.rand = new UnifiedRandom(42);
            var expected = new UnifiedRandom(42);
            var thunder = GetAuthoredCombatSound(WeepCueId.ThunderCoreStrike, 0, null);
            expected.NextDouble();
            if (
                thunder.Pitch < 0.05f
                || thunder.Pitch > 0.30f
                || Main.rand.Next() != expected.Next()
            )
                throw new InvalidOperationException(
                    "Thunder pitch jitter did not consume exactly one authored draw."
                );
            Main.netMode = NetmodeID.MultiplayerClient;
            CheckSound(WeepCueId.CycleSlashHit, 0, null, 0.02f, 0.5f);
            CheckSound(WeepCueId.CycleSlashWhoosh, 0, null, -0.05f, 0.55f);
        }
        finally
        {
            Main.netMode = mode;
            Main.rand = saved;
        }
    }

    private static void CheckSound(
        WeepCueId cue,
        byte variant,
        float? escalation,
        float pitch,
        float volume
    )
    {
        var sound = GetAuthoredCombatSound(cue, variant, escalation);
        if (
            BitConverter.SingleToInt32Bits(sound.Pitch) != BitConverter.SingleToInt32Bits(pitch)
            || BitConverter.SingleToInt32Bits(sound.Volume)
                != BitConverter.SingleToInt32Bits(volume)
        )
            throw new InvalidOperationException("Authored cue pitch or volume changed.");
    }
}
