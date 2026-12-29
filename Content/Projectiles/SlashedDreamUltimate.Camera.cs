using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static Matrix ResolveResurgeViewTransform(
        NaughtPlayer? np,
        Vector2 screenSize,
        out float zoom
    ) =>
        UltimateFinisherBridge.ResolveResurgeViewTransform(
            np?.UltCameraAppliedZoom,
            screenSize,
            out zoom
        );

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        Matrix targetViewTransform
    ) =>
        UltimateCameraDirector.ComputeResurgeFrameScreenPos(
            targetWorld,
            facingDir,
            screenSize,
            targetViewTransform
        );

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        float zoom
    ) =>
        UltimateCameraDirector.ComputeResurgeFrameScreenPos(
            targetWorld,
            facingDir,
            screenSize,
            zoom
        );

    private Vector2 ComputeCombatAnchorScreenPos()
    {
        NPC? primary = FindPrimaryTargetForCamera();
        return UltimateCameraDirector.ComputeCombatAnchorScreenPos(UltOrigin, primary?.Center);
    }

    private void UpdateUltCameraDirector(NaughtPlayer np)
    {
        if (np == null || !np.UltCameraLocked || np.Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        NPC? primary = UltimateCameraDirector.NeedsPrimaryTarget(isSheathing, isSwinging, swingType)
            ? FindPrimaryTargetForCamera()
            : null;
        Vector2 anchor = resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin;
        UltimateCameraDirector.CameraDirective directive = cameraDirector.Evaluate(
            new UltimateCameraDirector.CameraEvalInput
            {
                IsSheathing = isSheathing,
                HiddenCameraReleased = hiddenCameraReleased,
                IsSwinging = isSwinging,
                SwingType = swingType,
                SwingTimer = swingTimer,
                PrePhaseEndTick = prePhaseEndTick,
                CoilEndTick = coilEndTick,
                BlurEndTick = blurEndTick,
                Timer = Timer,
                UnsheathDuration = UnsheathDuration,
                LockedFacingDir = LockedFacingDir,
                UltOrigin = UltOrigin,
                SafeFrameOrigin = SafeFrameOrigin,
                PlayerPos3D = choreo.PlayerPos3D,
                PrimaryTargetCenter = primary?.Center,
                ResurgeAnchor = anchor,
                CurrentLockedScreenPos = np.UltLockedScreenPos,
                CurrentZoom = np.UltCameraZoom,
                CurrentVignette = np.UltCameraVignetteIntensity,
                CurrentAppliedZoom = np.UltCameraAppliedZoom,
            }
        );

        if (directive.UpdateBaseAnchor)
            np.UpdateUltBaseAnchor(directive.BaseAnchorScreen);

        switch (directive.Mode)
        {
            case UltimateCameraDirector.DirectiveMode.Hold:
                np.HoldUltCamera();
                break;
            case UltimateCameraDirector.DirectiveMode.HoldAt:
                np.HoldUltCameraAt(directive.ScreenPos, directive.Zoom, directive.Vignette);
                break;
            case UltimateCameraDirector.DirectiveMode.Exact:
                np.SetUltCameraExact(directive.ScreenPos, directive.Zoom, directive.Vignette);
                break;
            case UltimateCameraDirector.DirectiveMode.Target:
                np.SetUltCameraTarget(
                    directive.ScreenPos,
                    directive.PosStiffness,
                    directive.Zoom,
                    directive.ZoomStiffness,
                    directive.Vignette
                );
                break;
        }
    }
}
