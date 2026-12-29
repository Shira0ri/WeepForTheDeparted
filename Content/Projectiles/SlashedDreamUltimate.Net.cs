using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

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

    private byte NetPhase => timeline.ComputeNetPhase(Timer);
    private byte NetFlags =>
        (byte)(
            timeline.ComputeSheathNetFlags()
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
        packet.Write(ClampUShort(timeline.RemainingSlashingTime));
        packet.Write(ClampUShort(hitstopFrames));
        packet.Write((byte)swingType);
        packet.Write(NetFlags);
        packet.WriteVector(new(choreo.StageStartPos3D.F, choreo.StageStartPos3D.U));
        packet.Write(choreo.StageStartPos3D.Z);
        packet.Write(choreo.StageStartLean);
        packet.WriteVector(new(choreo.SheathStartPos3D.F, choreo.SheathStartPos3D.U));
        packet.Write(choreo.SheathStartPos3D.Z);
        packet.Write(choreo.SheathStartLean);
        packet.Write(cinematicSpeed);
        packet.WriteVector(resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin);
    }

    private void SampleReplica(NaughtPlayer naught)
    {
        bool seedPose = !choreo.HasPlayerPose;
        if (UltimateNet.TryGet(this, replicaRevision, out var state, out int elapsed))
        {
            replicaRevision = state.Revision;
            if (state.Phase == 0)
            {
                Projectile.Kill();
                return;
            }

            bool enteredSheath = state.Phase == 4 && !isSheathing;
            bool startCamera = !replicaReady && naught.Player.whoAmI == Main.myPlayer;
            if (!replicaReady)
                choreo.VisualDrawDirection = state.Facing;
            bool newSwing = ApplyReplicaState(state, elapsed, enteredSheath, startCamera, naught);
            seedPose |= newSwing || enteredSheath;
        }
        else if (replicaReady)
        {
            int nextTimer = Timer;
            timeline.StepReplicaFrame(ref nextTimer);
            Timer = nextTimer;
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
                    Scene.AdvanceBuffers();
                UpdateChoreographyAndPlayerPose();
                SyncScene();
            }
        }
        if (inHitstop && !seedPose)
            return;
        naught.Player.direction = VisualDrawDirection >= 0 ? 1 : -1;
        UpdateUltCameraDirector(naught);
    }

    private bool ApplyReplicaState(
        UltimateNet.State state,
        int elapsed,
        bool enteredSheath,
        bool startCamera,
        NaughtPlayer naught
    )
    {
        bool wasReady = replicaReady;
        int prevFacing = LockedFacingDir;
        replicaReady = hasSetFreezePos = true;
        UltOrigin = state.Origin;
        freezePosition = state.FreezePosition;
        LockedFacingDir = state.Facing;
        timeline.ApplyReplicaSnapshot(
            state.CinematicSpeed,
            state.Phase,
            state.Timer,
            state.SwingTimer,
            state.SwingDuration,
            state.SwingType,
            state.SheathTimer,
            state.SlashingRemaining,
            state.Hitstop,
            (state.Flags & 1) != 0,
            (state.Flags & 2) != 0,
            elapsed,
            out int reconstructedTimer,
            out bool newSwing
        );
        Timer = reconstructedTimer;
        SlashStage = state.Stage;
        IsPartialDomain = (state.Flags & 4) != 0;
        resurgeAnchorLocked = (state.Flags & 8) != 0;

        Vector2 screenAnchor = ComputeCombatAnchorScreenPos();
        SafeFrameOrigin = UltimateChoreoState.ComputeSafeFrameOrigin(UltOrigin, screenAnchor);
        choreo.ApplyReplicaAnchors(
            SafeFrameOrigin,
            prevFacing,
            LockedFacingDir,
            wasReady,
            newSwing,
            enteredSheath,
            state.StageXY,
            state.StageZ,
            state.StageLean,
            state.SheathXY,
            state.SheathZ,
            state.SheathLean
        );

        if (newSwing)
            choreo.ResetSwingFlags();

        ApplyReplicaResurgeState(state, newSwing);
        if (startCamera)
            naught.BeginUltCamera(Main.screenPosition, screenAnchor);
        return newSwing;
    }

    private void ApplyReplicaResurgeState(UltimateNet.State state, bool newSwing)
    {
        if (newSwing && swingType == 3)
            cameraDirector.ResetResurgeCapture();
        if (state.Stage >= 4 || resurgeAnchorLocked)
        {
            resurgeAnchorWorld = state.ResurgeAnchor;
            resurgeAnchorInitialized = true;
        }
        if (
            isSheathing
            && (state.Stage >= 4 || resurgeAnchorLocked)
            && choreo.ResurgeSettlePos3D.F == 0f
            && choreo.ResurgeSettlePos3D.U == 0f
            && choreo.ResurgeSettlePos3D.Z == 0f
        )
            choreo.ResurgeSettlePos3D = choreo.SheathStartPos3D;
    }
}
