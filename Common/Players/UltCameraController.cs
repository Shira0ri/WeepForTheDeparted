using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned damped cinematic camera, zoom, recoil, and vignette controller for NaughtPlayer.
/// Pure 0-cycle leaf with zero combat-peer SCC references.
/// </summary>
internal sealed class UltCameraController
{
    private const float DefaultCameraStiffness = 7.5f;
    private const float DefaultZoomStiffness = 6.5f;
    private const float BeginCameraStiffness = 6.2f;
    private const float BeginDesiredZoom = 1.04f;
    private const float BeginZoomStiffness = 5.5f;
    private const float BeginDesiredVignette = 0.28f;
    private const float MinCameraStiffness = 2.5f;
    private const float MaxCameraStiffness = 16f;
    private const float MinTargetZoom = 0.95f;
    private const float MaxTargetZoom = 1.09f;
    private const float MinPunchZoom = 0.94f;
    private const float MaxPunchZoom = 1.10f;
    private const float MaxCameraRecoilPx = 34f;
    private const int CameraReleaseDurationTicks = 18;

    private bool held;
    private Vector2 baseAnchorScreenPos;
    private Vector2 currentScreenPos;
    private Vector2 desiredScreenPos;
    private Vector2 velocity;
    private float stiffness = DefaultCameraStiffness;
    private float desiredZoom = 1f;
    private float zoomVelocity;
    private float zoomStiffness = DefaultZoomStiffness;
    private float desiredVignette;
    private Vector2 releaseStartScreenPos;
    private float releaseStartZoom = 1f;
    private float releaseStartVignette;
    private int releaseTicks;
    private int releaseDuration = CameraReleaseDurationTicks;
    private ulong lastCameraTick = ulong.MaxValue;

    internal bool Locked { get; private set; }
    internal Vector2 LockedScreenPos => ClampScreenPosition(currentScreenPos);
    internal Vector2 BaseAnchorScreenPos => baseAnchorScreenPos;
    internal Vector2 Velocity => velocity;
    internal Vector2 Recoil { get; private set; }
    internal float Zoom { get; private set; } = 1f;
    internal float AppliedZoom { get; private set; } = 1f;
    internal float VignetteIntensity { get; private set; }
    internal int OctoboltVignetteTimer { get; private set; }

    internal float OctoboltVignetteAlpha =>
        OctoboltVignetteTimer > 0
            ? WeepOctoboltTuning.RiftVignetteMaxAlpha
                * (OctoboltVignetteTimer / (float)WeepOctoboltTuning.RiftVignetteTicks)
            : 0f;

    internal void RecordAppliedZoom(float zoom) =>
        AppliedZoom = float.IsFinite(zoom) && Math.Abs(zoom - 1f) > 0.0005f ? zoom : 1f;

    internal static Vector2 ClampScreenPosition(Vector2 pos)
    {
        float maxX = Math.Max(0f, Main.maxTilesX * 16f - Main.screenWidth);
        float maxY = Math.Max(0f, Main.maxTilesY * 16f - Main.screenHeight);
        return new Vector2(MathHelper.Clamp(pos.X, 0f, maxX), MathHelper.Clamp(pos.Y, 0f, maxY));
    }

    internal void Begin(Vector2 initialScreenPos, Vector2 anchorScreenPos, bool isLocalClient)
    {
        if (isLocalClient)
        {
            ChrysosJuice.TriggerLetterbox(
                ScreenBreakFinisherTuning.UltLetterboxFraction,
                ScreenBreakFinisherTuning.UltLetterboxFadeInTicks,
                ScreenBreakFinisherTuning.UltLetterboxHoldTicks,
                ScreenBreakFinisherTuning.UltLetterboxFadeOutTicks
            );
        }

        Locked = true;
        held = false;
        baseAnchorScreenPos = ClampScreenPosition(anchorScreenPos);
        currentScreenPos = ClampScreenPosition(initialScreenPos);
        desiredScreenPos = baseAnchorScreenPos;
        velocity = Vector2.Zero;
        stiffness = BeginCameraStiffness;
        Recoil = Vector2.Zero;
        Zoom = 1f;
        AppliedZoom = 1f;
        desiredZoom = BeginDesiredZoom;
        zoomVelocity = 0f;
        zoomStiffness = BeginZoomStiffness;
        VignetteIntensity = 0f;
        desiredVignette = BeginDesiredVignette;
        releaseTicks = 0;
        lastCameraTick = Main.GameUpdateCount;
    }

    internal void SetTarget(
        Vector2 targetScreenPos,
        float posStiffness,
        float targetZoom,
        float targetZoomStiffness,
        float targetVignette
    )
    {
        desiredScreenPos = ClampScreenPosition(targetScreenPos);
        stiffness = MathHelper.Clamp(posStiffness, MinCameraStiffness, MaxCameraStiffness);
        desiredZoom = MathHelper.Clamp(targetZoom, MinTargetZoom, MaxTargetZoom);
        zoomStiffness = MathHelper.Clamp(
            targetZoomStiffness,
            MinCameraStiffness,
            MaxCameraStiffness
        );
        desiredVignette = MathHelper.Clamp(targetVignette, 0f, 1f);
    }

    internal void SetExact(Vector2 screenPos, float zoom, float vignette)
    {
        held = false;
        Vector2 clamped = ClampScreenPosition(screenPos);
        currentScreenPos = clamped;
        desiredScreenPos = clamped;
        velocity = Vector2.Zero;
        Recoil = Vector2.Zero;
        float clampedZoom = MathHelper.Clamp(zoom, MinTargetZoom, MaxTargetZoom);
        Zoom = clampedZoom;
        desiredZoom = clampedZoom;
        zoomVelocity = 0f;
        float clampedVignette = MathHelper.Clamp(vignette, 0f, 1f);
        VignetteIntensity = clampedVignette;
        desiredVignette = clampedVignette;
    }

    internal void HoldAt(Vector2 screenPos, float zoom = 1f, float? vignette = null)
    {
        held = true;
        Vector2 clamped = ClampScreenPosition(screenPos);
        currentScreenPos = clamped;
        desiredScreenPos = clamped;
        velocity = Vector2.Zero;
        Recoil = Vector2.Zero;
        float clampedZoom = MathHelper.Clamp(zoom, MinTargetZoom, MaxTargetZoom);
        Zoom = clampedZoom;
        desiredZoom = clampedZoom;
        zoomVelocity = 0f;
        if (vignette.HasValue)
        {
            float clampedVignette = MathHelper.Clamp(vignette.Value, 0f, 1f);
            VignetteIntensity = clampedVignette;
            desiredVignette = clampedVignette;
        }
    }

    internal void Hold()
    {
        if (held)
            return;

        HoldAt(currentScreenPos + Recoil, Zoom);
    }

    internal void UpdateBaseAnchor(Vector2 anchorScreenPos)
    {
        baseAnchorScreenPos = ClampScreenPosition(anchorScreenPos);
    }

    internal void PunchZoom(float zoomVelocityKick, float immediateDelta = 0f)
    {
        if (held)
            return;

        Zoom = MathHelper.Clamp(Zoom + immediateDelta, MinPunchZoom, MaxPunchZoom);
        zoomVelocity += zoomVelocityKick;
    }

    internal void Lock(Vector2 screenPos, bool isLocalClient) =>
        Begin(screenPos, screenPos, isLocalClient);

    internal void AddRecoil(Vector2 impulse)
    {
        if (held)
            return;

        Recoil += impulse;
        if (Recoil.LengthSquared() > MaxCameraRecoilPx * MaxCameraRecoilPx)
            Recoil = Vector2.Normalize(Recoil) * MaxCameraRecoilPx;
    }

    internal void Release(bool immediate, bool isLocalClient)
    {
        held = false;
        if (Locked && isLocalClient)
            ChrysosJuice.TriggerLetterbox(0f, 0, 0, 0);

        if (immediate || !Locked)
        {
            Locked = false;
            Recoil = Vector2.Zero;
            velocity = Vector2.Zero;
            zoomVelocity = 0f;
            Zoom = 1f;
            AppliedZoom = 1f;
            desiredZoom = 1f;
            VignetteIntensity = 0f;
            desiredVignette = 0f;
            releaseTicks = 0;
            return;
        }

        releaseStartScreenPos = ClampScreenPosition(currentScreenPos + Recoil);
        releaseStartZoom = Zoom;
        releaseStartVignette = VignetteIntensity;
        Locked = false;
        Recoil = Vector2.Zero;
        velocity = Vector2.Zero;
        zoomVelocity = 0f;
        releaseDuration = CameraReleaseDurationTicks;
        releaseTicks = releaseDuration;
        lastCameraTick = Main.GameUpdateCount;
    }

    internal void AddOctoboltPunch(
        Vector2 playerCenter,
        Vector2 worldOrigin,
        float baseStrength,
        bool isLocalClient
    )
    {
        if (!isLocalClient || Locked)
            return;

        float dist = Vector2.Distance(playerCenter, worldOrigin);
        float taper =
            1f
            - ChrysosEasing.SmoothStep(
                (dist - WeepOctoboltTuning.RiftCameraTaperStartPx)
                    / (
                        WeepOctoboltTuning.RiftCameraTaperEndPx
                        - WeepOctoboltTuning.RiftCameraTaperStartPx
                    )
            );
        if (taper <= 0.01f)
            return;

        ChrysosCamera.SetDominantRumble(
            Math.Min(WeepOctoboltTuning.RiftCameraPunchMaxPx, baseStrength * taper),
            WeepOctoboltTuning.RiftCameraRumbleTicks
        );
    }

    internal void TriggerOctoboltImpactVignette(bool isLocalClient)
    {
        if (!isLocalClient || Locked)
            return;

        OctoboltVignetteTimer = WeepOctoboltTuning.RiftVignetteTicks;
    }

    internal void Reset(bool immediate, bool isLocalClient)
    {
        OctoboltVignetteTimer = 0;
        Release(immediate, isLocalClient);
    }

    internal void UpdateLocalPresentation()
    {
        if (OctoboltVignetteTimer > 0)
            OctoboltVignetteTimer--;

        if (Recoil.LengthSquared() > 0.01f)
        {
            Recoil *= 0.80f;
            if (Recoil.LengthSquared() < 0.04f)
                Recoil = Vector2.Zero;
        }

        if (!Locked || held)
            return;

        const float dt = 1f / 60f;
        currentScreenPos = ClampScreenPosition(
            StepCriticallyDampedSpring(
                currentScreenPos,
                ref velocity,
                desiredScreenPos,
                stiffness,
                dt
            )
        );
        Zoom = MathHelper.Clamp(
            StepCriticallyDampedSpring(Zoom, ref zoomVelocity, desiredZoom, zoomStiffness, dt),
            MinPunchZoom,
            MaxPunchZoom
        );
        VignetteIntensity = MathHelper.Lerp(VignetteIntensity, desiredVignette, 0.14f);
    }

    internal void ApplyToScreenPosition(ref Vector2 screenPosition)
    {
        if (Locked)
        {
            screenPosition = ClampScreenPosition(currentScreenPos + Recoil);
        }
        else if (releaseTicks > 0)
        {
            if (lastCameraTick != Main.GameUpdateCount && !Main.gamePaused)
            {
                lastCameraTick = Main.GameUpdateCount;
                releaseTicks--;
                float releaseProg = 1f - (releaseTicks / (float)Math.Max(1, releaseDuration));
                float releaseEase = EaseOutCubic(releaseProg);
                Zoom = MathHelper.Lerp(releaseStartZoom, 1f, releaseEase);
                VignetteIntensity = MathHelper.Lerp(releaseStartVignette, 0f, releaseEase);
            }

            float progress = 1f - (releaseTicks / (float)Math.Max(1, releaseDuration));
            float eased = EaseOutCubic(progress);
            var blended = Vector2.Lerp(releaseStartScreenPos, screenPosition, eased);
            screenPosition = ClampScreenPosition(blended);

            if (releaseTicks <= 0)
            {
                Zoom = 1f;
                VignetteIntensity = 0f;
            }
        }
    }

    private static float EaseOutCubic(float t)
    {
        float u = 1f - MathHelper.Clamp(t, 0f, 1f);
        return 1f - u * u * u;
    }

    private static Vector2 StepCriticallyDampedSpring(
        Vector2 current,
        ref Vector2 vel,
        Vector2 target,
        float omega,
        float dt
    )
    {
        float f = 1f + 2f * dt * omega;
        float oo = omega * omega;
        float hoo = dt * oo;
        float hhoo = dt * hoo;
        float detInv = 1f / (f + hhoo);
        Vector2 nextPos = (f * current + dt * vel + hhoo * target) * detInv;
        vel = (vel + hoo * (target - current)) * detInv;
        return nextPos;
    }

    private static float StepCriticallyDampedSpring(
        float current,
        ref float vel,
        float target,
        float omega,
        float dt
    )
    {
        float f = 1f + 2f * dt * omega;
        float oo = omega * omega;
        float hoo = dt * oo;
        float hhoo = dt * hoo;
        float detInv = 1f / (f + hhoo);
        float nextVal = (f * current + dt * vel + hhoo * target) * detInv;
        vel = (vel + hoo * (target - current)) * detInv;
        return nextVal;
    }
}
