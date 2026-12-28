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
        public Vector2 ResurgeWindupWorld { get; init; }
        public Vector2 ResurgeFlashEndWorld { get; init; }
        public Vector2 ResurgeFinalSettleWorld { get; init; }
        public Vector2 ResurgeEpicenterWorld { get; init; }
        public float ResurgeWorldSeamAngle { get; init; }
        public float ResurgeRibbonZoom { get; init; }
    }

    internal static void UpdateFrame(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        in FrameInput input,
        out bool triggerWindupCue,
        out int katanaVariantCue
    )
    {
        triggerWindupCue = false;
        katanaVariantCue = -1;

        int firstNewAfterimage = scene.Afterimages.Count;
        UpdateChoreographyAndBlade(
            state,
            scene,
            owner,
            in input,
            ref triggerWindupCue,
            ref katanaVariantCue
        );

        bool isSheathPoseActive =
            input.Timer <= input.UnsheathDuration
            || (input.IsSheathing && UltimateFinisherBridge.IsClassicSheathEnabled());
        if (!Main.dedServ)
        {
            state.SetPlayerPose(
                UltimatePlayerPoseBuilder.EvaluateAndApplyToAfterimages(
                    scene,
                    firstNewAfterimage,
                    owner,
                    state.VisualDrawDirection,
                    state.Hilt3D,
                    state.Tip3D,
                    input.SafeFrameOrigin,
                    input.LockedFacingDir,
                    isSheathPoseActive,
                    input.IsSheathing,
                    input.IsSwinging,
                    input.Timer,
                    input.UnsheathDuration,
                    input.SheathTimer,
                    input.SheathSlideDuration
                )
            );
        }
    }

    internal static (
        Vector2 WindupWorld,
        Vector2 FlashEndWorld,
        Vector2 FinalSettleWorld,
        Vector2 EpicenterWorld,
        float WorldSeamAngle
    ) ComputeFallbackResurgeSeamGeometry(Vector2 anchorWorld, int lockedFacingDir)
    {
        return (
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
            UltimateFinisherBridge.GetSeamAngle(lockedFacingDir)
        );
    }

    private static void UpdateChoreographyAndBlade(
        UltimateChoreoState state,
        Ult3DScene scene,
        Player owner,
        in FrameInput input,
        ref bool triggerWindupCue,
        ref int katanaVariantCue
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
            if (UltimateFinisherBridge.IsClassicSheathEnabled())
                UpdateReverseSheathingPose(state, scene, owner, prevPos, in input);
            else
                UpdateScreenBreakHoldPose(state, prevPos, in input);
            return;
        }

        if (input.IsSwinging)
        {
            UpdateActiveSlash3D(
                state,
                scene,
                prevPos,
                in input,
                ref triggerWindupCue,
                ref katanaVariantCue
            );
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
        in FrameInput input,
        ref bool triggerWindupCue,
        ref int katanaVariantCue
    )
    {
        if (input.SwingType == 0)
        {
            UltimateRainblade1Pose.Evaluate(
                state,
                scene,
                prevPos,
                input.OwnerSlot,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                input.PreemptiveForwardOffset,
                input.SwingTimer,
                input.PrePhaseEndTick,
                input.CoilEndTick,
                input.BlurEndTick,
                input.SwingDuration,
                ref triggerWindupCue,
                ref katanaVariantCue
            );
        }
        else if (input.SwingType == 1)
        {
            UltimateRainblade2Pose.Evaluate(
                state,
                scene,
                prevPos,
                input.OwnerSlot,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                input.PreemptiveForwardOffset,
                input.SwingTimer,
                input.PrePhaseEndTick,
                input.CoilEndTick,
                input.BlurEndTick,
                input.SwingDuration,
                ref triggerWindupCue,
                ref katanaVariantCue
            );
        }
        else if (input.SwingType == 2)
        {
            UltimateRainblade3Pose.Evaluate(
                state,
                scene,
                prevPos,
                input.OwnerSlot,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                input.SwingTimer,
                input.CoilEndTick,
                input.BlurEndTick,
                input.SwingDuration
            );
        }
        else
        {
            var resurgeInput = new UltimateResurgePose.ResurgeInput
            {
                OwnerSlot = input.OwnerSlot,
                HasOwner = true,
                SafeFrameOrigin = input.SafeFrameOrigin,
                LockedFacingDir = input.LockedFacingDir,
                IsFastUltimateEnabled = input.IsFastUltimateEnabled,
                WindupWorld = input.ResurgeWindupWorld,
                FlashEndWorld = input.ResurgeFlashEndWorld,
                FinalSettleWorld = input.ResurgeFinalSettleWorld,
                EpicenterWorld = input.ResurgeEpicenterWorld,
                WorldSeamAngle = input.ResurgeWorldSeamAngle,
                RibbonZoom = input.ResurgeRibbonZoom,
                SwingTimer = input.SwingTimer,
                CoilEndTick = input.CoilEndTick,
                BlurEndTick = input.BlurEndTick,
                SwingDuration = input.SwingDuration,
            };
            UltimateResurgePose.Evaluate(
                state,
                scene,
                prevPos,
                in resurgeInput,
                ref katanaVariantCue
            );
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
