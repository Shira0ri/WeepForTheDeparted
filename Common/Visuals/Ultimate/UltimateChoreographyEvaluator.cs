using System;
using System.Runtime.InteropServices;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateChoreographyEvaluator
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly record struct ResurgeSeamGeometry(
        Vector2 WindupWorld,
        Vector2 FlashEndWorld,
        Vector2 FinalSettleWorld,
        Vector2 EpicenterWorld,
        float WorldSeamAngle,
        float RibbonZoom
    );

    [StructLayout(LayoutKind.Auto)]
    internal readonly struct FrameInput
    {
        public int OwnerSlot { get; init; }
        public Vector2 SafeFrameOrigin { get; init; }
        public int LockedFacingDir { get; init; }
        public int Timer { get; init; }
        public int SlashStage { get; init; }
        public int UnsheathDuration { get; init; }
        public int UnsheathWaveTick { get; init; }
        public int UnsheathCueTick { get; init; }
        public int UnsheathGleamEndTick { get; init; }
        public int UnsheathEndGleamStartTick { get; init; }
        public bool IsSwinging { get; init; }
        public int SwingType { get; init; }
        public int SwingTimer { get; init; }
        public int SwingDuration { get; init; }
        public int PrePhaseEndTick { get; init; }
        public int CoilEndTick { get; init; }
        public int BlurEndTick { get; init; }
        public bool IsSheathing { get; init; }
        public int SheathTimer { get; init; }
        public int SheathSlideDuration { get; init; }
        public int SheathGleamDuration { get; init; }
        public int SheathSettleDuration { get; init; }
        public bool IsFastUltimateEnabled { get; init; }
        public float PreemptiveForwardOffset { get; init; }
        public ResurgeSeamGeometry ResurgeSeam { get; init; }
    }

    internal static bool IsSheathPoseActive(int timer, int unsheathDuration, bool isSheathing) =>
        timer <= unsheathDuration
        || (isSheathing && UltimateFinisherBridge.IsClassicSheathEnabled());

    internal static void UpdateFrame(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        in FrameInput input
    )
    {
        if (Main.dedServ)
            return;

        bool isSheathPoseActive = IsSheathPoseActive(
            input.Timer,
            input.UnsheathDuration,
            input.IsSheathing
        );
        bool hadRealRibbon = state.RealRibbonSpawned;
        int firstNewAfterimage = scene.Afterimages.Count;
        UpdateChoreographyAndBlade(state, scene, owner, in input, isSheathPoseActive);

        bool strikeReleased = !hadRealRibbon && state.RealRibbonSpawned;
        var lightningFrame = new UltimateVfxPresenter.UltBladeLightningFrame(
            input.OwnerSlot,
            state.Hilt3D,
            state.Tip3D,
            state.BladeMidZ,
            state.PlayerPos3D.Z,
            state.BladeGlowIntensity,
            state.VisualDrawDirection,
            input.SafeFrameOrigin,
            input.LockedFacingDir,
            IsSheathPoseActive: isSheathPoseActive,
            IsSheathing: input.IsSheathing,
            IsScreenBreakActive: UltimateFinisherBridge.IsFinisherPresentingFor(input.OwnerSlot),
            StrikeReleased: strikeReleased
        );
        UltimateVfxPresenter.UpdateUltBladeLightning(
            in lightningFrame,
            ref state.RedBladeLightningCooldown
        );

        var poseInput = new UltimatePlayerPoseBuilder.PlayerPoseInput
        {
            VisualDrawDirection = state.VisualDrawDirection,
            Hilt3D = state.Hilt3D,
            Tip3D = state.Tip3D,
            SafeFrameOrigin = input.SafeFrameOrigin,
            LockedFacingDir = input.LockedFacingDir,
            IsSheathPoseActive = isSheathPoseActive,
            IsSheathing = input.IsSheathing,
            IsSwinging = input.IsSwinging,
            Timer = input.Timer,
            UnsheathDuration = input.UnsheathDuration,
            SheathTimer = input.SheathTimer,
            SheathSlideDuration = input.SheathSlideDuration,
        };
        state.SetPlayerPose(
            UltimatePlayerPoseBuilder.EvaluateAndApplyToAfterimages(
                scene,
                firstNewAfterimage,
                owner,
                in poseInput
            )
        );
    }

    internal static ResurgeSeamGeometry ComputeFallbackResurgeSeamGeometry(
        Vector2 anchorWorld,
        int lockedFacingDir
    ) =>
        new(
            UltimateResurgePose.ComputeFallbackSeamPoint(
                anchorWorld,
                ScreenBreakFinisherTuning.ResurgeWindupArtX,
                lockedFacingDir
            ),
            UltimateResurgePose.ComputeFallbackSeamPoint(
                anchorWorld,
                ScreenBreakFinisherTuning.ResurgeOvershootArtX,
                lockedFacingDir
            ),
            UltimateResurgePose.ComputeFallbackSeamPoint(
                anchorWorld,
                ScreenBreakFinisherTuning.ResurgeHoldArtX,
                lockedFacingDir
            ),
            anchorWorld,
            ScreenBreakKinetics.GetSeamAngle(lockedFacingDir),
            RibbonZoom: 1f
        );

    private static void UpdateChoreographyAndBlade(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        in FrameInput input,
        bool isSheathPoseActive
    )
    {
        UltCoord3D prevPos = state.PlayerPos3D;

        if (input.Timer <= input.UnsheathDuration)
        {
            UpdateUnsheathingPose(state, scene, owner, prevPos, in input);
            return;
        }

        if (input.IsSheathing)
        {
            if (isSheathPoseActive)
                UpdateReverseSheathingPose(state, scene, owner, prevPos, in input);
            else
                UpdateScreenBreakHoldPose(state, prevPos, in input);
            return;
        }

        if (input.IsSwinging)
        {
            UpdateActiveSlash3D(state, scene, prevPos, in input);
        }
        else
        {
            state.UpdateIdleZanshinStance(
                input.OwnerSlot,
                prevPos,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                input.SlashStage
            );
        }

        state.UpdateBladeGhostTrail(scene, input.IsSwinging);
    }

    private static void UpdateActiveSlash3D(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in FrameInput input
    )
    {
        if (input.SwingType is >= 0 and <= 2)
        {
            var rainbladeInput = new UltimateRainbladePose.RainbladeInput
            {
                OwnerSlot = input.OwnerSlot,
                SafeFrameOrigin = input.SafeFrameOrigin,
                LockedFacingDir = input.LockedFacingDir,
                PreemptiveForwardOffset = input.PreemptiveForwardOffset,
                SwingTimer = input.SwingTimer,
                PrePhaseEndTick = input.PrePhaseEndTick,
                CoilEndTick = input.CoilEndTick,
                BlurEndTick = input.BlurEndTick,
                SwingDuration = input.SwingDuration,
            };
            UltimateRainbladePose.Evaluate(
                input.SwingType,
                state,
                scene,
                prevPos,
                in rainbladeInput
            );
        }
        else
        {
            var resurgeInput = new UltimateResurgePose.ResurgeInput
            {
                OwnerSlot = input.OwnerSlot,
                SafeFrameOrigin = input.SafeFrameOrigin,
                LockedFacingDir = input.LockedFacingDir,
                IsFastUltimateEnabled = input.IsFastUltimateEnabled,
                WindupWorld = input.ResurgeSeam.WindupWorld,
                FlashEndWorld = input.ResurgeSeam.FlashEndWorld,
                FinalSettleWorld = input.ResurgeSeam.FinalSettleWorld,
                EpicenterWorld = input.ResurgeSeam.EpicenterWorld,
                WorldSeamAngle = input.ResurgeSeam.WorldSeamAngle,
                RibbonZoom = input.ResurgeSeam.RibbonZoom,
                SwingTimer = input.SwingTimer,
                CoilEndTick = input.CoilEndTick,
                BlurEndTick = input.BlurEndTick,
                SwingDuration = input.SwingDuration,
            };
            UltimateResurgePose.Evaluate(state, scene, prevPos, in resurgeInput);
        }
    }

    private static void UpdateUnsheathingPose(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        UltCoord3D prevPos,
        in FrameInput input
    )
    {
        float progress = MathHelper.Clamp(
            (input.Timer - input.UnsheathWaveTick)
                / (float)Math.Max(1, input.UnsheathDuration - input.UnsheathWaveTick),
            0f,
            1f
        );
        float slideProgress = ChrysosEasing.QuadOut(progress);
        state.CurrentSheathSlideDist = MathHelper.Lerp(0f, 22f, slideProgress);

        state.PlayerPos3D = new UltCoord3D(0f, -3f * slideProgress, 0f);
        state.PlayerVel3D = state.PlayerPos3D - prevPos;
        state.VisualDrawDirection = input.LockedFacingDir;
        state.PlayerLeanShear =
            MathHelper.Lerp(0.10f, 0.22f, slideProgress) * input.LockedFacingDir;
        state.PlayerBodyTilt = 0f;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.98f, 0.93f, slideProgress);
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = 0.25f;

        if (input.Timer >= input.UnsheathCueTick && input.Timer <= input.UnsheathGleamEndTick)
        {
            float t =
                (input.Timer - input.UnsheathCueTick)
                / (float)Math.Max(1, input.UnsheathGleamEndTick - input.UnsheathCueTick);
            float flashAlpha = t < 0.45f ? (t / 0.45f) : (1f - (t - 0.45f) / 0.55f);
            state.EmitSheathMouthGleam(
                scene,
                owner,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                slideAdvance: 0f,
                flashAlpha
            );
        }

        if (input.Timer >= input.UnsheathEndGleamStartTick && input.Timer <= input.UnsheathDuration)
        {
            float t =
                (input.Timer - input.UnsheathEndGleamStartTick)
                / (float)Math.Max(1, input.UnsheathDuration - input.UnsheathEndGleamStartTick);
            float flashAlpha = 1f - t;
            state.EmitSheathMouthGleam(
                scene,
                owner,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                slideAdvance: state.CurrentSheathSlideDist * 0.4f,
                flashAlpha * 0.85f
            );
        }

        state.ResetBladeTrail();
    }

    private static void UpdateReverseSheathingPose(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        UltCoord3D prevPos,
        in FrameInput input
    )
    {
        float settleT = Ult3DProjection.EaseOutCubic(
            MathHelper.Clamp(
                input.SheathTimer / (float)Math.Max(1, input.SheathSettleDuration),
                0f,
                1f
            )
        );
        state.PlayerPos3D = UltCoord3D.Lerp(
            state.SheathStartPos3D,
            state.ResurgeSettlePos3D,
            settleT
        );
        state.PlayerVel3D = state.PlayerPos3D - prevPos;
        state.VisualDrawDirection = input.LockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(
            state.SheathStartLean,
            0.14f * input.LockedFacingDir,
            settleT
        );
        state.PlayerBodyTilt = 0f;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.94f, 0.98f, settleT);
        state.PlayerStretchAmount = 0f;

        float p = MathHelper.Clamp(input.SheathTimer / (float)input.SheathSlideDuration, 0f, 1f);
        float reverseProgress = 1f - ChrysosEasing.QuadOut(p);
        state.CurrentSheathSlideDist = MathHelper.Lerp(0f, 22f, reverseProgress);

        if (
            input.SheathTimer >= input.SheathSlideDuration
            && input.SheathTimer <= input.SheathSlideDuration + input.SheathGleamDuration
        )
        {
            float flashAlpha =
                1f
                - MathHelper.Clamp(
                    (input.SheathTimer - input.SheathSlideDuration)
                        / (float)input.SheathGleamDuration,
                    0f,
                    1f
                );
            state.EmitSheathMouthGleam(
                scene,
                owner,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                slideAdvance: 0f,
                flashAlpha
            );
        }

        state.ResetBladeTrail();
    }

    private static void UpdateScreenBreakHoldPose(
        UltimateChoreoState state,
        UltCoord3D prevPos,
        in FrameInput input
    )
    {
        float settle = Ult3DProjection.EaseOutCubic(
            MathHelper.Clamp(
                input.SheathTimer / (float)Math.Max(1, input.SheathSettleDuration),
                0f,
                1f
            )
        );
        float progress = MathHelper.Clamp(
            input.SheathTimer / (float)input.SheathSlideDuration,
            0f,
            1f
        );
        float glow = MathHelper.Clamp(
            (progress - ScreenBreakFinisherTuning.CollapseStart)
                / (
                    ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CollapseStart
                ),
            0f,
            1f
        );
        state.PlayerPos3D = UltCoord3D.Lerp(
            state.SheathStartPos3D,
            state.ResurgeSettlePos3D,
            settle
        );
        state.PlayerVel3D = state.PlayerPos3D - prevPos;
        state.VisualDrawDirection = input.LockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(
            state.SheathStartLean,
            ScreenBreakFinisherTuning.HoldLean * input.LockedFacingDir,
            settle
        );
        state.PlayerBodyTilt = 0f;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(
            ScreenBreakFinisherTuning.HoldSquashStart,
            ScreenBreakFinisherTuning.HoldSquashEnd,
            settle
        );
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = MathHelper.Lerp(
            ScreenBreakFinisherTuning.HoldGlowStart,
            ScreenBreakFinisherTuning.HoldGlowEnd,
            glow
        );

        UltCoord3D hand = UltimateChoreoState.Screen3D(
            input.LockedFacingDir,
            ScreenBreakFinisherTuning.HoldHandX * input.LockedFacingDir,
            ScreenBreakFinisherTuning.HoldHandY,
            ScreenBreakFinisherTuning.HoldHandZ
        );
        UltCoord3D direction = UltimateChoreoState.Screen3D(
            input.LockedFacingDir,
            ScreenBreakFinisherTuning.HoldBladeX * input.LockedFacingDir,
            ScreenBreakFinisherTuning.HoldBladeY,
            ScreenBreakFinisherTuning.HoldBladeZ
        );
        state.SetBladeFromDirection(
            state.PlayerPos3D + hand,
            direction.SafeNormalize(direction),
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(
                input.LockedFacingDir,
                0f,
                1f,
                ScreenBreakFinisherTuning.HoldBroadsideZ
            )
        );
        state.ResetBladeTrail();
    }
}
