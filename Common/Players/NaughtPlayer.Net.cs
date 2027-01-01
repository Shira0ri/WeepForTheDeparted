using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal uint NetworkSession => NetSync.NetworkSession;

    internal static void ResetNetworkSessions()
    {
        NaughtNetSyncState.ResetGlobalSessionCounter();
        foreach (Player player in Main.player)
            if (player != null && player.TryGetModPlayer<NaughtPlayer>(out var naught))
                naught.ResetNetworkState();
    }

    internal void EnsureSession() => NetSync.EnsureSession(WeepNet.Authority);

    internal bool MatchesSession(uint session) => NetSync.MatchesSession(session);

    internal bool MatchesActiveSession(uint session) =>
        Player is { active: true } && NetSync.MatchesSession(session);

    internal void HandleServerPlayerJoin()
    {
        if (Main.netMode != NetmodeID.Server)
            return;
        if (HasRedOniTrace)
            TryTriggerRedOniOpener(applyKnots: HasNaughtInInventory());
    }

    internal void WritePlayerRef(BinaryWriter writer)
    {
        writer.Write((byte)Player.whoAmI);
        writer.Write(NetSync.NetworkSession);
    }

    private void ResetNetworkState()
    {
        NetSync.Reset();
        Input.Reset();
        Charms.LastSentLoadout = null;
        Dash.ClearPreview();
    }

    internal void SetCharmPreference(int slot, string key)
    {
        if (Charms.SetPreference(slot, key, Main.netMode == NetmodeID.SinglePlayer))
            SendLoadout();
    }

    internal void SendLoadout()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer)
            return;

        if (!NetSync.TryBeginLoadoutSend(Charms, WeepNet.Tick, out uint sequence, out var payload))
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.LoadoutRequest);
        NaughtNetSyncState.WriteLoadoutRequest(packet, sequence, payload);
        packet.Send();
    }

    internal void ReceiveLoadout(BinaryReader r)
    {
        bool valid = NaughtNetSyncState.ReadLoadoutRequest(r, out uint sequence, out var value);
        if (
            !WeepNet.Complete(r)
            || !valid
            || !NetSync.TryValidateIncomingLoadout(sequence, value, Charms, WeepNet.Tick)
        )
            return;

        if (!IsInUltimate)
        {
            NetSync.AcceptLoadout(sequence, value, Charms, WeepNet.Tick);
            OverflowDream = Math.Min(OverflowDream, CurrentMaxOverflowDream);
        }

        PublishState(force: true);
    }

    public override void SyncPlayer(int toWho, int fromWho, bool newPlayer)
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
        {
            SendLoadout();
            return;
        }

        if (Main.netMode != NetmodeID.Server)
            return;

        PublishState(toWho, force: true);
        DomainNet.Send(Player.whoAmI, toWho);
        CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI)?.Publish(toWho);
    }

    public override void CopyClientState(ModPlayer targetCopy)
    {
        ArgumentNullException.ThrowIfNull(targetCopy);
        NaughtNetSyncState.CopyClientLoadoutPreference(Charms, ((NaughtPlayer)targetCopy).Charms);
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        ArgumentNullException.ThrowIfNull(clientPlayer);
        if (
            NetSync.ShouldSendClientLoadoutChanges(
                IsInUltimate,
                WeepNet.Tick,
                Charms,
                ((NaughtPlayer)clientPlayer).Charms
            )
        )
            SendLoadout();
    }

    internal void SendVitals(byte cause, int healAmount)
    {
        if (Main.netMode != NetmodeID.Server)
            return;

        EnsureSession();
        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.PlayerVitals);
        WritePlayerRef(packet);
        NetSync.WriteVitals(packet, WeepNet.Tick, Player.statLife, cause, healAmount);
        packet.Send(Player.whoAmI);
    }

    internal static void ReceiveVitals(BinaryReader r)
    {
        NaughtPlayer? naught = WeepNet.ReadPlayer(r, out uint session);
        var data = NaughtNetSyncState.ReadVitals(r);
        if (
            !WeepNet.Complete(r)
            || naught?.Player.whoAmI != Main.myPlayer
            || !naught.NetSync.TryAcceptVitals(session, in data)
        )
            return;

        naught.Player.statLife = Math.Min(data.Life, naught.Player.statLifeMax2);
        if (data.HealAmount > 0 && !Main.dedServ)
            naught.Player.HealEffect(data.HealAmount, broadcast: false);
    }

    internal void PublishState(int toWho = -1, bool force = false)
    {
        EnsureSession();
        uint tick = WeepNet.Tick;
        var extraHud = Debuffs.CaptureExtraHud(CrimsonKnotSystem.DebuffTick);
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
                out ReadOnlySpan<byte> state,
                out ReadOnlySpan<ushort> timers,
                extraHud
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
        if (!WeepNet.Complete(r) || naught == null)
            return;

        naught.ApplyReceivedPlayerState(session, in data, timers);
    }

    internal void ApplyReceivedPlayerState(
        uint session,
        in NaughtNetSyncState.PlayerStatePacketData data,
        ReadOnlySpan<ushort> timers
    )
    {
        if (!NetSync.CanAcceptPlayerState(session, in data))
            return;

        bool justFilled =
            MatchesSession(session)
            && SlashedDream < MaxSlashedDream
            && data.Dream == MaxSlashedDream;
        NetSync.NetworkSession = session;
        NetSync.StateRevision = data.Revision;
        if (Player.whoAmI == Main.myPlayer)
        {
            NetSync.LoadoutAcknowledgement = data.LoadoutAck;
            RebaseInputSequenceFromAck(data.InputAck);
        }
        bool inUltFlag = (data.Flags & 2) != 0;
        bool enteredUlt = !NetSync.ReplicaUltimate && inUltFlag;
        NetSync.ReplicaUltimate = inUltFlag;
        if (enteredUlt && Player.whoAmI == Main.myPlayer)
            UltLockedSlot = IsNaughtHeld ? Player.selectedItem : TrySelectNaughtHotbarSlot();
        else if (!inUltFlag)
            UltLockedSlot = -1;
        Charms.ApplyLoadout(data.Loadout);
        SlashedDream = data.Dream;
        OverflowDream = data.Overflow;
        DashCharges = data.DashCharges;
        ApplyReceivedTimers(timers, data.InputAck, data.DashAck);
        if (!Main.dedServ && justFilled && Player.whoAmI == Main.myPlayer)
            NaughtClientSync.PlaySlashedDreamFullSound(Player.Center);
    }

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
        Debuffs.ApplyExtraHud(NaughtNetSyncState.ReadExtraHudState(timers));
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
        Debuffs.TickReplicaTimers(frozen);
    }
}
