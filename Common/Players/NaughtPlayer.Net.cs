using System;
using System.Collections.Generic;
using System.IO;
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
    internal static IReadOnlyList<string[]> CharmOrderTable => NaughtCharmRuntime.CharmOrderTable;

    private static uint nextSession;
    internal uint NetworkSession { get; private set; }
    private uint stateRevision;
    private uint inputSequence,
        loadoutSequence,
        acceptedInput,
        acceptedDashSequence,
        acceptedLoadout,
        vitalsRevision;
    private uint lastInputTick,
        lastLoadoutTick,
        lastSentTick,
        lastStateTick,
        lastLoadoutSend,
        loadoutAcknowledgement;
    private byte edgesThisTick;
    private byte remoteButtons,
        localHeld;
    private Vector2 acceptedAim;
    private byte[]? lastState;
    private ushort[]? lastTimers;
    private bool replicaUltimate;

    internal static void ResetNetworkSessions()
    {
        nextSession = 0;
        foreach (Player player in Main.player)
            if (player != null && player.TryGetModPlayer<NaughtPlayer>(out var naught))
                naught.ResetNetworkState();
    }

    internal void EnsureSession()
    {
        if (NetworkSession == 0 && WeepNet.Authority)
            NetworkSession = ++nextSession;
    }

    internal bool MatchesSession(uint session) => session != 0 && NetworkSession == session;

    internal bool MatchesActiveSession(uint session) =>
        Player is { active: true } && MatchesSession(session);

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
        writer.Write(NetworkSession);
    }

    private void ResetNetworkState()
    {
        NetworkSession =
            stateRevision =
            inputSequence =
            loadoutSequence =
            acceptedInput =
            acceptedDashSequence =
            acceptedLoadout =
            vitalsRevision =
                0;
        lastInputTick =
            lastInputResyncTick =
            lastLoadoutTick =
            lastSentTick =
            lastStateTick =
            lastLoadoutSend =
            loadoutAcknowledgement =
                0;
        edgesThisTick = 0;
        hasInputResync = false;
        remoteButtons = localHeld = blockedHeld = 0;
        lastState = null;
        lastTimers = null;
        Charms.LastSentLoadout = null;
        replicaUltimate = false;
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

        NaughtCharmRuntime.CharmLoadout payload = Charms.PreferredLoadout ??=
            Charms.CaptureLoadout();
        uint now = WeepNet.Tick;
        if (lastLoadoutSend == now && Charms.LastSentLoadout == payload)
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.LoadoutRequest);
        packet.Write(++loadoutSequence);
        lastLoadoutSend = now;
        Charms.LastSentLoadout = payload;
        payload.Write(packet);
        packet.Send();
    }

    internal static bool ShouldAcceptLoadoutUpdate(
        uint sequence,
        uint acceptedLoadout,
        uint lastLoadoutTick,
        uint currentTick,
        bool sameAsCurrent
    ) =>
        WeepNet.Newer(sequence, acceptedLoadout)
        && !(acceptedLoadout != 0 && lastLoadoutTick == currentTick && sameAsCurrent);

    internal void ReceiveLoadout(BinaryReader r)
    {
        uint sequence = r.ReadUInt32();
        var value = NaughtCharmRuntime.CharmLoadout.Read(r);
        if (
            !WeepNet.Complete(r)
            || !value.Valid
            || !ShouldAcceptLoadoutUpdate(
                sequence,
                acceptedLoadout,
                lastLoadoutTick,
                WeepNet.Tick,
                value == Charms.CaptureLoadout()
            )
        )
            return;

        if (!IsInUltimate)
        {
            lastLoadoutTick = WeepNet.Tick;
            acceptedLoadout = sequence;
            Charms.ApplyUnlockedLoadout(value);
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
        ((NaughtPlayer)targetCopy).Charms.CopiedPreference = Charms.PreferredLoadout
            ?? Charms.CaptureLoadout();
    }

    public override void SendClientChanges(ModPlayer clientPlayer)
    {
        ArgumentNullException.ThrowIfNull(clientPlayer);
        if (
            loadoutSequence == 0
            || (
                !IsInUltimate
                && loadoutAcknowledgement != loadoutSequence
                && unchecked(WeepNet.Tick - lastLoadoutSend) >= 45
            )
            || (Charms.PreferredLoadout ?? Charms.CaptureLoadout())
                != ((NaughtPlayer)clientPlayer).Charms.CopiedPreference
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
        packet.Write(++vitalsRevision);
        packet.Write(WeepNet.Tick);
        packet.Write(Player.statLife);
        packet.Write(cause);
        packet.Write(healAmount);
        packet.Send(Player.whoAmI);
    }

    internal static void ReceiveVitals(BinaryReader r)
    {
        NaughtPlayer? naught = WeepNet.ReadPlayer(r, out uint session);
        uint revision = r.ReadUInt32();
        _ = r.ReadUInt32();
        int life = r.ReadInt32();
        byte cause = r.ReadByte();
        int heal = r.ReadInt32();
        if (
            !WeepNet.Complete(r)
            || naught?.Player.whoAmI != Main.myPlayer
            || !naught.MatchesSession(session)
            || !WeepNet.Newer(revision, naught.vitalsRevision)
            || life <= 0
            || cause is < 1 or > 3
            || heal < 0
        )
            return;

        naught.vitalsRevision = revision;
        naught.Player.statLife = Math.Min(life, naught.Player.statLifeMax2);
        if (heal > 0 && !Main.dedServ)
            naught.Player.HealEffect(heal, broadcast: false);
    }
}
