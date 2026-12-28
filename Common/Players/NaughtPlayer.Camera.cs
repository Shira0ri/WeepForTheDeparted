using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer
{
    // Ultimate 3D choreography damped cinematic camera, dynamic zoom, & offscreen warped player state
    public bool UltCameraLocked { get; private set; }
    public Vector2 UltLockedScreenPos => ClampScreenPosition(ultCamCurrentScreenPos);
    public Vector2 UltBaseAnchorScreenPos => ultBaseAnchorScreenPos;
    public Vector2 UltCameraVelocity => ultCamVelocity;
    public Vector2 UltCameraRecoil { get; private set; }
    public float UltCameraZoom { get; private set; } = 1f;
    public float UltCameraAppliedZoom { get; private set; } = 1f;
    public float UltCameraVignetteIntensity { get; private set; }

    internal void RecordUltCameraAppliedZoom(float zoom) =>
        UltCameraAppliedZoom = float.IsFinite(zoom) && Math.Abs(zoom - 1f) > 0.0005f ? zoom : 1f;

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

    private bool ultCameraHeld;
    private Vector2 ultBaseAnchorScreenPos;
    private Vector2 ultCamCurrentScreenPos;
    private Vector2 ultCamDesiredScreenPos;
    private Vector2 ultCamVelocity;
    private float ultCamStiffness = DefaultCameraStiffness;
    private float ultCamDesiredZoom = 1f;
    private float ultCamZoomVel;
    private float ultCamZoomStiffness = DefaultZoomStiffness;
    private float ultCamDesiredVignette;
    private Vector2 ultReleaseStartScreenPos;
    private float ultReleaseStartZoom = 1f;
    private float ultReleaseStartVignette;
    private int ultCameraReleaseTicks;
    private int ultCameraReleaseDuration = CameraReleaseDurationTicks;
    private ulong lastUltCameraTick = ulong.MaxValue;
    public int OctoboltVignetteTimer { get; private set; }
    public float OctoboltVignetteAlpha =>
        OctoboltVignetteTimer > 0
            ? WeepOctoboltTuning.RiftVignetteMaxAlpha
                * (OctoboltVignetteTimer / (float)WeepOctoboltTuning.RiftVignetteTicks)
            : 0f;

    public bool IsUltVisualActive { get; set; }
    public int ActiveUltProjIndex { get; set; } = -1;
    private ulong lastUltScanTick = ulong.MaxValue;

    internal SlashedDreamUltimate? FindActiveUltimate()
    {
        if (ActiveUltProjIndex >= 0 && ActiveUltProjIndex < Main.maxProjectiles)
        {
            Projectile cached = Main.projectile[ActiveUltProjIndex];
            if (
                cached.active
                && cached.ModProjectile is SlashedDreamUltimate cachedUlt
                && cachedUlt.Owner == Player
            )
                return cachedUlt;
        }

        if (!IsUltVisualActive && !IsInUltimate)
            return null;

        if (lastUltScanTick == Main.GameUpdateCount)
            return null;
        lastUltScanTick = Main.GameUpdateCount;

        int ultType = WeepProjectileKinds.SlashedDreamUltimateType;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && p.type == ultType
                && p.ModProjectile is SlashedDreamUltimate scannedUlt
                && scannedUlt.Owner == Player
            )
            {
                ActiveUltProjIndex = i;
                return scannedUlt;
            }
        }

        return null;
    }

    internal bool TryGetActiveUltimatePrimaryTarget(out NPC? primary)
    {
        SlashedDreamUltimate? ult = FindActiveUltimate();
        primary = ult?.FindPrimaryTarget();
        return ult != null;
    }

    public static Vector2 ClampScreenPosition(Vector2 pos)
    {
        float maxX = Math.Max(0f, Main.maxTilesX * 16f - Main.screenWidth);
        float maxY = Math.Max(0f, Main.maxTilesY * 16f - Main.screenHeight);
        return new Vector2(MathHelper.Clamp(pos.X, 0f, maxX), MathHelper.Clamp(pos.Y, 0f, maxY));
    }

    public void BeginUltCamera(Vector2 initialScreenPos, Vector2 baseAnchorScreenPos)
    {
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer)
        {
            ChrysosJuice.TriggerLetterbox(
                ScreenBreakFinisherTuning.UltLetterboxFraction,
                ScreenBreakFinisherTuning.UltLetterboxFadeInTicks,
                ScreenBreakFinisherTuning.UltLetterboxHoldTicks,
                ScreenBreakFinisherTuning.UltLetterboxFadeOutTicks
            );
            Ult3DRenderHandle.ResetSessionHealth();
        }
        UltCameraLocked = true;
        ultCameraHeld = false;
        ultBaseAnchorScreenPos = ClampScreenPosition(baseAnchorScreenPos);
        ultCamCurrentScreenPos = ClampScreenPosition(initialScreenPos);
        ultCamDesiredScreenPos = ultBaseAnchorScreenPos;
        ultCamVelocity = Vector2.Zero;
        ultCamStiffness = BeginCameraStiffness;
        UltCameraRecoil = Vector2.Zero;
        UltCameraZoom = 1f;
        UltCameraAppliedZoom = 1f;
        ultCamDesiredZoom = BeginDesiredZoom;
        ultCamZoomVel = 0f;
        ultCamZoomStiffness = BeginZoomStiffness;
        UltCameraVignetteIntensity = 0f;
        ultCamDesiredVignette = BeginDesiredVignette;
        ultCameraReleaseTicks = 0;
        lastUltCameraTick = Main.GameUpdateCount;
    }

    public void SetUltCameraTarget(
        Vector2 desiredScreenPos,
        float posStiffness,
        float desiredZoom,
        float zoomStiffness,
        float desiredVignette
    )
    {
        ultCamDesiredScreenPos = ClampScreenPosition(desiredScreenPos);
        ultCamStiffness = MathHelper.Clamp(posStiffness, MinCameraStiffness, MaxCameraStiffness);
        ultCamDesiredZoom = MathHelper.Clamp(desiredZoom, MinTargetZoom, MaxTargetZoom);
        ultCamZoomStiffness = MathHelper.Clamp(
            zoomStiffness,
            MinCameraStiffness,
            MaxCameraStiffness
        );
        ultCamDesiredVignette = MathHelper.Clamp(desiredVignette, 0f, 1f);
    }

    public void SetUltCameraExact(Vector2 screenPos, float zoom, float vignette)
    {
        ultCameraHeld = false;
        Vector2 clamped = ClampScreenPosition(screenPos);
        ultCamCurrentScreenPos = clamped;
        ultCamDesiredScreenPos = clamped;
        ultCamVelocity = Vector2.Zero;
        UltCameraRecoil = Vector2.Zero;
        float clampedZoom = MathHelper.Clamp(zoom, MinTargetZoom, MaxTargetZoom);
        UltCameraZoom = clampedZoom;
        ultCamDesiredZoom = clampedZoom;
        ultCamZoomVel = 0f;
        float clampedVignette = MathHelper.Clamp(vignette, 0f, 1f);
        UltCameraVignetteIntensity = clampedVignette;
        ultCamDesiredVignette = clampedVignette;
    }

    public void HoldUltCameraAt(Vector2 screenPos, float zoom = 1f, float? vignette = null)
    {
        ultCameraHeld = true;
        Vector2 clamped = ClampScreenPosition(screenPos);
        ultCamCurrentScreenPos = clamped;
        ultCamDesiredScreenPos = clamped;
        ultCamVelocity = Vector2.Zero;
        UltCameraRecoil = Vector2.Zero;
        float clampedZoom = MathHelper.Clamp(zoom, MinTargetZoom, MaxTargetZoom);
        UltCameraZoom = clampedZoom;
        ultCamDesiredZoom = clampedZoom;
        ultCamZoomVel = 0f;
        if (vignette.HasValue)
        {
            float clampedVignette = MathHelper.Clamp(vignette.Value, 0f, 1f);
            UltCameraVignetteIntensity = clampedVignette;
            ultCamDesiredVignette = clampedVignette;
        }
    }

    public void HoldUltCamera()
    {
        if (ultCameraHeld)
            return;

        HoldUltCameraAt(ultCamCurrentScreenPos + UltCameraRecoil, UltCameraZoom);
    }

    public void UpdateUltBaseAnchor(Vector2 baseAnchorScreenPos)
    {
        ultBaseAnchorScreenPos = ClampScreenPosition(baseAnchorScreenPos);
    }

    public void PunchUltCameraZoom(float zoomVelocityKick, float immediateDelta = 0f)
    {
        if (ultCameraHeld)
            return;
        UltCameraZoom = MathHelper.Clamp(
            UltCameraZoom + immediateDelta,
            MinPunchZoom,
            MaxPunchZoom
        );
        ultCamZoomVel += zoomVelocityKick;
    }

    public void LockUltCamera(Vector2 screenPos)
    {
        BeginUltCamera(screenPos, screenPos);
    }

    public void AddUltCameraRecoil(Vector2 impulse)
    {
        if (ultCameraHeld)
            return;
        UltCameraRecoil += impulse;
        if (UltCameraRecoil.LengthSquared() > MaxCameraRecoilPx * MaxCameraRecoilPx)
        {
            UltCameraRecoil = Vector2.Normalize(UltCameraRecoil) * MaxCameraRecoilPx;
        }
    }

    private static Vector2 StepCriticallyDampedSpring(
        Vector2 current,
        ref Vector2 velocity,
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
        Vector2 nextPos = (f * current + dt * velocity + hhoo * target) * detInv;
        velocity = (velocity + hoo * (target - current)) * detInv;
        return nextPos;
    }

    private static float StepCriticallyDampedSpring(
        float current,
        ref float velocity,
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
        float nextVal = (f * current + dt * velocity + hhoo * target) * detInv;
        velocity = (velocity + hoo * (target - current)) * detInv;
        return nextVal;
    }

    public void ReleaseUltCamera(bool immediate = false)
    {
        ultCameraHeld = false;
        if (UltCameraLocked && !Main.dedServ && Player.whoAmI == Main.myPlayer)
            ChrysosJuice.TriggerLetterbox(0f, 0, 0, 0);
        if (immediate || !UltCameraLocked)
        {
            UltCameraLocked = false;
            UltCameraRecoil = Vector2.Zero;
            ultCamVelocity = Vector2.Zero;
            ultCamZoomVel = 0f;
            UltCameraZoom = 1f;
            UltCameraAppliedZoom = 1f;
            ultCamDesiredZoom = 1f;
            UltCameraVignetteIntensity = 0f;
            ultCamDesiredVignette = 0f;
            ultCameraReleaseTicks = 0;
            return;
        }

        ultReleaseStartScreenPos = ClampScreenPosition(ultCamCurrentScreenPos + UltCameraRecoil);
        ultReleaseStartZoom = UltCameraZoom;
        ultReleaseStartVignette = UltCameraVignetteIntensity;
        UltCameraLocked = false;
        UltCameraRecoil = Vector2.Zero;
        ultCamVelocity = Vector2.Zero;
        ultCamZoomVel = 0f;
        ultCameraReleaseDuration = CameraReleaseDurationTicks;
        ultCameraReleaseTicks = ultCameraReleaseDuration;
        lastUltCameraTick = Main.GameUpdateCount;
    }

    public void AddOctoboltCameraPunch(Vector2 worldOrigin, float baseStrength)
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || UltCameraLocked)
            return;

        float dist = Vector2.Distance(Player.Center, worldOrigin);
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

    public void TriggerOctoboltImpactVignette()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer || UltCameraLocked)
            return;

        OctoboltVignetteTimer = WeepOctoboltTuning.RiftVignetteTicks;
    }

    public void ResetUltVisualAndCameraState(bool immediateCamera = true)
    {
        IsUltVisualActive = false;
        ActiveUltProjIndex = -1;
        lastUltScanTick = ulong.MaxValue;
        OctoboltVignetteTimer = 0;
        ReleaseUltCamera(immediateCamera);
    }

    public override void ModifyScreenPosition()
    {
        if (Main.dedServ || Main.gameMenu || Player.whoAmI != Main.myPlayer)
            return;

        if (UltCameraLocked)
        {
            Main.screenPosition = ClampScreenPosition(ultCamCurrentScreenPos + UltCameraRecoil);
        }
        else if (ultCameraReleaseTicks > 0)
        {
            if (lastUltCameraTick != Main.GameUpdateCount && !Main.gamePaused)
            {
                lastUltCameraTick = Main.GameUpdateCount;
                ultCameraReleaseTicks--;
                float releaseProg =
                    1f - (ultCameraReleaseTicks / (float)Math.Max(1, ultCameraReleaseDuration));
                float releaseEase = Ult3DProjection.EaseOutCubic(releaseProg);
                UltCameraZoom = MathHelper.Lerp(ultReleaseStartZoom, 1f, releaseEase);
                UltCameraVignetteIntensity = MathHelper.Lerp(
                    ultReleaseStartVignette,
                    0f,
                    releaseEase
                );
            }

            float progress =
                1f - (ultCameraReleaseTicks / (float)Math.Max(1, ultCameraReleaseDuration));
            float eased = Ult3DProjection.EaseOutCubic(progress);
            var blended = Vector2.Lerp(ultReleaseStartScreenPos, Main.screenPosition, eased);
            Main.screenPosition = ClampScreenPosition(blended);

            if (ultCameraReleaseTicks <= 0)
            {
                UltCameraZoom = 1f;
                UltCameraVignetteIntensity = 0f;
            }
        }
    }
}
