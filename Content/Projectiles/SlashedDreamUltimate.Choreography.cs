using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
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
        UltimateFinisherBridge.ComputeResurgeSeamPointsForViewport(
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

        var timing = new UltimateStrikePlanner.AuthorityTiming(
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
        UltimateStrikePlanner.SwingCueEdges cueEdges = UltimateStrikePlanner.EvaluateSwingCueEdges(
            ref swingCueState,
            in timing
        );
        if (cueEdges.TriggerWindupCue)
            PlayWindupSounds();
        if (cueEdges.KatanaVariantCue >= 0)
            DispatchKatanaVariantCue(cueEdges.KatanaVariantCue);

        return UltimateStrikePlanner.ResolveAuthorityDirection(LockedFacingDir, in timing);
    }

    private void UpdateChoreographyAndPlayerPose()
    {
        if (Main.dedServ || Owner == null)
            return;

        float preFwd = 58f;
        UltimateChoreographyEvaluator.ResurgeSeamGeometry resurgeSeam = new(
            Vector2.Zero,
            Vector2.Zero,
            Vector2.Zero,
            Vector2.Zero,
            0f,
            1f
        );

        if (Timer > UnsheathDuration && !isSheathing && isSwinging)
        {
            if (swingType is 0 or 1)
            {
                preFwd = UltimateStrikePlanner.ResolvePreemptiveForwardOffset(
                    FindPrimaryTarget(),
                    UltOrigin.X,
                    LockedFacingDir,
                    swingType == 0 ? 58f : 56f
                );
            }
            else if (swingType == 3)
            {
                if (!WeepNet.Authority)
                    UpdateResurgeAnchor();
                resurgeSeam = ResolveResurgeSeamGeometry();
            }
        }

        var frameInput = new UltimateChoreographyEvaluator.FrameInput
        {
            OwnerSlot = CasterProjectile.Slot(Projectile),
            SafeFrameOrigin = SafeFrameOrigin,
            LockedFacingDir = LockedFacingDir,
            Timer = Timer,
            SlashStage = SlashStage,
            UnsheathDuration = UnsheathDuration,
            UnsheathWaveTick = UnsheathWaveTick,
            UnsheathCueTick = UnsheathCueTick,
            UnsheathGleamEndTick = UnsheathGleamEndTick,
            UnsheathEndGleamStartTick = UnsheathEndGleamStartTick,
            IsSwinging = isSwinging,
            SwingType = swingType,
            SwingTimer = swingTimer,
            SwingDuration = swingDuration,
            PrePhaseEndTick = prePhaseEndTick,
            CoilEndTick = coilEndTick,
            BlurEndTick = blurEndTick,
            IsSheathing = isSheathing,
            SheathTimer = sheathTimer,
            SheathSlideDuration = SheathSlideDuration,
            SheathGleamDuration = SheathGleamDuration,
            SheathSettleDuration = SheathSettleDuration,
            IsFastUltimateEnabled = IsFastUltimateEnabled,
            PreemptiveForwardOffset = preFwd,
            ResurgeSeam = resurgeSeam,
        };

        UltimateChoreographyEvaluator.UpdateFrame(choreo, Scene, Owner, in frameInput);
    }

    private void DispatchKatanaVariantCue(int variant)
    {
        if (Owner == null)
            return;

        if (Main.netMode == NetmodeID.SinglePlayer)
            UltimateVfxPresenter.PlayKatanaVariantSound(Owner.Center, variant);
        else if (Main.netMode == NetmodeID.Server)
            Cue(WeepCueId.UltKatanaVariant, (byte)variant);
    }

    private void UpdateResurgeAnchor()
    {
        bool isRemoteSpectator =
            !WeepNet.Authority && Owner != null && Owner.whoAmI != Main.myPlayer;
        NPC? primary = isRemoteSpectator || resurgeAnchorLocked ? null : FindPrimaryTarget();
        UltimateStrikePlanner.UpdateResurgeAnchor(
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

    private UltimateChoreographyEvaluator.ResurgeSeamGeometry ResolveResurgeSeamGeometry()
    {
        Vector2 anchor = resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin;
        bool isLocalOwner = Owner != null && Owner.whoAmI == Main.myPlayer;
        bool projectFromViewport =
            !Main.dedServ
            && Main.screenWidth > 0
            && Main.screenHeight > 0
            && (
                isLocalOwner
                || (Owner != null && UltimateFinisherBridge.IsFinisherPresentingFor(Owner.whoAmI))
            );
        if (!projectFromViewport)
            return UltimateChoreographyEvaluator.ComputeFallbackResurgeSeamGeometry(
                anchor,
                LockedFacingDir
            );

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        NaughtPlayer? np = isLocalOwner ? Owner!.GetModPlayer<NaughtPlayer>() : null;
        Matrix viewTransform = ResolveResurgeViewTransform(np, screenSize, out float ribbonZoom);
        Vector2 screenOrigin =
            isLocalOwner && np != null
                ? ComputeResurgeFrameScreenPos(anchor, LockedFacingDir, screenSize, viewTransform)
                : Main.screenPosition;

        var seam = ComputeResurgeSeamPointsForViewport(
            screenOrigin,
            screenSize,
            viewTransform,
            LockedFacingDir,
            anchor
        );
        return new(
            seam.WindupWorld,
            seam.FlashEndWorld,
            seam.FinalSettleWorld,
            seam.EpicenterWorld,
            seam.WorldSeamAngle,
            ribbonZoom
        );
    }
}
