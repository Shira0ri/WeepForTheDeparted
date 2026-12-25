using System;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static void RunWave4InputRebaseTests()
    {
        var owner = new Player { dead = true };
        var player = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
        ReceiveTestInput(player, 1, 1);
        CheckRemoteInput(player, 1, 1);

        ReceiveTestInput(player, 200, 3);
        CheckRemoteInput(player, 1, 1);

        player.lastInputTick = unchecked(WeepNet.Tick - InputResyncIdleTicks - 5);
        ReceiveTestInput(player, 200, 3);
        CheckRemoteInput(player, 200, 3);

        player.inputSequence = 250;
        player.RebaseInputSequenceFromAck(10);
        if (player.inputSequence != 10)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not rebase client when >120 ahead of server."
            );

        player.inputSequence = 15;
        player.RebaseInputSequenceFromAck(10);
        if (player.inputSequence != 15)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck disturbed normal in-flight input delta."
            );

        player.RebaseInputSequenceFromAck(40);
        if (player.inputSequence != 40)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not rebase client behind server ack."
            );

        player.inputSequence = uint.MaxValue;
        if (player.NextInputSequence() != 1u || player.inputSequence != 1u)
            throw new InvalidOperationException(
                "NextInputSequence did not skip 0 when wrapping from uint.MaxValue."
            );

        player.lastInputResyncTick = 999;
        player.hasInputResync = true;
        player.ResetNetworkState();
        if (player.lastInputResyncTick != 0 || player.hasInputResync)
            throw new InvalidOperationException(
                "ResetNetworkState did not clear lastInputResyncTick/hasInputResync."
            );

        if (
            !player.ShouldForceInputResync(5u)
            || player.ShouldForceInputResync(20u)
            || !player.ShouldForceInputResync(35u)
        )
            throw new InvalidOperationException(
                "ShouldForceInputResync did not allow first resync during ticks 0..29 or enforce cooldown."
            );
    }

    internal static void RunWave4TimerSyncTests()
    {
        bool savedDownedBoss1 = NPC.downedBoss1;
        try
        {
            NPC.downedBoss1 = true;
            var owner = new Player { active = true };
            var src = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            src.EquippedCharms[0] = "FleetingStep";
            src.FleetingStepSlowTimer = 24;
            ushort[] timers = src.CaptureTimers();

            var dst = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            dst.EquippedCharms[0] = "FleetingStep";
            dst.ApplyReceivedTimers(timers, inputAck: 0);
            if (dst.FleetingStepSlowTimer != 24)
                throw new InvalidOperationException(
                    "FleetingStepSlowTimer did not round-trip through CaptureTimers/ApplyReceivedTimers."
                );

            dst.TickReplicaTimers();
            if (dst.FleetingStepSlowTimer != 23)
                throw new InvalidOperationException(
                    "TickReplicaTimers did not decrement FleetingStepSlowTimer."
                );

            dst.EquippedCharms[0] = "";
            dst.TickReplicaTimers();
            if (dst.FleetingStepSlowTimer != 0)
                throw new InvalidOperationException(
                    "TickReplicaTimers did not clear FleetingStepSlowTimer without FleetingStep."
                );
        }
        finally
        {
            NPC.downedBoss1 = savedDownedBoss1;
        }
    }

    internal static void RunWave4SessionTests()
    {
        int savedMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.Server;
            var owner = new Player { active = true, whoAmI = 0 };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            if (naught.MatchesActiveSession(1) || naught.MatchesActiveSession(0))
                throw new InvalidOperationException(
                    "MatchesActiveSession accepted session 0 or unset NetworkSession."
                );

            naught.EnsureSession();
            uint activeSession = naught.NetworkSession;
            if (
                !naught.MatchesActiveSession(activeSession)
                || naught.MatchesActiveSession(activeSession + 1)
            )
                throw new InvalidOperationException(
                    "MatchesActiveSession failed exact session match."
                );

            owner.active = false;
            if (naught.MatchesActiveSession(activeSession))
                throw new InvalidOperationException(
                    "MatchesActiveSession accepted inactive player."
                );
        }
        finally
        {
            Main.netMode = savedMode;
        }
    }
}
