using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private Vector2 ComputeCombatAnchorScreenPos()
    {
        Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        NPC? primary = FindPrimaryTarget();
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

        Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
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

        if (isSheathing)
        {
            float returnEase = Ult3DProjection.EaseOutCubic(
                MathHelper.Clamp(sheathTimer / (SheathSlideDuration * 0.85f), 0f, 1f)
            );
            Vector2 restScreen = NaughtPlayer.ClampScreenPosition(
                UltOrigin - halfScreen + softFollow * (1f - returnEase)
            );
            np.SetUltCameraTarget(
                restScreen,
                posStiffness: MathHelper.Lerp(5.8f, 8.2f, returnEase),
                desiredZoom: 1.00f,
                zoomStiffness: 6.5f,
                desiredVignette: 0.0f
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

    private void UpdateResurgeCamera(
        ref Vector2 lookAhead,
        ref float posStiffness,
        ref float desiredZoom,
        ref float zoomStiffness,
        ref float desiredVignette
    )
    {
        if (swingTimer < coilEndTick)
        {
            lookAhead = new Vector2(-38f, 0f);
            posStiffness = 8.0f;
            desiredZoom = 1.085f;
            zoomStiffness = 5.5f;
            desiredVignette = 0.58f;
        }
        else if (swingTimer <= blurEndTick)
        {
            lookAhead = new Vector2(-24f, 0f);
            posStiffness = 4.2f;
            desiredZoom = 0.965f;
            zoomStiffness = 12.5f;
            desiredVignette = 0.68f;
        }
        else
        {
            lookAhead = new Vector2(-22f, 0f);
            posStiffness = 7.8f;
            desiredZoom = 1.00f;
            zoomStiffness = 6.5f;
            desiredVignette = 0.40f;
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
            else
            {
                UpdateResurgeCamera(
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
