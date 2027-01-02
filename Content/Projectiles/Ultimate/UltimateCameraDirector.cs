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
    internal readonly struct CameraEvalInput
    {
        public bool IsSheathing { get; init; }
        public bool HiddenCameraReleased { get; init; }
        public bool IsSwinging { get; init; }
        public int SwingType { get; init; }
        public int SwingTimer { get; init; }
        public int PrePhaseEndTick { get; init; }
        public int CoilEndTick { get; init; }
        public int BlurEndTick { get; init; }
        public int Timer { get; init; }
        public int UnsheathDuration { get; init; }
        public int LockedFacingDir { get; init; }
        public Vector2 UltOrigin { get; init; }
        public Vector2 SafeFrameOrigin { get; init; }
        public UltCoord3D PlayerPos3D { get; init; }
        public Vector2? PrimaryTargetCenter { get; init; }
        public Vector2 ResurgeAnchor { get; init; }
        public Vector2 CurrentLockedScreenPos { get; init; }
        public float CurrentZoom { get; init; }
        public float CurrentVignette { get; init; }
        public float CurrentAppliedZoom { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct CameraDirective
    {
        public DirectiveMode Mode { get; init; }
        public Vector2 ScreenPos { get; init; }
        public float PosStiffness { get; init; }
        public float Zoom { get; init; }
        public float ZoomStiffness { get; init; }
        public float Vignette { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    private readonly record struct ActiveCameraParams(
        Vector2 LookAhead,
        float PosStiffness,
        float Zoom,
        float ZoomStiffness,
        float Vignette
    );

    private Vector2 resurgeCamStartScreenPos;
    private float resurgeCamStartZoom = 1f;
    private float resurgeCamStartVignette = 0.36f;
    private bool resurgeCamStartCaptured;
    private uint cachedPrimaryTargetTick = uint.MaxValue;
    private int cachedPrimaryTargetSlot = -1;
    private uint cachedPrimaryTargetGen;

    internal bool HiddenCameraReleased { get; set; }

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

    internal NPC? ResolvePrimaryTarget(
        uint tick,
        Func<NPC?> findPrimaryTarget,
        Func<NPC, uint> getSpawnGeneration
    )
    {
        if (
            TryGetCachedPrimaryTarget(tick, out NPC? cached, out uint expectedGen)
            && (
                cached == null
                || (
                    UltimateStrikePlanner.IsValidUltimateTarget(cached)
                    && getSpawnGeneration(cached) == expectedGen
                )
            )
        )
            return cached;

        NPC? target = findPrimaryTarget();
        CachePrimaryTarget(
            tick,
            target != null ? target.whoAmI : -1,
            target != null ? getSpawnGeneration(target) : 0u
        );
        return target;
    }

    internal static Vector2 ComputeResurgeFrameScreenPos(
        Vector2 targetWorld,
        int facingDir,
        Vector2 screenSize,
        Matrix targetViewTransform
    )
    {
        Vector2 epicenterScreen = ScreenBreakKinetics.GetEpicenterScreenPos(screenSize, facingDir);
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

    internal CameraDirective Evaluate(in CameraEvalInput input)
    {
        if (input.IsSheathing)
        {
            return input.HiddenCameraReleased
                ? default
                : new CameraDirective { Mode = DirectiveMode.Hold };
        }

        if (input.IsSwinging && input.SwingType == 3)
            return EvaluateResurgeCamera(in input);

        Vector2 baseAnchorScreen = ComputeCombatAnchorScreenPos(
            input.UltOrigin,
            input.PrimaryTargetCenter
        );
        if (input.Timer <= input.UnsheathDuration)
        {
            float ease = Ult3DProjection.EaseInOutQuart(
                MathHelper.Clamp(input.Timer / (float)input.UnsheathDuration, 0f, 1f)
            );
            return new CameraDirective
            {
                Mode = DirectiveMode.Target,
                ScreenPos = baseAnchorScreen,
                PosStiffness = 5.5f,
                Zoom = MathHelper.Lerp(1.00f, 1.06f, ease),
                ZoomStiffness = 5.0f,
                Vignette = MathHelper.Lerp(0.18f, 0.36f, ease),
            };
        }

        Vector2 projectedPlayer2D = Ult3DProjection.Project(
            input.PlayerPos3D,
            input.SafeFrameOrigin,
            input.LockedFacingDir,
            out _
        );
        Vector2 softFollow = (projectedPlayer2D - input.SafeFrameOrigin) * 0.36f;
        float followLen = softFollow.Length();
        if (followLen > 165f)
            softFollow *= 165f / followLen;

        return EvaluateActiveCamera(in input, baseAnchorScreen, softFollow);
    }

    private CameraDirective EvaluateResurgeCamera(in CameraEvalInput input)
    {
        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Matrix targetView = UltimateFinisherBridge.ResolveResurgeViewTransform(
            input.CurrentAppliedZoom,
            screenSize,
            out _
        );
        Vector2 resurgeScreen = ComputeResurgeFrameScreenPos(
            input.ResurgeAnchor,
            input.LockedFacingDir,
            screenSize,
            targetView
        );
        if (input.SwingTimer >= input.CoilEndTick)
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
            resurgeCamStartScreenPos = input.CurrentLockedScreenPos;
            resurgeCamStartZoom = input.CurrentZoom;
            resurgeCamStartVignette = input.CurrentVignette;
        }

        float t = MathHelper.Clamp(
            input.SwingTimer / (float)Math.Max(1, input.CoilEndTick),
            0f,
            1f
        );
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
        in CameraEvalInput input,
        Vector2 baseAnchorScreen,
        Vector2 softFollow
    )
    {
        ActiveCameraParams active = new(
            new Vector2(input.LockedFacingDir * 18f, 0f),
            PosStiffness: 8.2f,
            Zoom: 1.045f,
            ZoomStiffness: 6.0f,
            Vignette: 0.32f
        );

        if (input.IsSwinging)
        {
            if (input.SwingType is 0 or 1)
                active = ComputePreemptiveCamera(in input);
            else if (input.SwingType == 2)
                active = ComputeCrashCamera(in input);
        }

        Vector2 desiredScreen = UltCameraController.ClampScreenPosition(
            baseAnchorScreen + softFollow + active.LookAhead
        );
        return new CameraDirective
        {
            Mode = DirectiveMode.Target,
            ScreenPos = desiredScreen,
            PosStiffness = active.PosStiffness,
            Zoom = active.Zoom,
            ZoomStiffness = active.ZoomStiffness,
            Vignette = active.Vignette,
        };
    }

    private static ActiveCameraParams ComputePreemptiveCamera(in CameraEvalInput input)
    {
        Vector2 preLook = new(input.LockedFacingDir * 24f, input.SwingType == 1 ? 14f : 0f);
        Vector2 realLook =
            input.SwingType == 0
                ? new Vector2(input.LockedFacingDir * 34f, 0f)
                : new Vector2(-30f, -20f);

        if (input.SwingTimer <= input.PrePhaseEndTick)
            return new(preLook, 7.2f, 1.045f, 7.0f, 0.34f);
        if (input.SwingTimer < input.CoilEndTick)
            return new(realLook, 9.5f, 1.06f, 8.5f, 0.42f);
        if (input.SwingTimer <= input.BlurEndTick)
            return new(realLook * 0.65f, 4.6f, 1.005f, 10.5f, 0.56f);
        return new(realLook * 0.75f, 8.6f, 1.035f, 6.5f, 0.36f);
    }

    private static ActiveCameraParams ComputeCrashCamera(in CameraEvalInput input)
    {
        var crashLook = new Vector2(24f, 26f);
        if (input.SwingTimer < input.CoilEndTick)
            return new(crashLook, 9.2f, 1.065f, 8.5f, 0.46f);
        if (input.SwingTimer <= input.BlurEndTick)
            return new(crashLook * 0.6f, 4.5f, 0.995f, 11.0f, 0.62f);
        return new(new Vector2(18f, 10f), 8.4f, 1.04f, 6.5f, 0.38f);
    }
}
