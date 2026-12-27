using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal uint CastId { get; private set; }
    private uint netRevision,
        replicaRevision,
        lastPublishTick;
    private (byte Phase, int Stage, bool Hitstop, byte Flags, int Facing) lastPublished;
    private bool replicaReady;
    private bool musicStartedForAudience;

    private byte NetPhase
    {
        get
        {
            if (isSheathing)
                return 4;
            if (isSwinging)
                return 3;
            return Timer >= UnsheathDuration ? (byte)2 : (byte)1;
        }
    }
    private byte NetFlags =>
        (byte)(
            (sheathClickDone ? 1 : 0)
            | (sheathDamageDone ? 2 : 0)
            | (IsPartialDomain ? 4 : 0)
            | (resurgeAnchorLocked ? 8 : 0)
        );

    internal override void WriteState(BinaryWriter writer)
    {
        writer.Write(CastId == 0 ? CasterProjectile.Generation(Projectile) : CastId);
        writer.Write((byte)(IsPartialDomain ? 1 : 0));
    }

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        uint cast = reader.ReadUInt32();
        byte partial = reader.ReadByte();
        if (accepted && CastId == 0 && cast != 0)
            CastId = cast;
        if (accepted && partial <= 1)
            IsPartialDomain = partial == 1;
    }

    private static ushort ClampUShort(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    internal void Publish(int toWho = -1, bool ended = false, NaughtPlayer? casterOverride = null)
    {
        NaughtPlayer? caster = casterOverride ?? Owner?.GetModPlayer<NaughtPlayer>();
        if (Main.netMode != NetmodeID.Server || caster == null)
            return;

        CastId = CasterProjectile.Generation(Projectile);
        byte phase = ended ? (byte)0 : NetPhase;
        var transition = (phase, SlashStage, hitstopFrames > 0, NetFlags, LockedFacingDir);
        if (
            toWho < 0
            && !ended
            && transition == lastPublished
            && unchecked(WeepNet.Tick - lastPublishTick) < 15
        )
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.UltimateState);
        WritePublishPayload(packet, caster, ended, phase);
        packet.Send(toWho);
        if (toWho < 0)
        {
            lastPublished = transition;
            lastPublishTick = WeepNet.Tick;
        }
    }

    private void WritePublishPayload(
        WeepNetPacket packet,
        NaughtPlayer caster,
        bool ended,
        byte phase
    )
    {
        caster.WritePlayerRef(packet);
        packet.Write(CastId);
        packet.Write(++netRevision);
        packet.Write(WeepNet.Tick);
        packet.Write(ended ? (byte)0 : (byte)Projectile.owner);
        packet.Write(ended ? -1 : Projectile.identity);
        packet.Write(ended ? 0 : Projectile.type);
        packet.Write(ended ? 0u : CasterProjectile.Generation(Projectile));
        packet.Write(phase);
        packet.Write((byte)SlashStage);
        packet.Write((sbyte)LockedFacingDir);
        packet.WriteVector(freezePosition);
        packet.WriteVector(UltOrigin);
        packet.Write(ClampUShort(Timer));
        packet.Write(ClampUShort(swingTimer));
        packet.Write(ClampUShort(swingDuration));
        packet.Write(ClampUShort(sheathTimer));
        packet.Write(ClampUShort(remainingSlashingTime));
        packet.Write(ClampUShort(hitstopFrames));
        packet.Write((byte)swingType);
        packet.Write(NetFlags);
        packet.WriteVector(new(stageStartPos3D.F, stageStartPos3D.U));
        packet.Write(stageStartPos3D.Z);
        packet.Write(stageStartLean);
        packet.WriteVector(new(sheathStartPos3D.F, sheathStartPos3D.U));
        packet.Write(sheathStartPos3D.Z);
        packet.Write(sheathStartLean);
        packet.Write(cinematicSpeed);
        packet.WriteVector(resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin);
    }

    private void SampleReplica(NaughtPlayer naught)
    {
        bool seedPose = !playerPose.HasValue;
        if (UltimateNet.TryGet(this, replicaRevision, out var state, out int elapsed))
        {
            replicaRevision = state.Revision;
            if (state.Phase == 0)
            {
                Projectile.Kill();
                return;
            }

            bool newSwing = state.Phase == 3 && (!isSwinging || swingType != state.SwingType);
            seedPose |= newSwing || (state.Phase == 4 && !isSheathing);
            bool startCamera = !replicaReady && naught.Player.whoAmI == Main.myPlayer;
            if (!replicaReady)
                VisualDrawDirection = state.Facing;
            ApplyReplicaState(state, elapsed, newSwing, startCamera, naught);
        }
        else if (replicaReady)
        {
            Timer++;
            if (hitstopFrames > 0)
            {
                hitstopFrames--;
                if (isSheathing && sheathDamageDone)
                    sheathTimer++;
            }
            else if (isSwinging && swingTimer < swingDuration)
                swingTimer++;
            else if (isSheathing)
                sheathTimer++;
        }

        if (!replicaReady || !Projectile.active)
            return;

        LockCaster(naught);
        UpdateUltMusic();
        bool inHitstop = hitstopFrames > 0;
        if (DomainNet.CanPresent(naught.Player))
        {
            UpdateFinisherProgress();
            if (!inHitstop || seedPose)
            {
                if (!inHitstop)
                    UpdateVisualBuffers();
                UpdateChoreographyAndPlayerPose();
                SyncScene();
            }
        }
        if (inHitstop && !seedPose)
            return;
        naught.Player.direction = VisualDrawDirection >= 0 ? 1 : -1;
        UpdateUltCameraDirector(naught);
    }

    private void SetReplicaChoreography()
    {
        if (swingType < 2)
        {
            PartitionPreemptiveStageTiming(
                swingDuration,
                out prePhaseEndTick,
                out coilEndTick,
                out blurEndTick
            );
        }
        else
        {
            prePhaseEndTick = 0;
            if (swingType == 2)
                PartitionRainblade3Timing(swingDuration, out coilEndTick, out blurEndTick);
            else
                PartitionResurgeTiming(swingDuration, out coilEndTick, out blurEndTick);
        }
    }

    private void ApplyReplicaState(
        UltimateNet.State state,
        int elapsed,
        bool newSwing,
        bool startCamera,
        NaughtPlayer naught
    )
    {
        replicaReady = hasSetFreezePos = true;
        cinematicSpeed = state.CinematicSpeed;
        UltOrigin = state.Origin;
        freezePosition = state.FreezePosition;
        LockedFacingDir = state.Facing;
        var timing = UltimateChoreographyDriver.EvaluateReplicaTiming(
            state.Timer,
            state.SwingTimer,
            state.SheathTimer,
            state.Hitstop,
            elapsed,
            (state.Flags & 2) != 0
        );
        Timer = timing.Timer;
        SlashStage = state.Stage;
        isSwinging = state.Phase == 3;
        isSheathing = state.Phase == 4;
        swingType = state.SwingType;
        swingDuration = state.SwingDuration;
        hitstopFrames = timing.Hitstop;
        swingTimer = timing.SwingTimer;
        sheathTimer = timing.SheathTimer;
        remainingSlashingTime = state.SlashingRemaining;
        sheathClickDone = (state.Flags & 1) != 0;
        sheathDamageDone = (state.Flags & 2) != 0;
        IsPartialDomain = (state.Flags & 4) != 0;
        resurgeAnchorLocked = (state.Flags & 8) != 0;
        stageStartPos3D = new(state.StageXY.X, state.StageXY.Y, state.StageZ);
        stageStartLean = state.StageLean;
        sheathStartPos3D = new(state.SheathXY.X, state.SheathXY.Y, state.SheathZ);
        sheathStartLean = state.SheathLean;
        SetReplicaChoreography();

        if (newSwing)
        {
            preRibbonSpawned = false;
            preRippleSpawned = false;
            windupAudioPlayed = true;
            realRibbonSpawned = false;
            resurgeWindupFlashSpawned = false;
        }

        Vector2 screenAnchor = ComputeCombatAnchorScreenPos();
        SafeFrameOrigin = Ult3DProjection.ComputeSafeFrameOrigin(UltOrigin, screenAnchor);
        ApplyReplicaResurgeState(state, newSwing);
        if (startCamera)
            naught.BeginUltCamera(Main.screenPosition, screenAnchor);
    }

    private void ApplyReplicaResurgeState(UltimateNet.State state, bool newSwing)
    {
        if (newSwing && swingType == 3)
            resurgeCamStartCaptured = false;
        if (state.Stage >= 4 || resurgeAnchorLocked)
        {
            resurgeAnchorWorld = state.ResurgeAnchor;
            resurgeAnchorInitialized = true;
        }
        if (
            isSheathing
            && (state.Stage >= 4 || resurgeAnchorLocked)
            && resurgeSettlePos3D.F == 0f
            && resurgeSettlePos3D.U == 0f
            && resurgeSettlePos3D.Z == 0f
        )
            resurgeSettlePos3D = sheathStartPos3D;
    }
}
