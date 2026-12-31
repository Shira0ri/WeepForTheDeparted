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
    private bool replicaReady;

    private byte NetPhase => timeline.ComputeNetPhase(Timer);
    private byte NetFlags =>
        (byte)(
            timeline.ComputeSheathNetFlags()
            | (IsPartialDomain ? 4 : 0)
            | (finaleExecutor.ResurgeAnchorLocked ? 8 : 0)
        );

    internal override void WriteState(BinaryWriter writer) =>
        UltimateNetCodec.WriteState(
            writer,
            CastId,
            CasterProjectile.Generation(Projectile),
            IsPartialDomain
        );

    internal override void ReadState(BinaryReader reader, bool accepted)
    {
        uint castId = CastId;
        bool isPartial = IsPartialDomain;
        UltimateNetCodec.ReadState(reader, accepted, ref castId, ref isPartial);
        CastId = castId;
        IsPartialDomain = isPartial;
    }

    internal void Publish(int toWho = -1, bool ended = false, NaughtPlayer? casterOverride = null)
    {
        NaughtPlayer? caster = casterOverride ?? Owner?.GetModPlayer<NaughtPlayer>();
        if (Main.netMode != NetmodeID.Server || caster == null)
            return;

        CastId = CasterProjectile.Generation(Projectile);
        byte phase = ended ? (byte)0 : NetPhase;
        var transition = (phase, SlashStage, hitstopFrames > 0, NetFlags, LockedFacingDir);
        if (netCodec.ShouldSkipPublish(toWho, ended, transition, WeepNet.Tick))
            return;

        using WeepNetPacket packet = WeepNet.Packet(WeepPacketType.UltimateState);
        caster.WritePlayerRef(packet);
        var payload = new UltimateNetCodec.PublishPayload(
            CastId: CastId,
            Tick: WeepNet.Tick,
            Ended: ended,
            Owner: (byte)Projectile.owner,
            Identity: Projectile.identity,
            Type: Projectile.type,
            Generation: CasterProjectile.Generation(Projectile),
            Phase: phase,
            Stage: (byte)SlashStage,
            Facing: (sbyte)LockedFacingDir,
            FreezePosition: freezePosition,
            UltOrigin: UltOrigin,
            Timer: Timer,
            SwingTimer: swingTimer,
            SwingDuration: swingDuration,
            SheathTimer: sheathTimer,
            RemainingSlashingTime: timeline.RemainingSlashingTime,
            HitstopFrames: hitstopFrames,
            SwingType: (byte)swingType,
            NetFlags: NetFlags,
            StageStartXY: new(choreo.StageStartPos3D.F, choreo.StageStartPos3D.U),
            StageStartZ: choreo.StageStartPos3D.Z,
            StageStartLean: choreo.StageStartLean,
            SheathStartXY: new(choreo.SheathStartPos3D.F, choreo.SheathStartPos3D.U),
            SheathStartZ: choreo.SheathStartPos3D.Z,
            SheathStartLean: choreo.SheathStartLean,
            CinematicSpeed: cinematicSpeed,
            ResurgeAnchor: finaleExecutor.ResolveResurgeAnchor(SafeFrameOrigin)
        );
        netCodec.WritePublishPayload(packet, in payload);
        packet.Send(toWho);
        if (toWho < 0)
            netCodec.RecordPublished(transition, WeepNet.Tick);
    }

    private void SampleReplica(NaughtPlayer naught)
    {
        bool seedPose = !choreo.HasPlayerPose;
        if (UltimateNet.TryGet(this, netCodec.ReplicaRevision, out var state, out int elapsed))
        {
            netCodec.ReplicaRevision = state.Revision;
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
        bool canPresent = DomainNet.CanPresent(naught.Player);
        SyncFinisherAndMusic(canPresent, syncMusic: true);
        bool inHitstop = hitstopFrames > 0;
        if (canPresent && (!inHitstop || seedPose))
        {
            if (!inHitstop)
                Scene.AdvanceBuffers();
            UpdateChoreographyAndPlayerPose();
            SyncScene();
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
        finaleExecutor.ResurgeAnchorLocked = (state.Flags & 8) != 0;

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

        if (newSwing && swingType == 3)
            cameraDirector.ResetResurgeCapture();
        finaleExecutor.ApplyReplicaAnchor(state.Stage, state.ResurgeAnchor);
        if (
            isSheathing
            && (state.Stage >= 4 || finaleExecutor.ResurgeAnchorLocked)
            && choreo.ResurgeSettlePos3D.F == 0f
            && choreo.ResurgeSettlePos3D.U == 0f
            && choreo.ResurgeSettlePos3D.Z == 0f
        )
            choreo.ResurgeSettlePos3D = choreo.SheathStartPos3D;
        if (startCamera)
            naught.BeginUltCamera(Main.screenPosition, screenAnchor);
        return newSwing;
    }
}
