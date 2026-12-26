using System;
using System.IO;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    private enum SyncTimer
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
        Count = 16,
    }

    private static bool IsCountUpTimer(SyncTimer timer) =>
        timer is SyncTimer.StillWaterFocus or SyncTimer.E2PassiveDream;

    private ushort[] CaptureTimers() =>
        [
            Timer(DashCooldown),
            Timer(UltimateRecastCooldown),
            Timer(FleetingStepDreamCooldown),
            Timer(VoidPhasingTimer),
            Timer(VoidPhasingCooldown),
            Timer(StillWaterFocusTimer),
            Timer(ThunderCoreBuffTimer),
            Timer(EmancipatorCritBuffTimer),
            Timer(SiphonMoveSpeedTimer),
            Timer(e2CombatActivityTimer),
            Timer(e2PassiveDreamTimer),
            Timer(DashRecastCooldown),
            Timer(DashRecastWindow),
            Timer(DomainCooldown),
            Timer(DomainHoldTimer),
            Timer(FleetingStepSlowTimer),
        ];

    private static ushort Timer(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    internal void PublishState(int toWho = -1, bool force = false)
    {
        EnsureSession();
        uint tick = WeepNet.Tick;
        Loadout loadout = CaptureLoadout();
        byte[] state =
        [
            (byte)(
                (Player.active ? 1 : 0)
                | (IsInUltimate ? 2 : 0)
                | (DomainNet.IsActive(Player.whoAmI) ? 4 : 0)
            ),
            loadout.Soul,
            loadout.Tide,
            loadout.Ruin,
            (byte)SlashedDream,
            (byte)OverflowDream,
            (byte)Math.Clamp(DashCharges, 0, 10),
        ];
        ushort[] timers = CaptureTimers();
        bool dirty = lastState == null || !state.AsSpan().SequenceEqual(lastState);
        bool ticking = false;
        for (int i = 0; i < timers.Length; i++)
        {
            ticking |= timers[i] != 0;
            bool countUp = IsCountUpTimer((SyncTimer)i);
            dirty |=
                lastTimers == null
                || (timers[i] == 0) != (lastTimers[i] == 0)
                || (countUp ? timers[i] < lastTimers[i] : timers[i] > lastTimers[i] + 1);
        }

        if (toWho < 0)
            lastTimers = timers;
        if (!force && !dirty && (!ticking || unchecked(tick - lastStateTick) < 60))
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.PlayerState);
        WritePlayerRef(packet);
        packet.Write(++stateRevision);
        packet.Write(tick);
        packet.Write(acceptedLoadout);
        packet.Write(acceptedInput);
        packet.Write(state);
        foreach (ushort timer in timers)
            packet.Write(timer);
        packet.Send(toWho);
        if (toWho < 0)
        {
            lastState = state;
            lastStateTick = tick;
        }
    }

    internal static void ReceivePlayerState(BinaryReader r)
    {
        NaughtPlayer? naught = WeepNet.ReadPlayer(r, out uint session);
        uint revision = r.ReadUInt32();
        _ = r.ReadUInt32();
        uint loadoutAck = r.ReadUInt32();
        uint inputAck = r.ReadUInt32();
        byte flags = r.ReadByte();
        var loadout = Loadout.Read(r);
        byte dream = r.ReadByte(),
            overflow = r.ReadByte(),
            dashCharges = r.ReadByte();
        Span<ushort> timers = stackalloc ushort[(int)SyncTimer.Count];
        for (int i = 0; i < timers.Length; i++)
            timers[i] = r.ReadUInt16();

        if (
            !WeepNet.Complete(r)
            || naught == null
            || flags > 7
            || !loadout.Valid
            || dream > 9
            || overflow > 5
            || dashCharges > 10
            || (
                naught.NetworkSession == session
                    ? !WeepNet.Newer(revision, naught.stateRevision)
                    : naught.NetworkSession != 0 && !WeepNet.Newer(session, naught.NetworkSession)
            )
        )
            return;

        bool justFilled =
            naught.MatchesSession(session)
            && naught.SlashedDream < MaxSlashedDream
            && dream == MaxSlashedDream;
        naught.NetworkSession = session;
        naught.stateRevision = revision;
        if (naught.Player.whoAmI == Main.myPlayer)
        {
            naught.loadoutAcknowledgement = loadoutAck;
            naught.RebaseInputSequenceFromAck(inputAck);
        }
        naught.replicaUltimate = (flags & 2) != 0;
        naught.ApplyLoadout(loadout);
        naught.SlashedDream = dream;
        naught.OverflowDream = overflow;
        naught.DashCharges = dashCharges;
        naught.ApplyReceivedTimers(timers, inputAck);
        if (!Main.dedServ && justFilled && naught.Player.whoAmI == Main.myPlayer)
            Terraria.Audio.SoundEngine.PlaySound(
                SoundID.Item4 with
                {
                    Volume = 0.85f,
                    Pitch = 0.15f,
                },
                naught.Player.Center
            );
    }

    private void ApplyReceivedTimers(ReadOnlySpan<ushort> timers, uint inputAck)
    {
        DashCooldown = timers[(int)SyncTimer.DashCooldown];
        if (
            dashPreview is { } preview
            && DashCooldown == 0
            && !ChrysosDebug.NoAbilityCooldowns
            && (inputAck == preview.Sequence || WeepNet.Newer(inputAck, preview.Sequence))
        )
        {
            Player.position = preview.Start;
            Player.velocity = preview.PreDashVelocity;
            dashPreview = null;
        }
        UltimateRecastCooldown = timers[(int)SyncTimer.UltimateRecastCooldown];
        FleetingStepDreamCooldown = timers[(int)SyncTimer.FleetingStepDreamCooldown];
        VoidPhasingTimer = timers[(int)SyncTimer.VoidPhasingTimer];
        VoidPhasingCooldown = timers[(int)SyncTimer.VoidPhasingCooldown];
        StillWaterFocusTimer = timers[(int)SyncTimer.StillWaterFocus];
        ThunderCoreBuffTimer = timers[(int)SyncTimer.ThunderCoreBuff];
        EmancipatorCritBuffTimer = timers[(int)SyncTimer.EmancipatorCritBuff];
        SiphonMoveSpeedTimer = timers[(int)SyncTimer.SiphonMoveSpeed];
        e2CombatActivityTimer = timers[(int)SyncTimer.E2CombatActivity];
        e2PassiveDreamTimer = timers[(int)SyncTimer.E2PassiveDream];
        DashRecastCooldown = timers[(int)SyncTimer.DashRecastCooldown];
        DashRecastWindow = timers[(int)SyncTimer.DashRecastWindow];
        DomainCooldown = timers[(int)SyncTimer.DomainCooldown];
        DomainHoldTimer = timers[(int)SyncTimer.DomainHold];
        FleetingStepSlowTimer = timers[(int)SyncTimer.FleetingStepSlow];
    }

    private void TickReplicaTimers()
    {
        ChrysosDebug.TickRecastDebounce(ref DashRecastCooldown);
        if (DashRecastWindow > 0)
            DashRecastWindow--;
        ChrysosDebug.TickAbilityCooldown(ref DashCooldown);
        if (ChrysosDebug.NoAbilityCooldowns)
            DomainCooldown = 0;
        else if (DomainCooldown > 0 && !IsInUltimate && !DomainNet.IsFullActive(Player.whoAmI))
            DomainCooldown--;
        if (DomainHoldTimer > 0 && !IsInUltimate)
            DomainHoldTimer--;
        if (ChrysosDebug.NoAbilityCooldowns)
            UltimateRecastCooldown = 0;
        else if (UltimateRecastCooldown > 0)
            UltimateRecastCooldown--;
        ChrysosDebug.TickPassiveCooldown(ref FleetingStepDreamCooldown);
        if (VoidPhasingTimer > 0)
            VoidPhasingTimer--;
        ChrysosDebug.TickPassiveCooldown(ref VoidPhasingCooldown);
        if (ThunderCoreBuffTimer > 0)
            ThunderCoreBuffTimer--;
        if (EmancipatorCritBuffTimer > 0 && !IsInUltimate)
            EmancipatorCritBuffTimer--;
        if (SiphonMoveSpeedTimer > 0)
            SiphonMoveSpeedTimer--;
        if (e2CombatActivityTimer > 0)
            e2CombatActivityTimer--;
        if (!Player.active || Player.dead || Player.ghost || !HasFleetingStep)
            FleetingStepSlowTimer = 0;
        else if (FleetingStepSlowTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
            FleetingStepSlowTimer--;
        StillWaterFocusTimer =
            HasStillWater && IsNaughtActive
                ? Math.Min(StillWaterFocusTimer + 1, StillWaterFocusDuration)
                : 0;
    }
}
