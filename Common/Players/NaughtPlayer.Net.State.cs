using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal void PublishState(int toWho = -1, bool force = false)
    {
        EnsureSession();
        uint tick = WeepNet.Tick;
        if (
            !NetSync.TryPrepareStatePublish(
                toWho,
                force,
                tick,
                Player.active,
                IsInUltimate,
                DomainNet.IsActive(Player.whoAmI),
                Charms,
                SlashedDream,
                OverflowDream,
                Dash,
                UltimateRecastCooldown,
                DomainCooldown,
                DomainHoldTimer,
                out byte[] state,
                out ushort[] timers
            )
        )
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.PlayerState);
        WritePlayerRef(packet);
        NetSync.WritePlayerStatePayload(
            packet,
            tick,
            Input.AcceptedInput,
            Input.AcceptedDashSequence,
            state,
            timers
        );
        packet.Send(toWho);
    }

    internal static void ReceivePlayerState(BinaryReader r)
    {
        NaughtPlayer? naught = WeepNet.ReadPlayer(r, out uint session);
        Span<ushort> timers = stackalloc ushort[(int)NaughtNetSyncState.SyncTimer.Count];
        var data = NaughtNetSyncState.ReadPlayerStatePayload(r, timers);
        if (
            !WeepNet.Complete(r)
            || naught == null
            || !naught.NetSync.CanAcceptPlayerState(session, in data)
        )
            return;

        bool justFilled =
            naught.MatchesSession(session)
            && naught.SlashedDream < MaxSlashedDream
            && data.Dream == MaxSlashedDream;
        naught.NetSync.NetworkSession = session;
        naught.NetSync.StateRevision = data.Revision;
        if (naught.Player.whoAmI == Main.myPlayer)
        {
            naught.NetSync.LoadoutAcknowledgement = data.LoadoutAck;
            naught.RebaseInputSequenceFromAck(data.InputAck);
        }
        bool enteredUlt = !naught.NetSync.ReplicaUltimate && (data.Flags & 2) != 0;
        naught.NetSync.ReplicaUltimate = (data.Flags & 2) != 0;
        if (enteredUlt && naught.Player.whoAmI == Main.myPlayer)
            naught.ultLockedSlot = naught.IsNaughtHeld
                ? naught.Player.selectedItem
                : naught.TrySelectNaughtHotbarSlot();
        naught.Charms.ApplyLoadout(data.Loadout);
        naught.SlashedDream = data.Dream;
        naught.OverflowDream = data.Overflow;
        naught.DashCharges = data.DashCharges;
        naught.ApplyReceivedTimers(timers, data.InputAck, data.DashAck);
        if (!Main.dedServ && justFilled && naught.Player.whoAmI == Main.myPlayer)
            NaughtClientSync.PlaySlashedDreamFullSound(naught.Player.Center);
    }

    internal static bool ShouldRollbackDashPreview(
        uint inputAck,
        uint dashAck,
        uint previewSequence
    ) => NaughtDashState.ShouldRollbackPreview(inputAck, dashAck, previewSequence);

    private void ApplyReceivedTimers(ReadOnlySpan<ushort> timers, uint inputAck, uint dashAck)
    {
        int ultRecast = UltimateRecastCooldown;
        NaughtNetSyncState.ApplyReceivedTimers(
            timers,
            inputAck,
            dashAck,
            Dash,
            Charms,
            ref ultRecast,
            ref DomainCooldown,
            ref DomainHoldTimer,
            out bool rolledBackDash,
            out Vector2 restoredPos,
            out Vector2 restoredVel
        );
        UltimateRecastCooldown = ultRecast;
        if (rolledBackDash)
        {
            Player.position = restoredPos;
            Player.velocity = restoredVel;
        }
    }

    private void TickReplicaTimers()
    {
        bool frozen = NihilityTimeStopSystem.IsFrozen;
        bool alive = Player.active && !Player.dead && !Player.ghost;
        bool needUlt =
            DomainHoldTimer > 0
            || (
                !frozen
                && (
                    DomainCooldown > 0
                    || (alive && EmancipatorCritBuffTimer > 0 && HasEmancipatorWill)
                    || (alive && SiphonMoveSpeedTimer > 0 && HasDepartedSiphon)
                )
            );
        bool inUltimate = needUlt && IsInUltimate;

        if (!frozen)
        {
            Dash.TickReplica(frozen: false);
            if (ChrysosDebug.NoAbilityCooldowns)
                DomainCooldown = 0;
            else if (DomainCooldown > 0 && !inUltimate && !DomainNet.IsFullActive(Player.whoAmI))
                DomainCooldown--;
            if (ChrysosDebug.NoAbilityCooldowns)
                UltimateRecastCooldown = 0;
            else if (UltimateRecastCooldown > 0)
                UltimateRecastCooldown--;
        }

        if (DomainHoldTimer > 0 && !inUltimate)
            DomainHoldTimer--;

        Charms.TickReplicaTimers(alive, frozen, inUltimate, HasEidolon2, IsNaughtActive);
    }
}
