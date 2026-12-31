using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static float ComputeSheathGleamRotation(int facingDir, float gravDir) =>
        UltimateChoreoState.ComputeSheathGleamRotation(facingDir, gravDir);

    internal static Vector2 ComputeSheathMouthOffset(int facingDir, float gravDir, float persp) =>
        UltimateChoreoState.ComputeSheathMouthOffset(facingDir, gravDir, persp);

    internal static (
        Vector2 WindupWorld,
        Vector2 FlashEndWorld,
        Vector2 FinalSettleWorld,
        Vector2 EpicenterWorld,
        float WorldSeamAngle
    ) ComputeResurgeSeamPointsForViewport(
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    ) =>
        UltimateCuePresenter.ComputeResurgeSeamPointsForViewport(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );

    internal UltCoord3D WorldPosTo3DAtZ(Vector2 worldPos, float z) =>
        UltimateChoreoState.WorldPosTo3DAtZ(worldPos, z, SafeFrameOrigin, LockedFacingDir);

    private int UpdateAuthorityCueAndAnchorState()
    {
        if (Timer > UnsheathDuration && !isSheathing && isSwinging && swingType == 3)
            UpdateResurgeAnchor();

        var input = new UltimateRainbladeExecutor.AuthorityTimingInput(
            Timer,
            UnsheathDuration,
            isSheathing,
            isSwinging,
            swingType,
            swingTimer,
            prePhaseEndTick,
            coilEndTick,
            SlashStage,
            IsFastUltimateEnabled
        );
        int dir = rainbladeExecutor.EvaluateAuthorityCueAndDirection(
            LockedFacingDir,
            in input,
            out bool triggerWindupCue,
            out int katanaVariantCue
        );
        if (triggerWindupCue)
            PlayWindupSounds();
        if (katanaVariantCue >= 0)
            DispatchKatanaVariantCue(katanaVariantCue);
        return dir;
    }

    private void UpdateChoreographyAndPlayerPose()
    {
        if (Main.dedServ || Owner == null)
            return;

        float preFwd = 58f;
        if (Timer > UnsheathDuration && !isSheathing && isSwinging)
        {
            if (swingType is 0 or 1)
            {
                preFwd = UltimateRainbladeExecutor.ResolvePreemptiveForwardOffset(
                    FindPrimaryTarget(),
                    UltOrigin.X,
                    LockedFacingDir,
                    swingType == 0 ? 58f : 56f
                );
            }
            else if (swingType == 3 && !WeepNet.Authority)
            {
                UpdateResurgeAnchor();
            }
        }

        bool isLocalOwner = Owner.whoAmI == Main.myPlayer;
        bool projectFromViewport =
            !Main.dedServ
            && Main.screenWidth > 0
            && Main.screenHeight > 0
            && (isLocalOwner || UltimateCuePresenter.IsFinisherPresentingFor(Owner.whoAmI));
        float? appliedZoom = isLocalOwner
            ? Owner.GetModPlayer<NaughtPlayer>().UltCameraAppliedZoom
            : null;
        var req = new UltimateCuePresenter.ChoreoFrameRequest(
            OwnerSlot: CasterProjectile.Slot(Projectile),
            SafeFrameOrigin: SafeFrameOrigin,
            LockedFacingDir: LockedFacingDir,
            Timer: Timer,
            SlashStage: SlashStage,
            UnsheathDuration: UnsheathDuration,
            UnsheathWaveTick: UnsheathWaveTick,
            UnsheathCueTick: UnsheathCueTick,
            UnsheathGleamEndTick: UnsheathGleamEndTick,
            UnsheathEndGleamStartTick: UnsheathEndGleamStartTick,
            IsSwinging: isSwinging,
            SwingType: swingType,
            SwingTimer: swingTimer,
            SwingDuration: swingDuration,
            PrePhaseEndTick: prePhaseEndTick,
            CoilEndTick: coilEndTick,
            BlurEndTick: blurEndTick,
            IsSheathing: isSheathing,
            SheathTimer: sheathTimer,
            SheathSlideDuration: SheathSlideDuration,
            SheathGleamDuration: SheathGleamDuration,
            SheathSettleDuration: SheathSettleDuration,
            IsFastUltimateEnabled: IsFastUltimateEnabled,
            PreemptiveForwardOffset: preFwd,
            ProjectResurgeFromViewport: projectFromViewport,
            ResurgeAnchor: resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin,
            AppliedZoom: appliedZoom
        );
        UltimateCuePresenter.UpdateChoreographyFrame(choreo, Scene, Owner, in req);
    }

    private void DispatchKatanaVariantCue(int variant)
    {
        if (Owner == null)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
            UltimateCuePresenter.PlayKatanaVariantSound(Owner.Center, variant);
        else if (Main.netMode == NetmodeID.Server)
            Cue(WeepCueId.UltKatanaVariant, (byte)variant);
    }

    private void UpdateResurgeAnchor()
    {
        bool isRemoteSpectator =
            !WeepNet.Authority && Owner != null && Owner.whoAmI != Main.myPlayer;
        NPC? primary = isRemoteSpectator || resurgeAnchorLocked ? null : FindPrimaryTarget();
        UltimateRainbladeExecutor.UpdateResurgeAnchor(
            ref resurgeAnchorWorld,
            ref resurgeAnchorInitialized,
            ref resurgeAnchorLocked,
            isRemoteSpectator,
            WeepNet.Authority,
            swingTimer,
            coilEndTick,
            SafeFrameOrigin,
            primary
        );
    }
}
