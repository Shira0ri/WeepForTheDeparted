using System;
using System.Collections.Generic;
using System.IO;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    internal static IReadOnlyList<string[]> CharmOrderTable => NaughtCharmRuntime.CharmOrderTable;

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

    public void EquipCharm(int slot, string key) => SetCharmPreference(slot, key);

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

    internal static bool ShouldAcceptLoadoutUpdate(
        uint sequence,
        uint acceptedLoadout,
        uint lastLoadoutTick,
        uint currentTick,
        bool sameAsCurrent
    ) =>
        NaughtNetSyncState.ShouldAcceptLoadoutUpdate(
            sequence,
            acceptedLoadout,
            lastLoadoutTick,
            currentTick,
            sameAsCurrent
        );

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
}
