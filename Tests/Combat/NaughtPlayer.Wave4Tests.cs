using System;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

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

        player.Input.LastInputTick = unchecked(
            WeepNet.Tick - NaughtInputState.InputResyncIdleTicks - 5
        );
        ReceiveTestInput(player, 200, 3);
        CheckRemoteInput(player, 200, 3);

        player.Input.InputSequence = 250;
        player.RebaseInputSequenceFromAck(10);
        if (player.Input.InputSequence != 10)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not rebase client when >120 ahead of server."
            );

        player.Input.InputSequence = 15;
        player.RebaseInputSequenceFromAck(10);
        if (player.Input.InputSequence != 15)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck disturbed normal in-flight input delta."
            );

        player.RebaseInputSequenceFromAck(40);
        if (player.Input.InputSequence != 40)
            throw new InvalidOperationException(
                "RebaseInputSequenceFromAck did not rebase client behind server ack."
            );

        player.Input.InputSequence = uint.MaxValue;
        if (player.Input.NextInputSequence() != 1u || player.Input.InputSequence != 1u)
            throw new InvalidOperationException(
                "NextInputSequence did not skip 0 when wrapping from uint.MaxValue."
            );

        player.Input.LastInputResyncTick = 999;
        player.Input.HasInputResync = true;
        player.ResetNetworkState();
        if (player.Input.LastInputResyncTick != 0 || player.Input.HasInputResync)
            throw new InvalidOperationException(
                "ResetNetworkState did not clear lastInputResyncTick/hasInputResync."
            );

        if (
            !player.Input.ShouldForceInputResync(5u)
            || player.Input.ShouldForceInputResync(20u)
            || !player.Input.ShouldForceInputResync(35u)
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
            Span<ushort> timers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
            NaughtNetSyncState.CaptureTimers(
                timers,
                src.Dash,
                src.Charms,
                src.UltimateRecastCooldown,
                src.DomainCooldown,
                src.DomainHoldTimer
            );

            var dst = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
            dst.EquippedCharms[0] = "FleetingStep";
            dst.ApplyReceivedTimers(timers, inputAck: 0, dashAck: 0);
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

    internal static void RunWave2AuditTests()
    {
        VerifyDashPreviewRollback();
        VerifyReceiveLoadoutSupersede();
        VerifyReplicaTimeStopAndDeadGuards();
        VerifyE6InheritedContextIsolation();
        VerifyCycleFrameTracking();
    }

    private static void VerifyDashPreviewRollback()
    {
        if (NaughtDashState.ShouldRollbackPreview(inputAck: 4, dashAck: 3, previewSequence: 5))
            throw new InvalidOperationException("Unacked dash preview rolled back prematurely.");
        if (!NaughtDashState.ShouldRollbackPreview(inputAck: 5, dashAck: 4, previewSequence: 5))
            throw new InvalidOperationException("Rejected dash preview did not roll back.");
        if (NaughtDashState.ShouldRollbackPreview(inputAck: 5, dashAck: 5, previewSequence: 5))
            throw new InvalidOperationException("Accepted dash preview rolled back falsely.");
        if (NaughtDashState.ShouldRollbackPreview(inputAck: 6, dashAck: 6, previewSequence: 5))
            throw new InvalidOperationException("Newer accepted dash preview rolled back falsely.");
        if (
            !NaughtDashState.ShouldRollbackPreview(
                inputAck: 2,
                dashAck: 0,
                previewSequence: uint.MaxValue
            )
        )
            throw new InvalidOperationException("Wrapped rejected dash preview did not roll back.");
    }

    private static void VerifyReceiveLoadoutSupersede()
    {
        if (
            !NaughtNetSyncState.ShouldAcceptLoadoutUpdate(
                sequence: 2,
                acceptedLoadout: 1,
                lastLoadoutTick: 100,
                currentTick: 100,
                sameAsCurrent: false
            )
        )
            throw new InvalidOperationException(
                "Same-tick newer loadout with different charms should supersede earlier draft."
            );
        if (
            NaughtNetSyncState.ShouldAcceptLoadoutUpdate(
                sequence: 2,
                acceptedLoadout: 1,
                lastLoadoutTick: 100,
                currentTick: 100,
                sameAsCurrent: true
            )
        )
            throw new InvalidOperationException(
                "Same-tick identical loadout duplicate should be ignored."
            );
        if (
            NaughtNetSyncState.ShouldAcceptLoadoutUpdate(
                sequence: 1,
                acceptedLoadout: 2,
                lastLoadoutTick: 100,
                currentTick: 101,
                sameAsCurrent: false
            )
        )
            throw new InvalidOperationException("Stale loadout sequence should be rejected.");
        if (
            !NaughtNetSyncState.ShouldAcceptLoadoutUpdate(
                sequence: 1,
                acceptedLoadout: 0,
                lastLoadoutTick: 0,
                currentTick: 0,
                sameAsCurrent: true
            )
        )
            throw new InvalidOperationException("First loadout packet should always be accepted.");
    }

    private static void VerifyReplicaTimeStopAndDeadGuards()
    {
        var owner = new Player
        {
            active = true,
            dead = true,
            ghost = false,
        };
        var player = (NaughtPlayer)new NaughtPlayer().NewInstance(owner);
        player.EquippedCharms[0] = "StillWater";
        player.StillWaterFocusTimer = 100;
        player.EmancipatorCritBuffTimer = 50;
        player.SiphonMoveSpeedTimer = 50;
        player.Charms.E2CombatActivityTimer = 50;
        player.Charms.E2PassiveDreamTimer = 10;
        player.TickReplicaTimers();
        if (
            player.StillWaterFocusTimer != 0
            || player.EmancipatorCritBuffTimer != 0
            || player.SiphonMoveSpeedTimer != 0
            || player.Charms.E2CombatActivityTimer != 0
            || player.Charms.E2PassiveDreamTimer != 0
        )
            throw new InvalidOperationException(
                "TickReplicaTimers did not clear passive timers for dead player."
            );

        owner.dead = false;
        player.DashCooldown = 40;
        player.ThunderCoreBuffTimer = 30;
        player.Charms.ClientRainleafGraceTicks = 10;
        int savedMode = Main.netMode;
        try
        {
            Main.netMode = NetmodeID.SinglePlayer;
            NihilityTimeStopSystem.Enter("Wave2ReplicaTest");
            player.TickReplicaTimers();
            if (player.DashCooldown != 40 || player.ThunderCoreBuffTimer != 30)
                throw new InvalidOperationException(
                    "TickReplicaTimers ticked frozen cooldowns during time stop."
                );
            if (player.Charms.ClientRainleafGraceTicks != 9)
                throw new InvalidOperationException(
                    "TickReplicaTimers did not tick clientRainleafGraceTicks."
                );
        }
        finally
        {
            NihilityTimeStopSystem.Exit("Wave2ReplicaTest");
            Main.netMode = savedMode;
        }
    }

    private static void VerifyE6InheritedContextIsolation()
    {
        var player = (NaughtPlayer)new NaughtPlayer().NewInstance(new Player { active = true });
        var prev = NaughtStrikeExecutor.EnterDomainContext(
            ref player.strikeState,
            source: null,
            isUltimate: false,
            isE6InheritedUlt: true,
            DomainEligibilityParams.None,
            player.IsUltimateProjectile
        );
        if (!player.strikeState.ActiveStrikeIsE6InheritedUlt)
            throw new InvalidOperationException("EnterStrikeDomainContext did not store E6 flag.");
        NaughtStrikeExecutor.RestoreDomainContext(ref player.strikeState, in prev);
        if (player.strikeState.ActiveStrikeIsE6InheritedUlt)
            throw new InvalidOperationException("RestoreStrikeDomainContext leaked E6 flag.");
    }

    private static void VerifyCycleFrameTracking()
    {
        var player = (NaughtPlayer)new NaughtPlayer().NewInstance(new Player { active = true });
        player.HasLastCloneCycleFrame = true;
        player.LastCloneCycleFrame = (uint)int.MaxValue + 5u;
        if (player.LastCloneCycleFrame <= int.MaxValue)
            throw new InvalidOperationException("LastCloneCycleFrame overflowed int range.");
        player.ResetCommonTransientTimers();
        if (player.HasLastCloneCycleFrame || player.LastCloneCycleFrame != 0u)
            throw new InvalidOperationException(
                "ResetCommonTransientTimers did not clear cycle frame tracking."
            );
    }
}
