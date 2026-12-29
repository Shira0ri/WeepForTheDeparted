using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned local/remote input sequencing, modal hold gating, edge latching, and aim state for NaughtPlayer.
/// Pure 0-cycle leaf with zero combat-peer SCC references.
/// </summary>
internal sealed class NaughtInputState
{
    internal const uint InputSequenceJumpLimit = 120;
    internal const uint InputResyncIdleTicks = 60;

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct RemoteInputDecision(
        bool Accepted,
        bool RequestResync,
        uint Sequence,
        byte Buttons,
        byte Edges
    );

    internal uint InputSequence { get; set; }
    internal uint AcceptedInput { get; private set; }
    internal uint AcceptedDashSequence { get; private set; }
    internal uint LastInputTick { get; set; }
    internal uint LastSentTick { get; set; }
    internal uint LastInputResyncTick { get; set; }
    internal bool HasInputResync { get; set; }
    internal byte RemoteButtons { get; private set; }
    internal byte LocalHeld { get; set; }

    private byte blockedHeld;
    private byte edgesThisTick;
    private Vector2 acceptedAim;

    internal static bool IsNewerSequence(uint a, uint b) =>
        a != b && unchecked(a - b) < 0x80000000u;

    internal static bool IsLocalWorldInputBlocked =>
        !Main.dedServ && ChrysosUltInput.IsWorldInputBlocked();

    internal static byte SamplePhysicalHeld() =>
        (byte)(
            (Main.mouseLeft ? 1 : 0)
            | (ChrysosKeybinds.UltKeybind?.Current == true ? 2 : 0)
            | (Main.mouseRight ? 4 : 0)
        );

    internal void Reset()
    {
        InputSequence = 0;
        AcceptedInput = 0;
        AcceptedDashSequence = 0;
        LastInputTick = 0;
        LastSentTick = 0;
        LastInputResyncTick = 0;
        HasInputResync = false;
        edgesThisTick = 0;
        RemoteButtons = 0;
        LocalHeld = 0;
        blockedHeld = 0;
        acceptedAim = Vector2.Zero;
    }

    internal void AdmitLocalInput(bool blocked, byte physicalHeld, ref byte held, ref byte edges)
    {
        blockedHeld &= physicalHeld;
        if (blocked)
        {
            blockedHeld |= physicalHeld;
            held = edges = 0;
            return;
        }

        held &= (byte)~blockedHeld;
        if ((blockedHeld & 1) != 0)
            edges &= unchecked((byte)~4);
        if ((blockedHeld & 2) != 0)
            edges &= unchecked((byte)~32);
        if ((blockedHeld & 4) != 0)
            edges &= unchecked((byte)~8);
    }

    internal uint NextInputSequence()
    {
        InputSequence = InputSequence == uint.MaxValue ? 1u : InputSequence + 1u;
        return InputSequence;
    }

    internal bool ShouldForceInputResync(uint now)
    {
        if (HasInputResync && unchecked(now - LastInputResyncTick) < 30)
            return false;

        HasInputResync = true;
        LastInputResyncTick = now;
        return true;
    }

    internal bool RebaseFromAck(uint inputAck)
    {
        if (inputAck == 0)
            return false;

        bool tooFarAhead =
            IsNewerSequence(InputSequence, inputAck)
            && unchecked(InputSequence - inputAck) > InputSequenceJumpLimit;
        bool behindServer = IsNewerSequence(inputAck, InputSequence);
        if (!tooFarAhead && !behindServer)
            return false;

        InputSequence = inputAck;
        return true;
    }

    internal RemoteInputDecision AcceptRemoteInput(
        uint sequence,
        byte buttons,
        Vector2 aim,
        Vector2 mountedCenter,
        uint currentTick,
        bool isServer
    )
    {
        if (buttons > 127 || !IsNewerSequence(sequence, AcceptedInput))
            return default;

        if (
            AcceptedInput != 0
            && unchecked(sequence - AcceptedInput) > InputSequenceJumpLimit
            && unchecked(currentTick - LastInputTick) < InputResyncIdleTicks
        )
        {
            return new RemoteInputDecision(
                Accepted: false,
                RequestResync: isServer && ShouldForceInputResync(currentTick),
                Sequence: 0,
                Buttons: 0,
                Edges: 0
            );
        }

        if (
            LastInputTick == currentTick
            && AcceptedInput != 0
            && (buttons & 124) == 0
            && (buttons & 3) == (RemoteButtons & 3)
        )
            return default;

        if (LastInputTick != currentTick)
            edgesThisTick = 0;
        byte edges = (byte)(buttons & 124 & ~edgesThisTick);
        edgesThisTick |= edges;
        byte filteredButtons = (byte)((buttons & 3) | edges);
        AcceptedInput = sequence;
        LastInputTick = currentTick;
        RemoteButtons = (byte)((RemoteButtons & 32) | (filteredButtons & 35));
        var delta = Vector2.Clamp(aim - mountedCenter, new Vector2(-5600f), new Vector2(5600f));
        acceptedAim = mountedCenter + delta;

        return new RemoteInputDecision(
            Accepted: true,
            RequestResync: false,
            Sequence: sequence,
            Buttons: filteredButtons,
            Edges: edges
        );
    }

    internal void ClearRemoteUltimateEdge() => RemoteButtons &= 3;

    internal void MarkDashAccepted(uint sequence) => AcceptedDashSequence = sequence;

    internal bool HasFreshInput(uint currentTick) =>
        unchecked(currentTick - LastInputTick) <= 30 && AcceptedInput != 0;

    internal bool IsSwingHeld(Player player, uint currentTick) =>
        Main.netMode == NetmodeID.SinglePlayer
            ? !IsLocalWorldInputBlocked && (blockedHeld & 1) == 0 && player.channel
            : HasFreshInput(currentTick) && (RemoteButtons & 1) != 0;

    internal bool IsUltimateHeld(uint currentTick) =>
        Main.netMode == NetmodeID.SinglePlayer
            ? !IsLocalWorldInputBlocked
                && (blockedHeld & 2) == 0
                && ChrysosKeybinds.UltKeybind?.Current == true
            : HasFreshInput(currentTick) && (RemoteButtons & 2) != 0;

    internal bool ConsumeUltimatePress(uint currentTick)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            return !IsLocalWorldInputBlocked
                && (blockedHeld & 2) == 0
                && ChrysosKeybinds.UltKeybind?.JustPressed == true;

        bool pressed = HasFreshInput(currentTick) && (RemoteButtons & 32) != 0;
        RemoteButtons &= 3;
        return pressed;
    }

    internal Vector2 GetAimWorld(Player player, uint currentTick)
    {
        if (Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ)
            return Main.MouseWorld;

        return HasFreshInput(currentTick)
            ? acceptedAim
            : player.MountedCenter + Vector2.UnitX * player.direction * 160f;
    }
}
