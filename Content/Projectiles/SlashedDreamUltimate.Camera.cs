using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static Matrix ResolveResurgeViewTransform(
        NaughtPlayer? np,
        Vector2 screenSize,
        out float zoom
    )
    {
        Matrix viewTransform = Main.dedServ
            ? Matrix.Identity
            : ScreenBreakFinisherSystem.AdjustViewTransformZoom(
                Main.GameViewMatrix?.TransformationMatrix ?? Matrix.Identity,
                screenSize,
                np?.UltCameraAppliedZoom ?? 1f,
                1.00f
            );
        float scaleX = MathF.Abs(viewTransform.M11);
        zoom =
            !Main.dedServ && scaleX > 0.1f && float.IsFinite(scaleX) ? MathF.Max(scaleX, 0.5f) : 1f;
        return viewTransform;
    }

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        Matrix targetViewTransform
    )
    {
        Vector2 epicenterScreen = ScreenBreakFinisherSystem.GetEpicenterScreenPos(
            screenSize,
            facingDir
        );
        Vector2 localOffset =
            MathF.Abs(targetViewTransform.Determinant()) <= 1e-6f
                ? epicenterScreen
                : Vector2.Transform(epicenterScreen, Matrix.Invert(targetViewTransform));
        return NaughtPlayer.ClampScreenPosition(targetWorld - localOffset);
    }

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        float zoom
    )
    {
        float safeZoom = zoom > 0.1f && float.IsFinite(zoom) ? zoom : 1f;
        Vector2 half = screenSize * 0.5f;
        Matrix viewTransform =
            Matrix.CreateTranslation(-half.X, -half.Y, 0f)
            * Matrix.CreateScale(safeZoom, safeZoom, 1f)
            * Matrix.CreateTranslation(half.X, half.Y, 0f);
        return ComputeResurgeFrameScreenPos(targetWorld, facingDir, screenSize, viewTransform);
    }

    private Vector2 ComputeCombatAnchorScreenPos()
    {
        Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        NPC? primary = FindPrimaryTargetForCamera();
        Vector2 targetOffset = Vector2.Zero;
        if (primary != null)
        {
            Vector2 toTarget = (primary.Center - UltOrigin) * 0.26f;
            float len = toTarget.Length();
            if (len > 135f)
                toTarget *= 135f / len;
            targetOffset = toTarget;
        }
        return NaughtPlayer.ClampScreenPosition(UltOrigin + targetOffset - halfScreen);
    }

    private void UpdateUltCameraDirector(NaughtPlayer np)
    {
        if (np == null || !np.UltCameraLocked || np.Player.whoAmI != Main.myPlayer || Main.dedServ)
            return;

        if (isSheathing)
        {
            if (!hiddenCameraReleased)
                np.HoldUltCamera();
            return;
        }

        if (isSwinging && swingType == 3)
        {
            Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
            Matrix targetView = ResolveResurgeViewTransform(np, screenSize, out _);
            Vector2 anchor = resurgeAnchorInitialized ? resurgeAnchorWorld : SafeFrameOrigin;
            Vector2 resurgeScreen = ComputeResurgeFrameScreenPos(
                anchor,
                LockedFacingDir,
                screenSize,
                targetView
            );
            if (swingTimer >= coilEndTick)
            {
                np.HoldUltCameraAt(resurgeScreen, zoom: 1.00f, vignette: 0.52f);
                return;
            }

            if (!resurgeCamStartCaptured)
            {
                resurgeCamStartCaptured = true;
                resurgeCamStartScreenPos = np.UltLockedScreenPos;
                resurgeCamStartZoom = np.UltCameraZoom;
                resurgeCamStartVignette = np.UltCameraVignetteIntensity;
            }

            float t = MathHelper.Clamp(swingTimer / (float)Math.Max(1, coilEndTick), 0f, 1f);
            float ease = Ult3DProjection.EaseOutCubic(t);
            np.SetUltCameraExact(
                Vector2.Lerp(resurgeCamStartScreenPos, resurgeScreen, ease),
                MathHelper.Lerp(resurgeCamStartZoom, 1.00f, ease),
                MathHelper.Lerp(resurgeCamStartVignette, 0.52f, ease)
            );
            return;
        }

        Vector2 baseAnchorScreen = ComputeCombatAnchorScreenPos();
        np.UpdateUltBaseAnchor(baseAnchorScreen);

        Vector2 projectedPlayer2D = Ult3DProjection.Project(
            PlayerPos3D,
            SafeFrameOrigin,
            LockedFacingDir,
            out _
        );
        Vector2 playerRel = projectedPlayer2D - SafeFrameOrigin;
        Vector2 softFollow = playerRel * 0.36f;
        float followLen = softFollow.Length();
        if (followLen > 165f)
            softFollow *= 165f / followLen;

        if (Timer <= UnsheathDuration)
        {
            float ease = Ult3DProjection.EaseInOutQuart(
                MathHelper.Clamp(Timer / (float)UnsheathDuration, 0f, 1f)
            );
            np.SetUltCameraTarget(
                baseAnchorScreen,
                posStiffness: 5.5f,
                desiredZoom: MathHelper.Lerp(1.00f, 1.06f, ease),
                zoomStiffness: 5.0f,
                desiredVignette: MathHelper.Lerp(0.18f, 0.36f, ease)
            );
            return;
        }

        UpdateActiveUltCamera(np, baseAnchorScreen, softFollow);
    }

    private void UpdatePreemptiveCamera(
        ref Vector2 lookAhead,
        ref float posStiffness,
        ref float desiredZoom,
        ref float zoomStiffness,
        ref float desiredVignette
    )
    {
        Vector2 preLook = new(LockedFacingDir * 24f, swingType == 1 ? 14f : 0f);
        Vector2 realLook =
            swingType == 0 ? new Vector2(LockedFacingDir * 34f, 0f) : new Vector2(-30f, -20f);
        if (swingTimer <= prePhaseEndTick)
        {
            lookAhead = preLook;
            posStiffness = 7.2f;
            desiredZoom = 1.045f;
            zoomStiffness = 7.0f;
            desiredVignette = 0.34f;
        }
        else if (swingTimer < coilEndTick)
        {
            lookAhead = realLook;
            posStiffness = 9.5f;
            desiredZoom = 1.06f;
            zoomStiffness = 8.5f;
            desiredVignette = 0.42f;
        }
        else if (swingTimer <= blurEndTick)
        {
            lookAhead = realLook * 0.65f;
            posStiffness = 4.6f;
            desiredZoom = 1.005f;
            zoomStiffness = 10.5f;
            desiredVignette = 0.56f;
        }
        else
        {
            lookAhead = realLook * 0.75f;
            posStiffness = 8.6f;
            desiredZoom = 1.035f;
            zoomStiffness = 6.5f;
            desiredVignette = 0.36f;
        }
    }

    private void UpdateCrashCamera(
        ref Vector2 lookAhead,
        ref float posStiffness,
        ref float desiredZoom,
        ref float zoomStiffness,
        ref float desiredVignette
    )
    {
        var crashLook = new Vector2(24f, 26f);
        if (swingTimer < coilEndTick)
        {
            lookAhead = crashLook;
            posStiffness = 9.2f;
            desiredZoom = 1.065f;
            zoomStiffness = 8.5f;
            desiredVignette = 0.46f;
        }
        else if (swingTimer <= blurEndTick)
        {
            lookAhead = crashLook * 0.6f;
            posStiffness = 4.5f;
            desiredZoom = 0.995f;
            zoomStiffness = 11.0f;
            desiredVignette = 0.62f;
        }
        else
        {
            lookAhead = new Vector2(18f, 10f);
            posStiffness = 8.4f;
            desiredZoom = 1.04f;
            zoomStiffness = 6.5f;
            desiredVignette = 0.38f;
        }
    }

    private void UpdateActiveUltCamera(
        NaughtPlayer np,
        Vector2 baseAnchorScreen,
        Vector2 softFollow
    )
    {
        Vector2 lookAhead = new(LockedFacingDir * 18f, 0f);
        float posStiffness = 8.2f;
        float desiredZoom = 1.045f;
        float zoomStiffness = 6.0f;
        float desiredVignette = 0.32f;

        if (isSwinging)
        {
            if (swingType == 0 || swingType == 1)
            {
                UpdatePreemptiveCamera(
                    ref lookAhead,
                    ref posStiffness,
                    ref desiredZoom,
                    ref zoomStiffness,
                    ref desiredVignette
                );
            }
            else if (swingType == 2)
            {
                UpdateCrashCamera(
                    ref lookAhead,
                    ref posStiffness,
                    ref desiredZoom,
                    ref zoomStiffness,
                    ref desiredVignette
                );
            }
        }

        Vector2 desiredScreen = NaughtPlayer.ClampScreenPosition(
            baseAnchorScreen + softFollow + lookAhead
        );
        np.SetUltCameraTarget(
            desiredScreen,
            posStiffness,
            desiredZoom,
            zoomStiffness,
            desiredVignette
        );
    }
}
