using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Tests;

internal static class Stage6CleanupTests
{
    internal static void Run()
    {
        TestNetSyncScratchBufferReuseAndUnicastIsolation();
        TestNetSyncScratchBufferZeroOverwrite();
        TestNetSyncPayloadRoundTripAndReset();
        TestUltLockedSlotClearedOnServerUltCompletion();
        TestUltLockedSlotClearedOnClientReplicaUltExit();
    }

    private static void TestNetSyncScratchBufferReuseAndUnicastIsolation()
    {
        var sync = new NaughtNetSyncState();
        var charms = new NaughtCharmRuntime();
        var dash = new NaughtDashState { Charges = 2, Cooldown = 40 };

        bool firstPublished = PrepareSampleState(
            sync,
            toWho: -1,
            force: false,
            tick: 10u,
            active: true,
            charms,
            dash,
            ultCd: 120,
            out ReadOnlySpan<byte> state1,
            out ReadOnlySpan<ushort> timers1
        );
        Check(
            firstPublished
                && state1.Length == 7
                && timers1.Length == (int)NaughtNetSyncState.SyncTimer.Count
                && state1[0] == 7
                && state1[4] == 7
                && state1[5] == 2
                && state1[6] == 2
                && timers1[(int)NaughtNetSyncState.SyncTimer.DashCooldown] == 40
                && timers1[(int)NaughtNetSyncState.SyncTimer.UltimateRecastCooldown] == 120,
            "Initial broadcast publish values did not match expected state/timers."
        );

        ref readonly byte firstStateRef = ref MemoryMarshal.GetReference(state1);
        ref readonly ushort firstTimersRef = ref MemoryMarshal.GetReference(timers1);

        dash.Cooldown = 39;
        bool skippedSmoothTick = PrepareSampleState(
            sync,
            toWho: -1,
            force: false,
            tick: 11u,
            active: true,
            charms,
            dash,
            ultCd: 119,
            out ReadOnlySpan<byte> skippedState,
            out ReadOnlySpan<ushort> skippedTimers
        );
        Check(
            !skippedSmoothTick && skippedState.IsEmpty && skippedTimers.IsEmpty,
            "Smooth unchanged tick must suppress publish and return empty spans."
        );

        bool unicastPublished = PrepareSampleState(
            sync,
            toWho: 2,
            force: true,
            tick: 12u,
            active: false,
            charms,
            dash,
            ultCd: 0,
            out ReadOnlySpan<byte> unicastState,
            out ReadOnlySpan<ushort> unicastTimers
        );
        Check(
            unicastPublished
                && Unsafe.AreSame(in firstStateRef, in MemoryMarshal.GetReference(unicastState))
                && Unsafe.AreSame(in firstTimersRef, in MemoryMarshal.GetReference(unicastTimers))
                && unicastState[0] == 0
                && unicastState[4] == 0
                && unicastState[5] == 0
                && unicastTimers[(int)NaughtNetSyncState.SyncTimer.UltimateRecastCooldown] == 0
                && unicastTimers[(int)NaughtNetSyncState.SyncTimer.DomainCooldown] == 0
                && unicastTimers[(int)NaughtNetSyncState.SyncTimer.DomainHold] == 0,
            "Unicast publish must reuse scratch buffers and overwrite every field."
        );

        dash.Cooldown = 38;
        bool stillCleanAfterUnicast = PrepareSampleState(
            sync,
            toWho: -1,
            force: false,
            tick: 13u,
            active: true,
            charms,
            dash,
            ultCd: 118,
            out _,
            out _
        );
        Check(
            !stillCleanAfterUnicast,
            "Unicast publish must not overwrite the broadcast lastState/lastTimers baseline."
        );
    }

    private static void TestNetSyncScratchBufferZeroOverwrite()
    {
        var sync = new NaughtNetSyncState();
        var charms = new NaughtCharmRuntime();
        var dash = new NaughtDashState { Charges = 2, Cooldown = 40 };

        bool firstPublished = PrepareSampleState(
            sync,
            toWho: -1,
            force: false,
            tick: 10u,
            active: true,
            charms,
            dash,
            ultCd: 120,
            out ReadOnlySpan<byte> state1,
            out ReadOnlySpan<ushort> timers1
        );
        Check(firstPublished, "Initial broadcast publish must succeed.");

        ref readonly byte firstStateRef = ref MemoryMarshal.GetReference(state1);
        ref readonly ushort firstTimersRef = ref MemoryMarshal.GetReference(timers1);

        dash.Charges = 0;
        dash.Cooldown = 0;
        bool clearedBroadcast = PrepareSampleState(
            sync,
            toWho: -1,
            force: false,
            tick: 14u,
            active: false,
            charms,
            dash,
            ultCd: 0,
            out ReadOnlySpan<byte> clearedState,
            out ReadOnlySpan<ushort> clearedTimers
        );
        Check(
            clearedBroadcast
                && Unsafe.AreSame(in firstStateRef, in MemoryMarshal.GetReference(clearedState))
                && Unsafe.AreSame(in firstTimersRef, in MemoryMarshal.GetReference(clearedTimers)),
            "Cleared state transition must trigger broadcast publish reusing scratch buffers."
        );
        for (int i = 0; i < clearedState.Length; i++)
            Check(clearedState[i] == 0, $"Cleared stateScratch[{i}] retained stale value.");
        for (int i = 0; i < clearedTimers.Length; i++)
            Check(clearedTimers[i] == 0, $"Cleared timersScratch[{i}] retained stale value.");
    }

    private static bool PrepareSampleState(
        NaughtNetSyncState sync,
        int toWho,
        bool force,
        uint tick,
        bool active,
        NaughtCharmRuntime charms,
        NaughtDashState dash,
        int ultCd,
        out ReadOnlySpan<byte> state,
        out ReadOnlySpan<ushort> timers
    ) =>
        sync.TryPrepareStatePublish(
            toWho,
            force,
            tick,
            playerActive: active,
            inUltimate: active,
            domainActive: active,
            charms,
            slashedDream: active ? 7 : 0,
            overflowDream: active ? 2 : 0,
            dash,
            ultimateRecastCooldown: ultCd,
            domainCooldown: active ? Math.Max(0, ultCd - 60) : 0,
            domainHoldTimer: active ? Math.Max(0, ultCd - 90) : 0,
            out state,
            out timers
        );

    private static void TestNetSyncPayloadRoundTripAndReset()
    {
        var sync = new NaughtNetSyncState();
        var charms = new NaughtCharmRuntime();
        var dash = new NaughtDashState { Charges = 1, Cooldown = 25 };

        bool published = sync.TryPrepareStatePublish(
            toWho: -1,
            force: false,
            tick: 20u,
            playerActive: true,
            inUltimate: false,
            domainActive: true,
            charms,
            slashedDream: 5,
            overflowDream: 1,
            dash,
            ultimateRecastCooldown: 90,
            domainCooldown: 45,
            domainHoldTimer: 15,
            out ReadOnlySpan<byte> state,
            out ReadOnlySpan<ushort> timers
        );
        Check(published, "First publish before payload write must succeed.");

        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            sync.WritePlayerStatePayload(writer, 20u, 3u, 4u, state, timers);

        stream.Position = 0;
        Span<ushort> decodedTimers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
        NaughtNetSyncState.PlayerStatePacketData decoded;
        using (var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            decoded = NaughtNetSyncState.ReadPlayerStatePayload(reader, decodedTimers);

        Check(
            decoded.Revision == 1u
                && decoded.InputAck == 3u
                && decoded.DashAck == 4u
                && decoded.Flags == 5
                && decoded.Dream == 5
                && decoded.Overflow == 1
                && decoded.DashCharges == 1
                && decodedTimers[(int)NaughtNetSyncState.SyncTimer.DashCooldown] == 25
                && decodedTimers[(int)NaughtNetSyncState.SyncTimer.UltimateRecastCooldown] == 90
                && decodedTimers[(int)NaughtNetSyncState.SyncTimer.DomainCooldown] == 45
                && decodedTimers[(int)NaughtNetSyncState.SyncTimer.DomainHold] == 15,
            "PlayerState payload failed to round-trip scratch buffers."
        );

        sync.Reset();
        bool republishedAfterReset = sync.TryPrepareStatePublish(
            toWho: -1,
            force: false,
            tick: 21u,
            playerActive: true,
            inUltimate: false,
            domainActive: true,
            charms,
            slashedDream: 5,
            overflowDream: 1,
            dash,
            ultimateRecastCooldown: 90,
            domainCooldown: 45,
            domainHoldTimer: 15,
            out _,
            out _
        );
        Check(
            republishedAfterReset,
            "NaughtNetSyncState.Reset must clear baseline flags so next publish is dirty."
        );
    }

    private static readonly int TestNaughtItemType = ItemID.Count + 42;

    private static void TestUltLockedSlotClearedOnServerUltCompletion()
    {
        bool prevDedServ = Main.dedServ;
        int prevNetMode = Main.netMode;
        int prevNaughtItem = WeepProjectileKinds.NaughtItemType;
        try
        {
            Main.dedServ = true;
            Main.netMode = NetmodeID.Server;
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;

            var player = new Player
            {
                whoAmI = 0,
                active = true,
                selectedItem = 2,
            };
            player.inventory[2] = new Item { type = TestNaughtItemType, stack = 1 };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);

            naught.NetSync.ReplicaUltimate = false;
            naught.UltLockedSlot = 2;

            naught.ResetUltVisualAndCameraState(immediateCamera: false);
            Check(
                naught.UltLockedSlot == -1,
                "ResetUltVisualAndCameraState must clear ultLockedSlot on dedicated server."
            );

            naught.UltLockedSlot = 2;
            naught.PostUpdate();
            Check(
                naught.UltLockedSlot == -1,
                "PostUpdate must clear ultLockedSlot on dedicated server when not in ultimate."
            );
        }
        finally
        {
            Main.dedServ = prevDedServ;
            Main.netMode = prevNetMode;
            WeepProjectileKinds.NaughtItemType = prevNaughtItem;
        }
    }

    private static void TestUltLockedSlotClearedOnClientReplicaUltExit()
    {
        bool prevDedServ = Main.dedServ;
        int prevNetMode = Main.netMode;
        int prevMyPlayer = Main.myPlayer;
        int prevNaughtItem = WeepProjectileKinds.NaughtItemType;
        try
        {
            Main.dedServ = false;
            Main.netMode = NetmodeID.MultiplayerClient;
            Main.myPlayer = 0;
            WeepProjectileKinds.NaughtItemType = TestNaughtItemType;

            var player = new Player
            {
                whoAmI = 0,
                active = true,
                selectedItem = 3,
            };
            player.inventory[3] = new Item { type = TestNaughtItemType, stack = 1 };
            var naught = (NaughtPlayer)new NaughtPlayer().NewInstance(player);
            Span<ushort> zeroTimers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];

            var enterUlt = new NaughtNetSyncState.PlayerStatePacketData(
                Revision: 1u,
                LoadoutAck: 0u,
                InputAck: 0u,
                DashAck: 0u,
                Flags: 3,
                Loadout: new NaughtCharmRuntime.CharmLoadout(0, 0, 0),
                Dream: 0,
                Overflow: 0,
                DashCharges: 1
            );
            naught.ApplyReceivedPlayerState(session: 1u, in enterUlt, zeroTimers);
            Check(
                naught.NetSync.ReplicaUltimate && naught.UltLockedSlot == 3,
                "Client entering replica ultimate must lock ultLockedSlot to the held Naught slot."
            );

            var exitUlt = enterUlt with { Revision = 2u, Flags = 1 };
            naught.ApplyReceivedPlayerState(session: 1u, in exitUlt, zeroTimers);
            Check(
                !naught.NetSync.ReplicaUltimate && naught.UltLockedSlot == -1,
                "Client exiting replica ultimate via PlayerState must immediately clear ultLockedSlot."
            );
        }
        finally
        {
            Main.dedServ = prevDedServ;
            Main.netMode = prevNetMode;
            Main.myPlayer = prevMyPlayer;
            WeepProjectileKinds.NaughtItemType = prevNaughtItem;
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}
