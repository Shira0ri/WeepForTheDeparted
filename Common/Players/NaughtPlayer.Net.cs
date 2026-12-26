using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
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
    internal static IReadOnlyList<string[]> CharmOrderTable => CharmOrder;

    private static readonly string[][] CharmOrder =
    [
        ["", "RedOni", "NamelessDecoy", "FleetingStep", "MirageWeft", "Rainleaf", "StillWater"],
        [
            "",
            "AbyssGrip",
            "BloodLotus",
            "ShadowMarionette",
            "WitheredRiver",
            "ShadowCrucible",
            "DepartedSiphon",
        ],
        [
            "",
            "ThunderCore",
            "KarmaSever",
            "VoidHorizon",
            "BladesongRain",
            "SynchronizedExecution",
            "EmancipatorWill",
        ],
    ];

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct Loadout(byte Soul, byte Tide, byte Ruin)
    {
        internal bool Valid => Soul <= 6 && Tide <= 6 && Ruin <= 6;

        internal void Write(BinaryWriter w)
        {
            w.Write(Soul);
            w.Write(Tide);
            w.Write(Ruin);
        }

        internal static Loadout Read(BinaryReader r) =>
            new(r.ReadByte(), r.ReadByte(), r.ReadByte());
    }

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
    private Loadout? preferredLoadout;
    private Loadout copiedPreference;
    private Loadout? lastSentLoadout;
    private byte[]? lastState;
    private ushort[]? lastTimers;
    private bool replicaUltimate;
    private bool redOniJoinOpenerPending;
    private (
        uint Sequence,
        uint Tick,
        Vector2 Start,
        Vector2 End,
        Vector2 Direction,
        Vector2 PreDashVelocity
    )? dashPreview;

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
        if (acceptedLoadout > 0)
        {
            if (HasRedOniTrace)
                TryTriggerRedOniOpener(applyKnots: HasNaughtInInventory());
            return;
        }
        redOniJoinOpenerPending = true;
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
        lastSentLoadout = null;
        replicaUltimate = false;
        redOniJoinOpenerPending = false;
        dashPreview = null;
    }

    private Loadout CaptureLoadout() =>
        new(
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[0], EquippedCharms[0])),
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[1], EquippedCharms[1])),
            (byte)Math.Max(0, Array.IndexOf(CharmOrder[2], EquippedCharms[2]))
        );

    private void ApplyLoadout(Loadout loadout)
    {
        EquippedCharms[0] = CharmOrder[0][loadout.Soul];
        EquippedCharms[1] = CharmOrder[1][loadout.Tide];
        EquippedCharms[2] = CharmOrder[2][loadout.Ruin];
    }

    public void EquipCharm(int slot, string key) => SetCharmPreference(slot, key);

    internal void SetCharmPreference(int slot, string key)
    {
        if (slot < 0 || slot >= 3)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
        {
            EquippedCharms[slot] = key;
            preferredLoadout = null;
            return;
        }

        Loadout value = preferredLoadout ?? CaptureLoadout();
        byte index = (byte)Math.Max(0, Array.IndexOf(CharmOrder[slot], key));
        preferredLoadout = slot switch
        {
            0 => value with { Soul = index },
            1 => value with { Tide = index },
            _ => value with { Ruin = index },
        };
        SendLoadout();
    }

    internal void SendLoadout()
    {
        if (Main.netMode != NetmodeID.MultiplayerClient || Player.whoAmI != Main.myPlayer)
            return;

        Loadout payload = preferredLoadout ??= CaptureLoadout();
        uint now = WeepNet.Tick;
        if (lastLoadoutSend == now && lastSentLoadout == payload)
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.LoadoutRequest);
        packet.Write(++loadoutSequence);
        lastLoadoutSend = now;
        lastSentLoadout = payload;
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
        var value = Loadout.Read(r);
        if (
            !WeepNet.Complete(r)
            || !value.Valid
            || !ShouldAcceptLoadoutUpdate(
                sequence,
                acceptedLoadout,
                lastLoadoutTick,
                WeepNet.Tick,
                value == CaptureLoadout()
            )
        )
            return;

        if (!IsInUltimate)
        {
            lastLoadoutTick = WeepNet.Tick;
            bool firstLoadout = acceptedLoadout == 0;
            acceptedLoadout = sequence;
            static byte Unlocked(int slot, byte index) =>
                index == 0 || NihilityProgression.IsCharmUnlocked(CharmOrder[slot][index])
                    ? index
                    : (byte)0;
            ApplyLoadout(
                new(Unlocked(0, value.Soul), Unlocked(1, value.Tide), Unlocked(2, value.Ruin))
            );
            OverflowDream = Math.Min(OverflowDream, CurrentMaxOverflowDream);
            if (firstLoadout && redOniJoinOpenerPending)
            {
                redOniJoinOpenerPending = false;
                if (HasRedOniTrace)
                    TryTriggerRedOniOpener(applyKnots: HasNaughtInInventory());
            }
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
        ((NaughtPlayer)targetCopy).copiedPreference = preferredLoadout ?? CaptureLoadout();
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
            || (preferredLoadout ?? CaptureLoadout())
                != ((NaughtPlayer)clientPlayer).copiedPreference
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
