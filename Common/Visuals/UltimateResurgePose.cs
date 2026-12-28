using System;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateResurgePose
{
    [StructLayout(LayoutKind.Auto)]
    internal readonly struct ResurgeInput
    {
        public int OwnerSlot { get; init; }
        public bool HasOwner { get; init; }
        public Vector2 SafeFrameOrigin { get; init; }
        public int LockedFacingDir { get; init; }
        public bool IsFastUltimateEnabled { get; init; }
        public Vector2 WindupWorld { get; init; }
        public Vector2 FlashEndWorld { get; init; }
        public Vector2 FinalSettleWorld { get; init; }
        public Vector2 EpicenterWorld { get; init; }
        public float WorldSeamAngle { get; init; }
        public float RibbonZoom { get; init; }
        public int SwingTimer { get; init; }
        public int CoilEndTick { get; init; }
        public int BlurEndTick { get; init; }
        public int SwingDuration { get; init; }
    }

    internal static Vector2 ComputeFallbackSeamPoint(
        Vector2 anchorWorld,
        float canonicalArtX,
        int facingDir
    )
    {
        float dir = facingDir < 0 ? -1f : 1f;
        float slope = MathF.Tan(ScreenBreakFinisherTuning.SlashAngleRad);
        float dxCanon =
            (canonicalArtX - ScreenBreakFinisherTuning.CanonicalEpicenterX)
            * ScreenBreakFinisherTuning.CanonicalWidth;
        float scale = ScreenBreakFinisherTuning.ResurgeFallbackWorldScale;
        return anchorWorld + new Vector2(dxCanon * dir * scale, dxCanon * slope * scale);
    }

    internal static void Evaluate(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in ResurgeInput input,
        ref int katanaVariantCue
    )
    {
        state.ResurgeSettlePos3D = UltimateChoreoState.WorldPosTo3DAtZ(
            input.FinalSettleWorld,
            0f,
            input.SafeFrameOrigin,
            input.LockedFacingDir
        );

        if (input.SwingTimer < input.CoilEndTick)
            EvaluateWindup(state, scene, prevPos, in input, ref katanaVariantCue);
        else if (input.SwingTimer <= input.BlurEndTick)
            EvaluateDash(state, scene, prevPos, in input);
        else
            EvaluateZanshin(state, scene, in input);

        state.PlayerVel3D = state.PlayerPos3D - prevPos;
    }

    internal static void EvaluateDash(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in ResurgeInput input
    )
    {
        int dir = input.LockedFacingDir;
        float u =
            (input.SwingTimer - input.CoilEndTick)
            / (float)Math.Max(1, input.BlurEndTick - input.CoilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        var posWorld = Vector2.Lerp(input.WindupWorld, input.FlashEndWorld, dashEase);
        float posZ = MathHelper.Lerp(
            ScreenBreakFinisherTuning.ResurgeWindupZ,
            ScreenBreakFinisherTuning.ResurgeOvershootZ,
            dashEase
        );
        state.PlayerPos3D = UltimateChoreoState.WorldPosTo3DAtZ(
            posWorld,
            posZ,
            input.SafeFrameOrigin,
            dir
        );
        state.VisualDrawDirection = dir;
        state.PlayerLeanShear = 0.52f * dir;
        state.PlayerBodyTilt = 0.14f * dir;
        state.PlayerWidthScale = 1.0f;
        state.PlayerSquashY = 0.92f;
        state.ApplyDashStretch(prevPos, state.PlayerPos3D, input.SafeFrameOrigin, dir, 2.45f);
        state.EmitDashEchoes(scene, prevPos, state.PlayerPos3D, 5, true, 0.85f);
        state.EmitWaterSprayAlongPath(
            input.OwnerSlot,
            prevPos,
            state.PlayerPos3D,
            input.SafeFrameOrigin,
            dir,
            6
        );

        SpawnRibbon(state, scene, in input);

        UltCoord3D cleaveBladeDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(dir, -0.88f * dir, -0.18f, -0.42f),
                UltimateChoreoState.Screen3D(dir, 0.92f * dir, 0.18f, 0.34f),
                dashEase
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(dir, 0.92f * dir, 0.18f, 0.34f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(dir, 8f * dir, 0f, 6f),
            cleaveBladeDir,
            UltimateChoreoState.BaseBladeLength3D * 1.15f,
            UltimateChoreoState.Screen3D(dir, 0f, 1f, 0.15f)
        );
        state.BladeGlowIntensity = 1.35f;
    }

    private static void EvaluateWindup(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        in ResurgeInput input,
        ref int katanaVariantCue
    )
    {
        int dir = input.LockedFacingDir;
        float c = input.SwingTimer / (float)Math.Max(1, input.CoilEndTick);
        float riseEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(c * 1.4f, 0f, 1f));
        Vector2 stageStartWorld = Ult3DProjection.Project(
            state.StageStartPos3D,
            input.SafeFrameOrigin,
            dir,
            out _
        );
        var posWorld = Vector2.Lerp(stageStartWorld, input.WindupWorld, riseEase);
        float posZ = MathHelper.Lerp(
            state.StageStartPos3D.Z,
            ScreenBreakFinisherTuning.ResurgeWindupZ,
            riseEase
        );
        state.PlayerPos3D = UltimateChoreoState.WorldPosTo3DAtZ(
            posWorld,
            posZ,
            input.SafeFrameOrigin,
            dir
        );
        state.VisualDrawDirection = dir;
        state.PlayerLeanShear = MathHelper.Lerp(state.StageStartLean, -0.08f * dir, riseEase);
        state.PlayerBodyTilt = MathHelper.Lerp(-0.08f, 0f, riseEase) * dir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.78f, 1.0f, riseEase);
        state.PlayerStretchAmount = 0f;

        Vector2 prevWorld = Ult3DProjection.Project(prevPos, input.SafeFrameOrigin, dir, out _);
        float stepDist = Vector2.Distance(prevWorld, posWorld);
        if (stepDist >= ScreenBreakFinisherTuning.ResurgeWindupEchoMinStepPx)
        {
            int echoCount = stepDist >= 110f ? 3 : 2;
            state.EmitDashEchoes(scene, prevPos, state.PlayerPos3D, echoCount, false, 0.42f);
        }

        UltCoord3D drawBackDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(dir, -0.75f * dir, -0.32f, -0.35f),
                UltimateChoreoState.Screen3D(dir, -0.88f * dir, -0.18f, -0.42f),
                riseEase
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(dir, -0.88f * dir, -0.18f, -0.42f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(dir, -6f * dir, -2f, -10f),
            drawBackDir,
            UltimateChoreoState.BaseBladeLength3D * 1.04f,
            UltimateChoreoState.Screen3D(dir, 0.15f * dir, 0.92f, 0.35f)
        );
        state.BladeGlowIntensity = 0.55f + 0.85f * c;
        EmitWindupAccents(state, scene, in input, c, ref katanaVariantCue);
    }

    private static void EmitWindupAccents(
        UltimateChoreoState state,
        Ult3DScene scene,
        in ResurgeInput input,
        float c,
        ref int katanaVariantCue
    )
    {
        if (input.SwingTimer == Math.Min(2, Math.Max(1, input.CoilEndTick - 1)))
        {
            UltCoord3D windupPoisedPos = UltimateChoreoState.WorldPosTo3DAtZ(
                input.WindupWorld,
                ScreenBreakFinisherTuning.ResurgeWindupZ,
                input.SafeFrameOrigin,
                input.LockedFacingDir
            );
            UltimateChoreoState.SpawnWaterRipple(
                scene,
                new UltCoord3D(
                    windupPoisedPos.F,
                    UltimateChoreoState.WaterPlaneU,
                    windupPoisedPos.Z
                ),
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                120f,
                34,
                0.45f,
                doubleRing: false
            );
        }

        if (!Main.dedServ && input.SwingTimer % 2 == 0)
        {
            Vector2 tipWorld = Ult3DProjection.Project(
                state.Tip3D,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                out _
            );
            Vector2 hiltWorld = Ult3DProjection.Project(
                state.Hilt3D,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                out _
            );
            UltimateVfxPresenter.SpawnResurgeWindupSpark(input.OwnerSlot, hiltWorld, tipWorld);
        }

        EmitWindupGleam(state, scene, in input, c, ref katanaVariantCue);
    }

    private static void EmitWindupGleam(
        UltimateChoreoState state,
        Ult3DScene scene,
        in ResurgeInput input,
        float c,
        ref int katanaVariantCue
    )
    {
        if (
            !input.HasOwner
            || (
                c < 0.70f
                && !(input.IsFastUltimateEnabled && input.SwingTimer >= input.CoilEndTick - 1)
            )
        )
            return;

        if (!Main.dedServ)
        {
            Vector2 hiltWorld = Ult3DProjection.Project(
                state.Hilt3D,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                out float persp
            );
            Vector2 tipWorld = Ult3DProjection.Project(
                state.Tip3D,
                input.SafeFrameOrigin,
                input.LockedFacingDir,
                out _
            );
            float gProg = c >= 0.70f ? (c - 0.70f) / 0.30f : 0.5f;
            scene.ActiveGleams.Add(
                new UltGleamFlash3D
                {
                    WorldPos = Vector2.Lerp(hiltWorld, tipWorld, 0.35f),
                    AxisAngle = (tipWorld - hiltWorld).ToRotation(),
                    Alpha = MathF.Sin(gProg * MathHelper.Pi) * 0.95f,
                    Scale = persp * 0.85f,
                }
            );
        }

        if (!state.ResurgeWindupFlashSpawned)
        {
            state.ResurgeWindupFlashSpawned = true;
            katanaVariantCue = 2;
        }
    }

    private static void SpawnRibbon(
        UltimateChoreoState state,
        Ult3DScene scene,
        in ResurgeInput input
    )
    {
        if (Main.dedServ || state.RealRibbonSpawned)
            return;

        state.RealRibbonSpawned = true;
        int dir = input.LockedFacingDir;
        float dirSign = dir < 0 ? -1f : 1f;
        Vector2 baseSeamDir = new(MathF.Cos(input.WorldSeamAngle), MathF.Sin(input.WorldSeamAngle));
        Vector2 sweepDir = dirSign < 0f ? -baseSeamDir : baseSeamDir;
        Vector2 perpDown = new(-sweepDir.Y * dirSign, sweepDir.X * dirSign);
        float safeZoom = MathF.Max(input.RibbonZoom, 0.5f);
        float arcRadius = 6400f / safeZoom;
        float halfSpan = MathF.Max(Main.screenWidth, 960) * 0.85f / safeZoom;
        float halfArc = MathF.Atan2(halfSpan, arcRadius);
        Vector2 arcCenterWorld = input.EpicenterWorld + perpDown * arcRadius;

        scene.ActiveRibbons.Add(
            new UltSlashRibbon3D
            {
                Center3D = UltimateChoreoState.WorldPosToFlat3D(
                    arcCenterWorld,
                    input.SafeFrameOrigin,
                    dir
                ),
                AxisU3D = UltimateChoreoState.WorldDirToFlat3D(-perpDown, dir),
                AxisV3D = UltimateChoreoState.WorldDirToFlat3D(sweepDir, dir),
                StartAngle = -halfArc,
                EndAngle = halfArc,
                RadiusStart = arcRadius,
                RadiusEnd = arcRadius,
                WidthStart = 160f / safeZoom,
                WidthEnd = 95f / safeZoom,
                ZBiasEnd = 0f,
                Thick = 0.72f,
                Seed = 0.95f,
                Age = 0,
                MaxAge = 36,
                SweepFrames = Math.Max(1, input.BlurEndTick - input.CoilEndTick),
                Opacity = 1.0f,
                RazorWiden = 0.60f,
                IsPreemptive = false,
                IsResurge = true,
                DepthDimBias = 0f,
            }
        );

        UltCoord3D windupPoisedPos = UltimateChoreoState.WorldPosTo3DAtZ(
            input.WindupWorld,
            ScreenBreakFinisherTuning.ResurgeWindupZ,
            input.SafeFrameOrigin,
            dir
        );
        UltCoord3D flashEndPos = UltimateChoreoState.WorldPosTo3DAtZ(
            input.FlashEndWorld,
            ScreenBreakFinisherTuning.ResurgeOvershootZ,
            input.SafeFrameOrigin,
            dir
        );
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(windupPoisedPos.F, UltimateChoreoState.WaterPlaneU, windupPoisedPos.Z),
            input.SafeFrameOrigin,
            dir,
            230f,
            36,
            0.90f,
            doubleRing: true
        );
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(flashEndPos.F, UltimateChoreoState.WaterPlaneU, flashEndPos.Z),
            input.SafeFrameOrigin,
            dir,
            190f,
            34,
            0.75f,
            doubleRing: true
        );
    }

    private static void EvaluateZanshin(
        UltimateChoreoState state,
        Ult3DScene scene,
        in ResurgeInput input
    )
    {
        SpawnRibbon(state, scene, in input);
        int dir = input.LockedFacingDir;
        float z =
            (input.SwingTimer - input.BlurEndTick)
            / (float)Math.Max(1, input.SwingDuration - input.BlurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        var posWorld = Vector2.Lerp(input.FlashEndWorld, input.FinalSettleWorld, settle);
        float posZ = MathHelper.Lerp(ScreenBreakFinisherTuning.ResurgeOvershootZ, 0f, settle);
        state.PlayerPos3D = UltimateChoreoState.WorldPosTo3DAtZ(
            posWorld,
            posZ,
            input.SafeFrameOrigin,
            dir
        );
        state.VisualDrawDirection = dir;
        state.PlayerLeanShear =
            MathHelper.Lerp(0.46f, ScreenBreakFinisherTuning.HoldLean, settle) * dir;
        state.PlayerBodyTilt = MathHelper.Lerp(0.12f, 0f, settle) * dir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(
            0.90f,
            ScreenBreakFinisherTuning.HoldSquashStart,
            settle
        );
        state.PlayerStretchAmount = 0f;

        UltCoord3D followDir = UltimateChoreoState.Screen3D(
            dir,
            ScreenBreakFinisherTuning.HoldBladeX * dir,
            ScreenBreakFinisherTuning.HoldBladeY,
            ScreenBreakFinisherTuning.HoldBladeZ
        );
        state.SetBladeFromDirection(
            state.PlayerPos3D
                + UltimateChoreoState.Screen3D(
                    dir,
                    ScreenBreakFinisherTuning.HoldHandX * dir,
                    ScreenBreakFinisherTuning.HoldHandY,
                    ScreenBreakFinisherTuning.HoldHandZ
                ),
            followDir.SafeNormalize(UltimateChoreoState.Screen3D(dir, -1f, 0f, 0f)),
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(dir, 0f, 1f, ScreenBreakFinisherTuning.HoldBroadsideZ)
        );
        state.BladeGlowIntensity = MathHelper.Lerp(
            1.0f,
            ScreenBreakFinisherTuning.HoldGlowStart,
            settle
        );
    }
}
