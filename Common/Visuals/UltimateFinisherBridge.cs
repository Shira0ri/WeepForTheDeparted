using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateFinisherBridge
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct RainbladeImpactEvent
    {
        public Ult3DScene Scene { get; init; }
        public int OwnerSlot { get; init; }
        public byte Variant { get; init; }
        public Vector2 Position { get; init; }
        public float Angle { get; init; }
        public ushort Target { get; init; }
        public uint TargetGeneration { get; init; }
        public Vector2 TargetSize { get; init; }
        public float FlowerDurationScale { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct ResurgeImpactEvent
    {
        public Ult3DScene Scene { get; init; }
        public int OwnerSlot { get; init; }
        public Vector2 FocalPosition { get; init; }
        public Vector2 ImpactPosition { get; init; }
        public Vector2 ScreenOrigin { get; init; }
        public Vector2 ScreenSize { get; init; }
        public Matrix ViewTransform { get; init; }
        public float? AppliedZoom { get; init; }
        public float Zoom { get; init; }
        public float SeamSeed { get; init; }
        public ushort Target { get; init; }
        public uint TargetGeneration { get; init; }
        public int FacingDir { get; init; }
        public bool BeginFracture { get; init; }
        public bool HasViewTransform { get; init; }
        public bool ProjectFromViewport { get; init; }
        public bool ProjectWhenPresenting { get; init; }
        public bool UseSeamCenterForImpactVisuals { get; init; }
    }

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct FinisherMusicSyncInput
    {
        public int OwnerSlot { get; init; }
        public uint CastId { get; init; }
        public bool CanPresent { get; init; }
        public bool SyncMusic { get; init; }
        public int Timer { get; init; }
        public int UnsheathDuration { get; init; }
        public bool IsSheathing { get; init; }
        public int SheathTimer { get; init; }
        public int SheathSlideDuration { get; init; }
        public int MusicFadeTicks { get; init; }
        public Vector2 FinisherFocal { get; init; }
        public bool IsFastUltimate { get; init; }
    }

    internal static void ApplyDomainFlashPulse(float anomalyPulse, float negativeFlash)
    {
        NihilityDomainSystem.AnomalyPulse = MathF.Max(
            NihilityDomainSystem.AnomalyPulse,
            anomalyPulse
        );
        NihilityDomainSystem.NegativeFlash = MathF.Max(
            NihilityDomainSystem.NegativeFlash,
            negativeFlash
        );
    }

    internal static void SetSinglePlayerMusicSilence(float value)
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDomainSystem.TargetMusicSilence = value;
    }

    internal static void ResetSinglePlayerDismemberReassemble()
    {
        if (Main.netMode == NetmodeID.SinglePlayer)
            NihilityDismember.ReassembleFactor = 0f;
    }

    internal static void StartUltMusic(int ownerSlot, uint castId)
    {
        if (!Main.dedServ)
            UltMusicSystem.StartOrClaim(ownerSlot, castId);
    }

    internal static bool IsClassicSheathEnabled() =>
        ScreenBreakFinisherSystem.IsClassicSheathEnabled();

    internal static bool IsFinisherPresentingFor(int owner) =>
        ScreenBreakFinisherSystem.IsPresentingFor(owner);

    internal static void PresentRainbladeImpact(in RainbladeImpactEvent impact)
    {
        if (Main.dedServ)
            return;

        float halfLength = MathF.Max(Main.screenWidth, 960) * 0.72f;
        float halfWidth = impact.Variant == 3 ? 28f : 18f;
        UltimateChoreoState.AddSeam(
            impact.Scene,
            impact.Position,
            impact.Angle,
            halfLength,
            halfWidth,
            impact.Variant * 0.23f,
            44,
            persistUntilSnap: false
        );

        bool suppressPetals = RainbladeFlowerSystem.ShouldCreate(impact.Target);
        UltimateVfxPresenter.SpawnImpactVisuals(
            impact.OwnerSlot,
            impact.Position,
            isResurge: false,
            suppressPetals: suppressPetals
        );
        RainbladeFlowerSystem.SpawnFromRainbladeImpact(
            impact.Variant,
            impact.OwnerSlot,
            impact.Position,
            impact.Target,
            impact.TargetGeneration,
            impact.TargetSize,
            impact.Angle,
            impact.FlowerDurationScale
        );
    }

    internal static void PresentResurgeImpact(in ResurgeImpactEvent impact)
    {
        if (Main.dedServ)
            return;

        if (impact.BeginFracture)
            ScreenBreakFinisherSystem.BeginFracture(
                impact.OwnerSlot,
                impact.FocalPosition,
                impact.Target,
                impact.TargetGeneration,
                impact.FacingDir
            );

        bool project =
            impact.ProjectFromViewport
            || (
                impact.ProjectWhenPresenting
                && ScreenBreakFinisherSystem.IsPresentingFor(impact.OwnerSlot)
            );
        Vector2 seamCenter;
        float seamAngle;
        float zoom;
        if (project)
        {
            Matrix viewTransform;
            if (impact.HasViewTransform)
            {
                viewTransform = impact.ViewTransform;
                zoom = impact.Zoom;
            }
            else
            {
                viewTransform = ResolveResurgeViewTransform(
                    impact.AppliedZoom,
                    impact.ScreenSize,
                    out zoom
                );
            }
            (seamCenter, seamAngle) = ScreenBreakKinetics.GetResurgeSeamWorld(
                impact.ScreenOrigin,
                impact.ScreenSize,
                viewTransform,
                impact.FacingDir,
                impact.FocalPosition
            );
        }
        else
        {
            zoom = MathF.Max(Main.GameViewMatrix?.Zoom.X ?? 1f, 0.5f);
            seamCenter = impact.FocalPosition;
            seamAngle = ScreenBreakKinetics.GetSeamAngle(impact.FacingDir);
        }

        bool persistSeam = ScreenBreakFinisherSystem.IsClassicSheathEnabled();
        float safeZoom = MathF.Max(zoom, 0.5f);
        UltimateChoreoState.AddSeam(
            impact.Scene,
            seamCenter,
            seamAngle,
            MathF.Max(Main.screenWidth, 960) * 0.95f / safeZoom,
            52f / safeZoom,
            impact.SeamSeed,
            persistSeam ? 240 : 32,
            persistSeam
        );

        UltimateVfxPresenter.SpawnImpactVisuals(
            impact.OwnerSlot,
            impact.UseSeamCenterForImpactVisuals ? seamCenter : impact.ImpactPosition,
            isResurge: true
        );
    }

    internal static bool PresentFinisherDetonation(
        Ult3DScene scene,
        int ownerSlot,
        Vector2 focal,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float waterPlaneU,
        bool triggerScreenBreakDetonation,
        float anomalyPulse = 0f
    )
    {
        bool releaseHiddenCamera = false;
        if (!Main.dedServ)
        {
            if (triggerScreenBreakDetonation)
            {
                releaseHiddenCamera =
                    !ScreenBreakFinisherSystem.IsClassicSheathEnabled()
                    && ScreenBreakFinisherSystem.IsPresentingFor(ownerSlot);
                ScreenBreakFinisherSystem.TriggerDetonation(ownerSlot, focal);
            }

            UltimateChoreoState.ShatterPersistentSeams(scene);
            UltimateChoreoState.SpawnWaterRipple(
                scene,
                new UltCoord3D(0f, waterPlaneU, 0f),
                safeFrameOrigin,
                lockedFacingDir,
                220f,
                26,
                0.85f,
                doubleRing: true
            );
        }

        if (anomalyPulse > 0f)
            ApplyDomainFlashPulse(anomalyPulse, 0f);

        return releaseHiddenCamera;
    }

    internal static bool SyncFinisherAndMusic(
        in FinisherMusicSyncInput input,
        ref bool musicStartedForAudience
    )
    {
        if (Main.dedServ)
            return false;

        if (input.SyncMusic)
        {
            if (Main.netMode == NetmodeID.MultiplayerClient)
            {
                if (!input.CanPresent)
                {
                    UltMusicSystem.StopForOwner(input.OwnerSlot, input.CastId);
                    musicStartedForAudience = false;
                    return false;
                }

                if (
                    !musicStartedForAudience
                    && input.Timer >= input.UnsheathDuration
                    && !input.IsSheathing
                )
                {
                    musicStartedForAudience = true;
                    UltMusicSystem.StartOrClaim(input.OwnerSlot, input.CastId);
                }
            }

            UltMusicSystem.Update(
                input.OwnerSlot,
                input.CastId,
                input.IsSheathing,
                input.MusicFadeTicks
            );
        }

        if (!input.CanPresent)
            return false;

        float progress = input.IsSheathing
            ? MathHelper.Clamp(
                input.SheathTimer / (float)Math.Max(1, input.SheathSlideDuration),
                0f,
                1f
            )
            : 0f;
        ScreenBreakFinisherSystem.UpdateProgress(
            input.OwnerSlot,
            progress,
            input.FinisherFocal,
            input.IsFastUltimate
        );
        return !ScreenBreakFinisherSystem.IsClassicSheathEnabled()
            && ScreenBreakFinisherSystem.IsCrimsonOpaqueFor(input.OwnerSlot);
    }

    internal static void EndPresentation(int ownerSlot, uint castId)
    {
        ScreenBreakFinisherSystem.Cancel(ownerSlot);
        UltMusicSystem.StopForOwner(ownerSlot, castId);
        SetSinglePlayerMusicSilence(0f);
        ResetSinglePlayerDismemberReassemble();
    }

    internal static Matrix ResolveResurgeViewTransform(
        float? appliedZoom,
        Vector2 screenSize,
        out float zoom
    )
    {
        Matrix viewTransform = Main.dedServ
            ? Matrix.Identity
            : ScreenBreakKinetics.AdjustViewTransformZoom(
                Main.GameViewMatrix?.TransformationMatrix ?? Matrix.Identity,
                screenSize,
                appliedZoom ?? 1f,
                1.00f
            );
        float scaleX = MathF.Abs(viewTransform.M11);
        zoom =
            !Main.dedServ && scaleX > 0.1f && float.IsFinite(scaleX) ? MathF.Max(scaleX, 0.5f) : 1f;
        return viewTransform;
    }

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
    )
    {
        var (epicenterWorld, worldSeamAngle) = ScreenBreakKinetics.GetResurgeSeamWorld(
            screenOrigin,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );
        Vector2 windupWorld = ScreenBreakKinetics.ScreenPosToWorld(
            ScreenBreakKinetics.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeWindupArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 flashEndWorld = ScreenBreakKinetics.ScreenPosToWorld(
            ScreenBreakKinetics.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeOvershootArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        Vector2 finalSettleWorld = ScreenBreakKinetics.ScreenPosToWorld(
            ScreenBreakKinetics.GetSeamScreenPos(
                ScreenBreakFinisherTuning.ResurgeHoldArtX,
                screenSize,
                facingDir
            ),
            screenOrigin,
            viewTransform
        );
        return (windupWorld, flashEndWorld, finalSettleWorld, epicenterWorld, worldSeamAngle);
    }
}
