using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned multiplayer player-state/loadout/vitals synchronization state and binary codec for NaughtPlayer.
/// Pure 0-cycle leaf with zero combat-peer SCC references.
/// </summary>
internal sealed class NaughtNetSyncState
{
    internal const int MaxSyncedDashCharges = 10;

    internal enum SyncTimer
    {
        DashCooldown = 0,
        UltimateRecastCooldown = 1,
        FleetingStepDreamCooldown = 2,
        VoidPhasingTimer = 3,
        VoidPhasingCooldown = 4,
        StillWaterFocus = 5,
        ThunderCoreBuff = 6,
        EmancipatorCritBuff = 7,
        SiphonMoveSpeed = 8,
        E2CombatActivity = 9,
        E2PassiveDream = 10,
        DashRecastCooldown = 11,
        DashRecastWindow = 12,
        DomainCooldown = 13,
        DomainHold = 14,
        FleetingStepSlow = 15,
        MarionetteCycle = 16,
        SelfDebuffGlobalCooldown = 17,
        AlliedDebuffGlobalCooldown = 18,
        MirageWeftCooldown = 19,
        LastHitReadyDebuffs = 20,
        Count = 21,
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ExtraHudSyncState(
        int SelfDebuffGlobalCd,
        int AlliedDebuffGlobalCd,
        int MirageWeftCd,
        int LastHitReadyDebuffs
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct PlayerStatePacketData(
        uint Revision,
        uint LoadoutAck,
        uint InputAck,
        uint DashAck,
        byte Flags,
        NaughtCharmRuntime.CharmLoadout Loadout,
        byte Dream,
        byte Overflow,
        byte DashCharges
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct VitalsPacketData(
        uint Revision,
        int Life,
        byte Cause,
        int HealAmount
    );

    private const int StateByteCount = 7;

    private static uint nextSession;

    internal uint NetworkSession { get; set; }
    internal uint StateRevision { get; set; }
    internal uint LoadoutSequence { get; private set; }
    internal uint AcceptedLoadout { get; private set; }
    internal uint LoadoutAcknowledgement { get; set; }
    internal uint LastLoadoutTick { get; private set; }
    internal uint LastLoadoutSend { get; private set; }
    internal uint LastStateTick { get; private set; }
    internal uint VitalsRevision { get; set; }
    internal bool ReplicaUltimate { get; set; }

    private readonly byte[] stateScratch = new byte[StateByteCount];
    private readonly byte[] lastState = new byte[StateByteCount];
    private readonly ushort[] timersScratch = new ushort[(int)SyncTimer.Count];
    private readonly ushort[] lastTimers = new ushort[(int)SyncTimer.Count];
    private bool hasLastState;
    private bool hasLastTimers;

    internal static void ResetGlobalSessionCounter() => nextSession = 0;

    internal static bool Newer(uint value, uint previous) => unchecked((int)(value - previous)) > 0;

    internal void EnsureSession(bool authority)
    {
        if (NetworkSession == 0 && authority)
            NetworkSession = ++nextSession;
    }

    internal bool MatchesSession(uint session) => session != 0 && NetworkSession == session;

    internal void Reset()
    {
        NetworkSession = 0;
        StateRevision = 0;
        LoadoutSequence = 0;
        AcceptedLoadout = 0;
        LoadoutAcknowledgement = 0;
        LastLoadoutTick = 0;
        LastLoadoutSend = 0;
        LastStateTick = 0;
        VitalsRevision = 0;
        hasLastState = false;
        hasLastTimers = false;
        Array.Clear(stateScratch);
        Array.Clear(lastState);
        Array.Clear(timersScratch);
        Array.Clear(lastTimers);
        ReplicaUltimate = false;
    }

    internal bool TryBeginLoadoutSend(
        NaughtCharmRuntime charms,
        uint now,
        out uint sequence,
        out NaughtCharmRuntime.CharmLoadout payload
    )
    {
        payload = charms.PreferredLoadout ??= charms.CaptureLoadout();
        if (LastLoadoutSend == now && charms.LastSentLoadout == payload)
        {
            sequence = 0;
            return false;
        }

        sequence = ++LoadoutSequence;
        LastLoadoutSend = now;
        charms.LastSentLoadout = payload;
        return true;
    }

    internal static void WriteLoadoutRequest(
        BinaryWriter writer,
        uint sequence,
        NaughtCharmRuntime.CharmLoadout payload
    )
    {
        writer.Write(sequence);
        payload.Write(writer);
    }

    internal static bool ReadLoadoutRequest(
        BinaryReader reader,
        out uint sequence,
        out NaughtCharmRuntime.CharmLoadout payload
    )
    {
        sequence = reader.ReadUInt32();
        payload = NaughtCharmRuntime.CharmLoadout.Read(reader);
        return payload.Valid;
    }

    internal static bool ShouldAcceptLoadoutUpdate(
        uint sequence,
        uint acceptedLoadout,
        uint lastLoadoutTick,
        uint currentTick,
        bool sameAsCurrent
    ) =>
        Newer(sequence, acceptedLoadout)
        && !(acceptedLoadout != 0 && lastLoadoutTick == currentTick && sameAsCurrent);

    internal bool TryValidateIncomingLoadout(
        uint sequence,
        NaughtCharmRuntime.CharmLoadout value,
        NaughtCharmRuntime charms,
        uint currentTick
    ) =>
        value.Valid
        && ShouldAcceptLoadoutUpdate(
            sequence,
            AcceptedLoadout,
            LastLoadoutTick,
            currentTick,
            value == charms.CaptureLoadout()
        );

    internal void AcceptLoadout(
        uint sequence,
        NaughtCharmRuntime.CharmLoadout value,
        NaughtCharmRuntime charms,
        uint currentTick
    )
    {
        LastLoadoutTick = currentTick;
        AcceptedLoadout = sequence;
        charms.ApplyUnlockedLoadout(value);
    }

    internal bool ShouldSendClientLoadoutChanges(
        bool inUltimate,
        uint now,
        NaughtCharmRuntime localCharms,
        NaughtCharmRuntime clientCopyCharms
    ) =>
        LoadoutSequence == 0
        || (
            !inUltimate
            && LoadoutAcknowledgement != LoadoutSequence
            && unchecked(now - LastLoadoutSend) >= 45
        )
        || (localCharms.PreferredLoadout ?? localCharms.CaptureLoadout())
            != clientCopyCharms.CopiedPreference;

    internal static void CopyClientLoadoutPreference(
        NaughtCharmRuntime source,
        NaughtCharmRuntime target
    ) => target.CopiedPreference = source.PreferredLoadout ?? source.CaptureLoadout();

    internal void WriteVitals(
        BinaryWriter writer,
        uint tick,
        int statLife,
        byte cause,
        int healAmount
    )
    {
        writer.Write(++VitalsRevision);
        writer.Write(tick);
        writer.Write(statLife);
        writer.Write(cause);
        writer.Write(healAmount);
    }

    internal static VitalsPacketData ReadVitals(BinaryReader reader)
    {
        uint revision = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        int life = reader.ReadInt32();
        byte cause = reader.ReadByte();
        int heal = reader.ReadInt32();
        return new VitalsPacketData(revision, life, cause, heal);
    }

    internal bool TryAcceptVitals(uint session, in VitalsPacketData data)
    {
        if (
            !MatchesSession(session)
            || !Newer(data.Revision, VitalsRevision)
            || data.Life <= 0
            || data.Cause is < 1 or > 3
            || data.HealAmount < 0
        )
            return false;

        VitalsRevision = data.Revision;
        return true;
    }

    internal static bool IsCountUpTimer(SyncTimer timer) =>
        timer is SyncTimer.StillWaterFocus or SyncTimer.E2PassiveDream or SyncTimer.MarionetteCycle;

    internal static bool IsDiscreteValue(SyncTimer timer) => timer is SyncTimer.LastHitReadyDebuffs;

    internal static ushort ClampTimer(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    internal static void CaptureTimers(
        Span<ushort> destination,
        NaughtDashState dash,
        NaughtCharmRuntime charms,
        int ultimateRecastCooldown,
        int domainCooldown,
        int domainHoldTimer,
        ExtraHudSyncState extra = default
    )
    {
        destination[(int)SyncTimer.DashCooldown] = ClampTimer(dash.Cooldown);
        destination[(int)SyncTimer.UltimateRecastCooldown] = ClampTimer(ultimateRecastCooldown);
        destination[(int)SyncTimer.FleetingStepDreamCooldown] = ClampTimer(
            charms.FleetingStepDreamCooldown
        );
        destination[(int)SyncTimer.VoidPhasingTimer] = ClampTimer(charms.VoidPhasingTimer);
        destination[(int)SyncTimer.VoidPhasingCooldown] = ClampTimer(charms.VoidPhasingCooldown);
        destination[(int)SyncTimer.StillWaterFocus] = ClampTimer(charms.StillWaterFocusTimer);
        destination[(int)SyncTimer.ThunderCoreBuff] = ClampTimer(charms.ThunderCoreBuffTimer);
        destination[(int)SyncTimer.EmancipatorCritBuff] = ClampTimer(
            charms.EmancipatorCritBuffTimer
        );
        destination[(int)SyncTimer.SiphonMoveSpeed] = ClampTimer(charms.SiphonMoveSpeedTimer);
        destination[(int)SyncTimer.E2CombatActivity] = ClampTimer(charms.E2CombatActivityTimer);
        destination[(int)SyncTimer.E2PassiveDream] = ClampTimer(charms.E2PassiveDreamTimer);
        destination[(int)SyncTimer.DashRecastCooldown] = ClampTimer(dash.RecastCooldown);
        destination[(int)SyncTimer.DashRecastWindow] = ClampTimer(dash.RecastWindow);
        destination[(int)SyncTimer.DomainCooldown] = ClampTimer(domainCooldown);
        destination[(int)SyncTimer.DomainHold] = ClampTimer(domainHoldTimer);
        destination[(int)SyncTimer.FleetingStepSlow] = ClampTimer(charms.FleetingStepSlowTimer);
        destination[(int)SyncTimer.MarionetteCycle] = ClampTimer(charms.MarionetteCycleTimer);
        destination[(int)SyncTimer.SelfDebuffGlobalCooldown] = ClampTimer(extra.SelfDebuffGlobalCd);
        destination[(int)SyncTimer.AlliedDebuffGlobalCooldown] = ClampTimer(
            extra.AlliedDebuffGlobalCd
        );
        destination[(int)SyncTimer.MirageWeftCooldown] = ClampTimer(extra.MirageWeftCd);
        destination[(int)SyncTimer.LastHitReadyDebuffs] = ClampTimer(extra.LastHitReadyDebuffs);
    }

    internal static ExtraHudSyncState ReadExtraHudState(ReadOnlySpan<ushort> timers) =>
        new(
            timers[(int)SyncTimer.SelfDebuffGlobalCooldown],
            timers[(int)SyncTimer.AlliedDebuffGlobalCooldown],
            timers[(int)SyncTimer.MirageWeftCooldown],
            timers[(int)SyncTimer.LastHitReadyDebuffs]
        );

    internal bool TryPrepareStatePublish(
        int toWho,
        bool force,
        uint tick,
        bool playerActive,
        bool inUltimate,
        bool domainActive,
        NaughtCharmRuntime charms,
        int slashedDream,
        int overflowDream,
        NaughtDashState dash,
        int ultimateRecastCooldown,
        int domainCooldown,
        int domainHoldTimer,
        out ReadOnlySpan<byte> state,
        out ReadOnlySpan<ushort> timers,
        ExtraHudSyncState extra = default
    )
    {
        NaughtCharmRuntime.CharmLoadout loadout = charms.CaptureLoadout();
        stateScratch[0] = (byte)(
            (playerActive ? 1 : 0)
            | (inUltimate ? 2 : 0)
            | (domainActive ? 4 : 0)
            | (charms.RedOniKnotPrimed ? 8 : 0)
        );
        stateScratch[1] = loadout.Soul;
        stateScratch[2] = loadout.Tide;
        stateScratch[3] = loadout.Ruin;
        stateScratch[4] = (byte)slashedDream;
        stateScratch[5] = (byte)overflowDream;
        stateScratch[6] = (byte)Math.Clamp(dash.Charges, 0, MaxSyncedDashCharges);
        CaptureTimers(
            timersScratch,
            dash,
            charms,
            ultimateRecastCooldown,
            domainCooldown,
            domainHoldTimer,
            extra
        );

        bool dirty = !hasLastState || !stateScratch.AsSpan().SequenceEqual(lastState);
        bool ticking = false;
        for (int i = 0; i < timersScratch.Length; i++)
        {
            var kind = (SyncTimer)i;
            bool discrete = IsDiscreteValue(kind);
            if (!discrete)
                ticking |= timersScratch[i] != 0;
            bool countUp = IsCountUpTimer(kind);
            bool changed;
            if (discrete)
                changed = timersScratch[i] != lastTimers[i];
            else
                changed =
                    (timersScratch[i] == 0) != (lastTimers[i] == 0)
                    || (
                        countUp
                            ? timersScratch[i] < lastTimers[i]
                            : timersScratch[i] > lastTimers[i] + 1
                    );
            dirty |= !hasLastTimers || changed;
        }

        if (toWho < 0)
        {
            timersScratch.CopyTo(lastTimers, 0);
            hasLastTimers = true;
        }
        if (!force && !dirty && (!ticking || unchecked(tick - LastStateTick) < 60))
        {
            state = default;
            timers = default;
            return false;
        }

        if (toWho < 0)
        {
            stateScratch.CopyTo(lastState, 0);
            hasLastState = true;
            LastStateTick = tick;
        }
        state = stateScratch;
        timers = timersScratch;
        return true;
    }

    internal void WritePlayerStatePayload(
        BinaryWriter writer,
        uint tick,
        uint acceptedInput,
        uint acceptedDashSequence,
        ReadOnlySpan<byte> state,
        ReadOnlySpan<ushort> timers
    )
    {
        writer.Write(++StateRevision);
        writer.Write(tick);
        writer.Write(AcceptedLoadout);
        writer.Write(acceptedInput);
        writer.Write(acceptedDashSequence);
        writer.Write(state);
        foreach (ushort timer in timers)
            writer.Write(timer);
    }

    internal static PlayerStatePacketData ReadPlayerStatePayload(
        BinaryReader reader,
        Span<ushort> timers
    )
    {
        uint revision = reader.ReadUInt32();
        _ = reader.ReadUInt32();
        uint loadoutAck = reader.ReadUInt32();
        uint inputAck = reader.ReadUInt32();
        uint dashAck = reader.ReadUInt32();
        byte flags = reader.ReadByte();
        var loadout = NaughtCharmRuntime.CharmLoadout.Read(reader);
        byte dream = reader.ReadByte();
        byte overflow = reader.ReadByte();
        byte dashCharges = reader.ReadByte();
        for (int i = 0; i < timers.Length; i++)
            timers[i] = reader.ReadUInt16();

        return new PlayerStatePacketData(
            revision,
            loadoutAck,
            inputAck,
            dashAck,
            flags,
            loadout,
            dream,
            overflow,
            dashCharges
        );
    }

    internal bool CanAcceptPlayerState(uint session, in PlayerStatePacketData data) =>
        session != 0
        && data.Flags <= 15
        && data.Loadout.Valid
        && data.Dream <= WeepBalance.MaxSlashedDream
        && data.Overflow <= WeepBalance.E5MaxOverflowDream
        && data.DashCharges <= MaxSyncedDashCharges
        && (
            NetworkSession == session
                ? Newer(data.Revision, StateRevision)
                : NetworkSession == 0 || Newer(session, NetworkSession)
        );

    internal static void ApplyReceivedTimers(
        ReadOnlySpan<ushort> timers,
        uint inputAck,
        uint dashAck,
        NaughtDashState dash,
        NaughtCharmRuntime charms,
        ref int ultimateRecastCooldown,
        ref int domainCooldown,
        ref int domainHoldTimer,
        out bool rolledBackDash,
        out Vector2 restoredPos,
        out Vector2 restoredVel
    )
    {
        dash.Cooldown = timers[(int)SyncTimer.DashCooldown];
        rolledBackDash = dash.TryRollbackRejectedPreview(
            inputAck,
            dashAck,
            out restoredPos,
            out restoredVel
        );
        ultimateRecastCooldown = timers[(int)SyncTimer.UltimateRecastCooldown];
        charms.FleetingStepDreamCooldown = timers[(int)SyncTimer.FleetingStepDreamCooldown];
        charms.VoidPhasingTimer = timers[(int)SyncTimer.VoidPhasingTimer];
        charms.VoidPhasingCooldown = timers[(int)SyncTimer.VoidPhasingCooldown];
        if (charms.VoidPhasingTimer > 0 || charms.VoidPhasingCooldown > 0)
            charms.ClientRainleafGraceTicks = 0;
        charms.StillWaterFocusTimer = timers[(int)SyncTimer.StillWaterFocus];
        charms.ThunderCoreBuffTimer = timers[(int)SyncTimer.ThunderCoreBuff];
        charms.EmancipatorCritBuffTimer = timers[(int)SyncTimer.EmancipatorCritBuff];
        charms.SiphonMoveSpeedTimer = timers[(int)SyncTimer.SiphonMoveSpeed];
        charms.E2CombatActivityTimer = timers[(int)SyncTimer.E2CombatActivity];
        charms.E2PassiveDreamTimer = timers[(int)SyncTimer.E2PassiveDream];
        dash.RecastCooldown = timers[(int)SyncTimer.DashRecastCooldown];
        dash.RecastWindow = timers[(int)SyncTimer.DashRecastWindow];
        domainCooldown = timers[(int)SyncTimer.DomainCooldown];
        domainHoldTimer = timers[(int)SyncTimer.DomainHold];
        charms.FleetingStepSlowTimer = timers[(int)SyncTimer.FleetingStepSlow];
        charms.MarionetteCycleTimer = timers[(int)SyncTimer.MarionetteCycle];
    }
}
