using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class UltimateCameraDirector
{
    internal enum DirectiveMode : byte
    {
        None = 0,
        Hold = 1,
        HoldAt = 2,
        Exact = 3,
        Target = 4,
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct CameraDirective
    {
        public DirectiveMode Mode { get; init; }
        public bool UpdateBaseAnchor { get; init; }
        public Vector2 BaseAnchorScreen { get; init; }
        public Vector2 ScreenPos { get; init; }
        public float PosStiffness { get; init; }
        public float Zoom { get; init; }
        public float ZoomStiffness { get; init; }
        public float Vignette { get; init; }
    }

    private Vector2 resurgeCamStartScreenPos;
    private float resurgeCamStartZoom = 1f;
    private float resurgeCamStartVignette = 0.36f;
    private bool resurgeCamStartCaptured;
    private uint cachedPrimaryTargetTick = uint.MaxValue;
    private int cachedPrimaryTargetSlot = -1;
    private uint cachedPrimaryTargetGen;

    internal void ResetResurgeCapture() => resurgeCamStartCaptured = false;

    internal static bool NeedsPrimaryTarget(bool isSheathing, bool isSwinging, int swingType) =>
        !isSheathing && !(isSwinging && swingType == 3);

    internal bool TryGetCachedPrimaryTarget(uint tick, out NPC? cached, out uint expectedGen)
    {
        if (cachedPrimaryTargetTick != tick)
        {
            cached = null;
            expectedGen = 0;
            return false;
        }

        if (cachedPrimaryTargetSlot < 0 || cachedPrimaryTargetSlot >= Main.maxNPCs)
        {
            cached = null;
            expectedGen = 0;
            return true;
        }

        cached = Main.npc[cachedPrimaryTargetSlot];
        expectedGen = cachedPrimaryTargetGen;
        return true;
    }

    internal void CachePrimaryTarget(uint tick, int slot, uint generation)
    {
        cachedPrimaryTargetTick = tick;
        cachedPrimaryTargetSlot = slot;
        cachedPrimaryTargetGen = generation;
    }

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        Matrix targetViewTransform
    )
    {
        Vector2 epicenterScreen = UltimateFinisherBridge.GetEpicenterScreenPos(
            screenSize,
            facingDir
        );
        Vector2 localOffset =
            MathF.Abs(targetViewTransform.Determinant()) <= 1e-6f
                ? epicenterScreen
                : Vector2.Transform(epicenterScreen, Matrix.Invert(targetViewTransform));
        return UltCameraController.ClampScreenPosition(targetWorld - localOffset);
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

    internal static Vector2 ComputeCombatAnchorScreenPos(Vector2 ultOrigin, Vector2? primaryCenter)
    {
        Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        Vector2 targetOffset = Vector2.Zero;
        if (primaryCenter.HasValue)
        {
            Vector2 toTarget = (primaryCenter.Value - ultOrigin) * 0.26f;
            float len = toTarget.Length();
            if (len > 135f)
                toTarget *= 135f / len;
            targetOffset = toTarget;
        }
        return UltCameraController.ClampScreenPosition(ultOrigin + targetOffset - halfScreen);
    }

    internal CameraDirective Evaluate(
        bool isSheathing,
        bool hiddenCameraReleased,
        bool isSwinging,
        int swingType,
        int swingTimer,
        int prePhaseEndTick,
        int coilEndTick,
        int blurEndTick,
        int timer,
        int unsheathDuration,
        int lockedFacingDir,
        Vector2 ultOrigin,
        Vector2 safeFrameOrigin,
        UltCoord3D playerPos3D,
        Vector2? primaryTargetCenter,
        Vector2 resurgeAnchor,
        Vector2 currentLockedScreenPos,
        float currentZoom,
        float currentVignette,
        float currentAppliedZoom
    )
    {
        if (isSheathing)
        {
            return hiddenCameraReleased
                ? default
                : new CameraDirective { Mode = DirectiveMode.Hold };
        }

        if (isSwinging && swingType == 3)
        {
            return EvaluateResurgeCamera(
                swingTimer,
                coilEndTick,
                lockedFacingDir,
                resurgeAnchor,
                currentLockedScreenPos,
                currentZoom,
                currentVignette,
                currentAppliedZoom
            );
        }

        Vector2 baseAnchorScreen = ComputeCombatAnchorScreenPos(ultOrigin, primaryTargetCenter);
        if (timer <= unsheathDuration)
        {
            float ease = Ult3DProjection.EaseInOutQuart(
                MathHelper.Clamp(timer / (float)unsheathDuration, 0f, 1f)
            );
            return new CameraDirective
            {
                Mode = DirectiveMode.Target,
                UpdateBaseAnchor = true,
                BaseAnchorScreen = baseAnchorScreen,
                ScreenPos = baseAnchorScreen,
                PosStiffness = 5.5f,
                Zoom = MathHelper.Lerp(1.00f, 1.06f, ease),
                ZoomStiffness = 5.0f,
                Vignette = MathHelper.Lerp(0.18f, 0.36f, ease),
            };
        }

        Vector2 projectedPlayer2D = Ult3DProjection.Project(
            playerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            out _
        );
        Vector2 softFollow = (projectedPlayer2D - safeFrameOrigin) * 0.36f;
        float followLen = softFollow.Length();
        if (followLen > 165f)
            softFollow *= 165f / followLen;

        return EvaluateActiveCamera(
            isSwinging,
            swingType,
            swingTimer,
            prePhaseEndTick,
            coilEndTick,
            blurEndTick,
            lockedFacingDir,
            baseAnchorScreen,
            softFollow
        );
    }

    private CameraDirective EvaluateResurgeCamera(
        int swingTimer,
        int coilEndTick,
        int lockedFacingDir,
        Vector2 resurgeAnchor,
        Vector2 currentLockedScreenPos,
        float currentZoom,
        float currentVignette,
        float currentAppliedZoom
    )
    {
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Matrix targetView = UltimateFinisherBridge.ResolveResurgeViewTransform(
            currentAppliedZoom,
            screenSize,
            out _
        );
        Vector2 resurgeScreen = ComputeResurgeFrameScreenPos(
            resurgeAnchor,
            lockedFacingDir,
            screenSize,
            targetView
        );
        if (swingTimer >= coilEndTick)
        {
            return new CameraDirective
            {
                Mode = DirectiveMode.HoldAt,
                ScreenPos = resurgeScreen,
                Zoom = 1.00f,
                Vignette = 0.52f,
            };
        }

        if (!resurgeCamStartCaptured)
        {
            resurgeCamStartCaptured = true;
            resurgeCamStartScreenPos = currentLockedScreenPos;
            resurgeCamStartZoom = currentZoom;
            resurgeCamStartVignette = currentVignette;
        }

        float t = MathHelper.Clamp(swingTimer / (float)Math.Max(1, coilEndTick), 0f, 1f);
        float ease = Ult3DProjection.EaseOutCubic(t);
        return new CameraDirective
        {
            Mode = DirectiveMode.Exact,
            ScreenPos = Vector2.Lerp(resurgeCamStartScreenPos, resurgeScreen, ease),
            Zoom = MathHelper.Lerp(resurgeCamStartZoom, 1.00f, ease),
            Vignette = MathHelper.Lerp(resurgeCamStartVignette, 0.52f, ease),
        };
    }

    private static CameraDirective EvaluateActiveCamera(
        bool isSwinging,
        int swingType,
        int swingTimer,
        int prePhaseEndTick,
        int coilEndTick,
        int blurEndTick,
        int lockedFacingDir,
        Vector2 baseAnchorScreen,
        Vector2 softFollow
    )
    {
        Vector2 lookAhead = new(lockedFacingDir * 18f, 0f);
        float posStiffness = 8.2f;
        float desiredZoom = 1.045f;
        float zoomStiffness = 6.0f;
        float desiredVignette = 0.32f;

        if (isSwinging)
        {
            if (swingType == 0 || swingType == 1)
            {
                ComputePreemptiveCamera(
                    swingType,
                    swingTimer,
                    prePhaseEndTick,
                    coilEndTick,
                    blurEndTick,
                    lockedFacingDir,
                    ref lookAhead,
                    ref posStiffness,
                    ref desiredZoom,
                    ref zoomStiffness,
                    ref desiredVignette
                );
            }
            else if (swingType == 2)
            {
                ComputeCrashCamera(
                    swingTimer,
                    coilEndTick,
                    blurEndTick,
                    ref lookAhead,
                    ref posStiffness,
                    ref desiredZoom,
                    ref zoomStiffness,
                    ref desiredVignette
                );
            }
        }

        Vector2 desiredScreen = UltCameraController.ClampScreenPosition(
            baseAnchorScreen + softFollow + lookAhead
        );
        return new CameraDirective
        {
            Mode = DirectiveMode.Target,
            UpdateBaseAnchor = true,
            BaseAnchorScreen = baseAnchorScreen,
            ScreenPos = desiredScreen,
            PosStiffness = posStiffness,
            Zoom = desiredZoom,
            ZoomStiffness = zoomStiffness,
            Vignette = desiredVignette,
        };
    }

    private static void ComputePreemptiveCamera(
        int swingType,
        int swingTimer,
        int prePhaseEndTick,
        int coilEndTick,
        int blurEndTick,
        int lockedFacingDir,
        ref Vector2 lookAhead,
        ref float posStiffness,
        ref float desiredZoom,
        ref float zoomStiffness,
        ref float desiredVignette
    )
    {
        Vector2 preLook = new(lockedFacingDir * 24f, swingType == 1 ? 14f : 0f);
        Vector2 realLook =
            swingType == 0 ? new Vector2(lockedFacingDir * 34f, 0f) : new Vector2(-30f, -20f);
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

    private static void ComputeCrashCamera(
        int swingTimer,
        int coilEndTick,
        int blurEndTick,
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
}
