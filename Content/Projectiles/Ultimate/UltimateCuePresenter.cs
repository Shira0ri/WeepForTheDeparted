using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

internal sealed class UltimateCuePresenter
{
    private bool musicStartedForAudience;

    internal Vector2 FinisherFocal { get; set; }

    internal Vector2 ResolveFinisherFocal(Vector2 ultOrigin) =>
        FinisherFocal != Vector2.Zero ? FinisherFocal : ultOrigin;

    internal static void ApplyDomainFlashPulse(float anomalyPulse, float negativeFlash) =>
        UltimateFinisherBridge.ApplyDomainFlashPulse(anomalyPulse, negativeFlash);

    internal static void StartUltMusic(int ownerSlot, uint castId) =>
        UltimateFinisherBridge.StartUltMusic(ownerSlot, castId);

    internal static void EndPresentation(int ownerSlot, uint castId) =>
        UltimateFinisherBridge.EndPresentation(ownerSlot, castId);

    internal static void SetSinglePlayerMusicSilence(float value) =>
        UltimateFinisherBridge.SetSinglePlayerMusicSilence(value);

    internal static void ResetSinglePlayerDismemberReassemble() =>
        UltimateFinisherBridge.ResetSinglePlayerDismemberReassemble();

    internal static bool IsFinisherPresentingFor(int ownerSlot) =>
        UltimateFinisherBridge.IsFinisherPresentingFor(ownerSlot);

    internal static Matrix ResolveResurgeViewTransform(
        float? appliedZoom,
        Vector2 screenSize,
        out float zoom
    ) => UltimateFinisherBridge.ResolveResurgeViewTransform(appliedZoom, screenSize, out zoom);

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

    internal static void SpawnUnsheathPetals(int ownerSlot) =>
        UltimateVfxPresenter.SpawnUnsheathPetals(ownerSlot);

    internal static void SpawnResurgeTargetDust(int ownerSlot, Vector2 targetCenter) =>
        UltimateVfxPresenter.SpawnResurgeTargetDust(ownerSlot, targetCenter);

    internal static void SpawnImpactVisuals(int ownerSlot, Vector2 pos, bool isResurge) =>
        UltimateVfxPresenter.SpawnImpactVisuals(ownerSlot, pos, isResurge);

    internal static void SpawnDepartedSiphonTrails(
        int ownerSlot,
        Vector2 sourceCenter,
        Vector2 destCenter,
        int knotsDetonated
    ) =>
        UltimateVfxPresenter.SpawnDepartedSiphonTrails(
            ownerSlot,
            sourceCenter,
            destCenter,
            knotsDetonated
        );

    internal static void SpawnSiphonHealFeedback(
        int ownerSlot,
        Vector2 center,
        Vector2 mountedCenter
    ) => UltimateVfxPresenter.SpawnSiphonHealFeedback(ownerSlot, center, mountedCenter);

    internal static void SpawnSiphonHasteFeedback(
        int ownerSlot,
        Vector2 center,
        Vector2 mountedCenter
    ) => UltimateVfxPresenter.SpawnSiphonHasteFeedback(ownerSlot, center, mountedCenter);

    internal static bool IsSheathPoseActive(int timer, int unsheathDuration, bool isSheathing) =>
        UltimateChoreographyEvaluator.IsSheathPoseActive(timer, unsheathDuration, isSheathing);

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ChoreoFrameRequest(
        int OwnerSlot,
        Vector2 SafeFrameOrigin,
        int LockedFacingDir,
        int Timer,
        int SlashStage,
        int UnsheathDuration,
        int UnsheathWaveTick,
        int UnsheathCueTick,
        int UnsheathGleamEndTick,
        int UnsheathEndGleamStartTick,
        bool IsSwinging,
        int SwingType,
        int SwingTimer,
        int SwingDuration,
        int PrePhaseEndTick,
        int CoilEndTick,
        int BlurEndTick,
        bool IsSheathing,
        int SheathTimer,
        int SheathSlideDuration,
        int SheathGleamDuration,
        int SheathSettleDuration,
        bool IsFastUltimateEnabled,
        float PreemptiveForwardOffset,
        bool ProjectResurgeFromViewport,
        Vector2 ResurgeAnchor,
        float? AppliedZoom
    );

    internal static void UpdateChoreographyFrame(
        UltimateChoreoState choreo,
        Ult3DScene scene,
        Player owner,
        in ChoreoFrameRequest req
    )
    {
        UltimateChoreographyEvaluator.ResurgeSeamGeometry resurgeSeam =
            req.Timer > req.UnsheathDuration
            && !req.IsSheathing
            && req.IsSwinging
            && req.SwingType == 3
                ? ResolveResurgeSeamGeometry(in req)
                : new(Vector2.Zero, Vector2.Zero, Vector2.Zero, Vector2.Zero, 0f, 1f);

        var frameInput = new UltimateChoreographyEvaluator.FrameInput
        {
            OwnerSlot = req.OwnerSlot,
            SafeFrameOrigin = req.SafeFrameOrigin,
            LockedFacingDir = req.LockedFacingDir,
            Timer = req.Timer,
            SlashStage = req.SlashStage,
            UnsheathDuration = req.UnsheathDuration,
            UnsheathWaveTick = req.UnsheathWaveTick,
            UnsheathCueTick = req.UnsheathCueTick,
            UnsheathGleamEndTick = req.UnsheathGleamEndTick,
            UnsheathEndGleamStartTick = req.UnsheathEndGleamStartTick,
            IsSwinging = req.IsSwinging,
            SwingType = req.SwingType,
            SwingTimer = req.SwingTimer,
            SwingDuration = req.SwingDuration,
            PrePhaseEndTick = req.PrePhaseEndTick,
            CoilEndTick = req.CoilEndTick,
            BlurEndTick = req.BlurEndTick,
            IsSheathing = req.IsSheathing,
            SheathTimer = req.SheathTimer,
            SheathSlideDuration = req.SheathSlideDuration,
            SheathGleamDuration = req.SheathGleamDuration,
            SheathSettleDuration = req.SheathSettleDuration,
            IsFastUltimateEnabled = req.IsFastUltimateEnabled,
            PreemptiveForwardOffset = req.PreemptiveForwardOffset,
            ResurgeSeam = resurgeSeam,
        };

        UltimateChoreographyEvaluator.UpdateFrame(choreo, scene, owner, in frameInput);
    }

    private static UltimateChoreographyEvaluator.ResurgeSeamGeometry ResolveResurgeSeamGeometry(
        in ChoreoFrameRequest req
    )
    {
        if (!req.ProjectResurgeFromViewport)
            return UltimateChoreographyEvaluator.ComputeFallbackResurgeSeamGeometry(
                req.ResurgeAnchor,
                req.LockedFacingDir
            );

        Vector2 screenSize = new(Main.screenWidth, Main.screenHeight);
        Matrix viewTransform = ResolveResurgeViewTransform(
            req.AppliedZoom,
            screenSize,
            out float ribbonZoom
        );
        Vector2 screenOrigin = req.AppliedZoom.HasValue
            ? UltimateCameraDirector.ComputeResurgeFrameScreenPos(
                req.ResurgeAnchor,
                req.LockedFacingDir,
                screenSize,
                viewTransform
            )
            : Main.screenPosition;

        var seam = ComputeResurgeSeamPointsForViewport(
            screenOrigin,
            screenSize,
            viewTransform,
            req.LockedFacingDir,
            req.ResurgeAnchor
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

    internal static void PlayKatanaVariantSound(Vector2 center, int variant) =>
        UltimateVfxPresenter.PlayKatanaVariantSound(center, variant);

    internal static void PresentSinglePlayerRainblade(
        Ult3DScene scene,
        int ownerSlot,
        byte variant,
        Vector2 cutCenter,
        float angle,
        ushort targetId,
        uint targetGeneration,
        Vector2 targetSize,
        float flowerDurationScale
    ) =>
        UltimateFinisherBridge.PresentRainbladeImpact(
            new UltimateFinisherBridge.RainbladeImpactEvent
            {
                Scene = scene,
                OwnerSlot = ownerSlot,
                Variant = variant,
                Position = cutCenter,
                Angle = angle,
                Target = targetId,
                TargetGeneration = targetGeneration,
                TargetSize = targetSize,
                FlowerDurationScale = flowerDurationScale,
            }
        );

    internal static void PresentAuthorityResurgeImpact(
        Ult3DScene scene,
        int ownerSlot,
        Vector2 cleaveCenter,
        Vector2 screenOrigin,
        Vector2 screenSize,
        Matrix viewTransform,
        float zoom,
        ushort targetId,
        uint targetGeneration,
        int facingDir,
        bool beginSinglePlayerFracture
    ) =>
        UltimateFinisherBridge.PresentResurgeImpact(
            new UltimateFinisherBridge.ResurgeImpactEvent
            {
                Scene = scene,
                OwnerSlot = ownerSlot,
                FocalPosition = cleaveCenter,
                ImpactPosition = cleaveCenter,
                ScreenOrigin = screenOrigin,
                ScreenSize = screenSize,
                ViewTransform = viewTransform,
                Zoom = zoom,
                SeamSeed = 0.91f,
                Target = targetId,
                TargetGeneration = targetGeneration,
                FacingDir = facingDir,
                BeginFracture = beginSinglePlayerFracture,
                HasViewTransform = true,
                ProjectFromViewport = true,
                UseSeamCenterForImpactVisuals = true,
            }
        );

    internal bool PresentFinisherDetonation(
        Ult3DScene scene,
        int ownerSlot,
        Vector2 ultOrigin,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float waterPlaneU,
        bool triggerScreenBreakDetonation,
        float anomalyPulse = 1f
    ) =>
        UltimateFinisherBridge.PresentFinisherDetonation(
            scene,
            ownerSlot,
            ResolveFinisherFocal(ultOrigin),
            safeFrameOrigin,
            lockedFacingDir,
            waterPlaneU,
            triggerScreenBreakDetonation,
            anomalyPulse
        );

    internal bool SyncFinisherAndMusic(
        int ownerSlot,
        uint castId,
        bool canPresent,
        bool syncMusic,
        int timer,
        int unsheathDuration,
        bool isSheathing,
        int sheathTimer,
        int sheathSlideDuration,
        int musicFadeTicks,
        Vector2 ultOrigin,
        bool isFastUltimate
    )
    {
        var input = new UltimateFinisherBridge.FinisherMusicSyncInput
        {
            OwnerSlot = ownerSlot,
            CastId = castId,
            CanPresent = canPresent,
            SyncMusic = syncMusic,
            Timer = timer,
            UnsheathDuration = unsheathDuration,
            IsSheathing = isSheathing,
            SheathTimer = sheathTimer,
            SheathSlideDuration = sheathSlideDuration,
            MusicFadeTicks = musicFadeTicks,
            FinisherFocal = ResolveFinisherFocal(ultOrigin),
            IsFastUltimate = isFastUltimate,
        };
        return UltimateFinisherBridge.SyncFinisherAndMusic(in input, ref musicStartedForAudience);
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ImpactRequest(
        Ult3DScene Scene,
        int OwnerSlot,
        bool IsLocalOwner,
        Vector2 UltOrigin,
        Vector2 SafeFrameOrigin,
        int LockedFacingDir,
        float WaterPlaneU,
        byte Cue,
        byte Variant,
        Vector2 Position,
        ushort Target,
        uint Generation,
        Vector2 ImpactSize,
        int Value,
        bool CameraFeedback,
        bool HiddenCameraReleased,
        float? AppliedZoom,
        bool CameraLocked,
        Vector2 LockedScreenPos
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ImpactHost(
        Func<int> GetRainbladeFlowerTotalTicks,
        Action ReleaseHiddenCamera,
        Action HoldCamera,
        Action<Vector2> AddCameraRecoil,
        Action<float> PunchCameraZoom
    );

    internal void PresentImpact(in ImpactRequest req, in ImpactHost host)
    {
        var cueId = (WeepCueId)req.Cue;
        float angle = UltimateStrikePlanner.ResolveImpactCueAngle(
            cueId,
            req.Variant,
            req.LockedFacingDir
        );

        if (cueId == WeepCueId.UltSnap)
        {
            bool releaseHiddenCamera = PresentFinisherDetonation(
                req.Scene,
                req.OwnerSlot,
                req.UltOrigin,
                req.SafeFrameOrigin,
                req.LockedFacingDir,
                req.WaterPlaneU,
                triggerScreenBreakDetonation: true
            );
            if (releaseHiddenCamera && !req.HiddenCameraReleased && req.IsLocalOwner)
                host.ReleaseHiddenCamera();
        }
        else if (cueId == WeepCueId.UltPreemptiveHit)
        {
            PresentPreemptiveCueImpact(req.Scene, req.OwnerSlot, req.Variant, req.Position, angle);
        }
        else if (cueId == WeepCueId.UltRainblade)
        {
            int scaledTicks = req.Value > 0 ? req.Value : host.GetRainbladeFlowerTotalTicks();
            PresentSinglePlayerRainblade(
                req.Scene,
                req.OwnerSlot,
                req.Variant,
                req.Position,
                angle,
                req.Target,
                req.Generation,
                req.ImpactSize,
                UltimateStrikePlanner.ComputeFlowerDurationScale(scaledTicks)
            );
        }
        else if (cueId == WeepCueId.UltResurge)
        {
            PresentResurgeCueImpact(in req);
        }

        var (anomalyPulse, negativeFlash) = UltimateStrikePlanner.ResolveImpactCuePulses(
            cueId,
            req.Variant
        );
        ApplyDomainFlashPulse(anomalyPulse, negativeFlash);
        if (req.CameraFeedback && req.IsLocalOwner)
            PresentImpactCamera(cueId, req.LockedFacingDir, in host);
    }

    private static void PresentImpactCamera(WeepCueId cue, int lockedFacingDir, in ImpactHost host)
    {
        if (cue == WeepCueId.UltResurge)
        {
            host.HoldCamera();
            return;
        }

        host.AddCameraRecoil(
            new Vector2(lockedFacingDir * (cue == WeepCueId.UltPreemptiveHit ? 4.5f : 14f), 2f)
        );
        host.PunchCameraZoom(cue == WeepCueId.UltPreemptiveHit ? -0.08f : -0.28f);
    }

    private static void PresentPreemptiveCueImpact(
        Ult3DScene scene,
        int ownerSlot,
        byte variant,
        Vector2 position,
        float angle
    )
    {
        UltimateChoreoState.AddSeam(
            scene,
            position,
            angle,
            MathF.Max(Main.screenWidth, 960) * 0.42f,
            8.5f,
            variant * 0.23f,
            20,
            persistUntilSnap: false
        );
        UltimateVfxPresenter.SpawnPreemptiveImpactVisuals(ownerSlot, position, angle);
    }

    private void PresentResurgeCueImpact(in ImpactRequest req)
    {
        FinisherFocal = req.Position;
        int resurgeFacing = UltimateStrikePlanner.DecodeResurgeFacingVariant(req.Variant);
        Vector2 screenOrigin = req.CameraLocked ? req.LockedScreenPos : Main.screenPosition;
        UltimateFinisherBridge.PresentResurgeImpact(
            new UltimateFinisherBridge.ResurgeImpactEvent
            {
                Scene = req.Scene,
                OwnerSlot = req.OwnerSlot,
                FocalPosition = req.Position,
                ImpactPosition = req.Position,
                ScreenOrigin = screenOrigin,
                ScreenSize = new Vector2(Main.screenWidth, Main.screenHeight),
                AppliedZoom = req.IsLocalOwner ? req.AppliedZoom : null,
                SeamSeed = req.Variant * 0.23f,
                Target = req.Target,
                TargetGeneration = req.Generation,
                FacingDir = resurgeFacing,
                BeginFracture = true,
                ProjectFromViewport = req.IsLocalOwner,
                ProjectWhenPresenting = true,
            }
        );
    }
}
