using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateRainblade2Pose
{
    internal static void Evaluate(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float preFwd,
        int swingTimer,
        int prePhaseEndTick,
        int coilEndTick,
        int blurEndTick,
        int swingDuration,
        ref bool triggerWindupCue,
        ref int katanaVariantCue
    )
    {
        UltCoord3D preLowPos = new(preFwd, -68f, 172f);
        UltCoord3D coilLowPos = UltimateChoreoState.Screen3D(lockedFacingDir, 38f, -76f, 174f);
        UltCoord3D skyApexPos = UltimateChoreoState.Screen3D(lockedFacingDir, -22f, 136f, -295f);
        UltCoord3D skyZanshinPos = UltimateChoreoState.Screen3D(lockedFacingDir, -24f, 138f, -298f);

        if (swingTimer <= prePhaseEndTick)
        {
            EvaluatePreemptive(
                state,
                scene,
                prevPos,
                ownerSlot,
                safeFrameOrigin,
                lockedFacingDir,
                preFwd,
                preLowPos,
                swingTimer,
                prePhaseEndTick,
                ref katanaVariantCue
            );
        }
        else if (swingTimer < coilEndTick)
        {
            EvaluateCoil(
                state,
                scene,
                safeFrameOrigin,
                lockedFacingDir,
                preLowPos,
                coilLowPos,
                swingTimer,
                prePhaseEndTick,
                coilEndTick,
                ref triggerWindupCue
            );
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateDash(
                state,
                scene,
                prevPos,
                ownerSlot,
                safeFrameOrigin,
                lockedFacingDir,
                coilLowPos,
                skyApexPos,
                swingTimer,
                coilEndTick,
                blurEndTick
            );
        }
        else
        {
            EvaluateZanshin(
                state,
                scene,
                safeFrameOrigin,
                lockedFacingDir,
                coilLowPos,
                skyApexPos,
                skyZanshinPos,
                swingTimer,
                coilEndTick,
                blurEndTick,
                swingDuration
            );
        }

        state.PlayerVel3D = state.PlayerPos3D - prevPos;
    }

    internal static void EvaluateCoil(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D preLowPos,
        UltCoord3D coilLowPos,
        int swingTimer,
        int prePhaseEndTick,
        int coilEndTick,
        ref bool triggerWindupCue
    )
    {
        if (!state.WindupAudioPlayed)
        {
            state.WindupAudioPlayed = true;
            triggerWindupCue = true;
            UltimateChoreoState.SpawnWaterRipple(
                scene,
                new UltCoord3D(coilLowPos.F, UltimateChoreoState.WaterPlaneU, coilLowPos.Z),
                safeFrameOrigin,
                lockedFacingDir,
                130f,
                28,
                0.68f,
                doubleRing: true
            );
        }

        float c =
            (swingTimer - prePhaseEndTick) / (float)Math.Max(1, coilEndTick - prePhaseEndTick);
        state.PlayerPos3D = UltCoord3D.Lerp(preLowPos, coilLowPos, c);
        state.VisualDrawDirection = -lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(0.30f, 0.14f, c) * lockedFacingDir;
        state.PlayerBodyTilt = -0.10f * c * lockedFacingDir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.80f, 0.76f, c);
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = 0.60f + 0.25f * c;

        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 4f, -8f, 8f),
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.78f, -0.45f, 0.42f),
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0f, 0.9f, 0.3f)
        );
    }

    internal static void EvaluateDash(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D coilLowPos,
        UltCoord3D skyApexPos,
        int swingTimer,
        int coilEndTick,
        int blurEndTick
    )
    {
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        state.PlayerPos3D = UltCoord3D.Lerp(coilLowPos, skyApexPos, dashEase);
        state.VisualDrawDirection = -lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(0.10f, -0.38f, dashEase) * lockedFacingDir;
        state.PlayerBodyTilt = -0.22f * MathF.Sin(dashEase * MathHelper.PiOver2) * lockedFacingDir;
        state.PlayerWidthScale = 1.05f;
        state.PlayerSquashY = MathHelper.Lerp(0.82f, 1.06f, dashEase);
        state.ApplyDashStretch(
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            1.65f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi)
        );
        state.EmitDashEchoes(
            scene,
            prevPos,
            state.PlayerPos3D,
            count: 3,
            starkLead: true,
            initialAlpha: 0.68f
        );
        state.EmitWaterSprayAlongPath(
            ownerSlot,
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            3
        );

        SpawnRibbon(
            state,
            scene,
            safeFrameOrigin,
            lockedFacingDir,
            coilLowPos,
            coilEndTick,
            blurEndTick
        );

        float whipT = MathHelper.Clamp(u * 1.15f - 0.10f, 0f, 1f);
        UltCoord3D bladeDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.75f, -0.45f, 0.48f),
                UltimateChoreoState.Screen3D(lockedFacingDir, -0.62f, 0.68f, -0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, -0.6f, 0.7f, -0.4f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, -6f, 6f, -8f),
            bladeDir,
            UltimateChoreoState.BaseBladeLength3D * 1.08f,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.6f, 0.4f, 0.6f)
        );
        state.BladeGlowIntensity = 1.08f;
    }

    private static void SpawnRibbon(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D coilLowPos,
        int coilEndTick,
        int blurEndTick
    )
    {
        if (Main.dedServ || state.RealRibbonSpawned)
            return;

        state.RealRibbonSpawned = true;
        scene.ActiveRibbons.Add(
            new UltSlashRibbon3D
            {
                Center3D = UltimateChoreoState.Screen3D(lockedFacingDir, 8f, 24f, -65f),
                AxisU3D = UltimateChoreoState.Screen3D(lockedFacingDir, 0.60f, -0.68f, 0.42f),
                AxisV3D = UltimateChoreoState.Screen3D(lockedFacingDir, -0.55f, 0.56f, -0.62f),
                StartAngle = MathHelper.ToRadians(-25f),
                EndAngle = MathHelper.ToRadians(125f),
                RadiusStart = 215f,
                RadiusEnd = 265f,
                WidthStart = 115f,
                WidthEnd = 68f,
                ZBiasEnd = -230f,
                Thick = 0.64f,
                Seed = 0.67f,
                Age = 0,
                MaxAge = 28,
                SweepFrames = Math.Max(2, blurEndTick - coilEndTick),
                Opacity = 1.0f,
                RazorWiden = 0.48f,
                IsPreemptive = false,
                IsResurge = false,
                DepthDimBias = 0.12f,
            }
        );
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(coilLowPos.F, UltimateChoreoState.WaterPlaneU, coilLowPos.Z),
            safeFrameOrigin,
            lockedFacingDir,
            175f,
            30,
            0.80f,
            doubleRing: true
        );
    }

    private static void EvaluateZanshin(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D coilLowPos,
        UltCoord3D skyApexPos,
        UltCoord3D skyZanshinPos,
        int swingTimer,
        int coilEndTick,
        int blurEndTick,
        int swingDuration
    )
    {
        SpawnRibbon(
            state,
            scene,
            safeFrameOrigin,
            lockedFacingDir,
            coilLowPos,
            coilEndTick,
            blurEndTick
        );
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        state.PlayerPos3D = UltCoord3D.Lerp(skyApexPos, skyZanshinPos, settle);
        state.VisualDrawDirection = -lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(-0.38f, -0.22f, settle) * lockedFacingDir;
        state.PlayerBodyTilt = MathHelper.Lerp(-0.20f, -0.10f, settle) * lockedFacingDir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(1.04f, 0.96f, settle);
        state.PlayerStretchAmount = 0f;

        UltCoord3D poisedHighDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, -0.62f, 0.68f, -0.38f),
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.55f, 0.74f, -0.38f),
                settle
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, 0.55f, 0.74f, -0.38f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 4f, 10f, -6f),
            poisedHighDir,
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.2f, 0.4f, 0.85f)
        );
        state.BladeGlowIntensity = MathHelper.Lerp(0.85f, 0.42f, settle);
    }

    private static void EvaluatePreemptive(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float preFwd,
        UltCoord3D preLowPos,
        int swingTimer,
        int prePhaseEndTick,
        ref int katanaVariantCue
    )
    {
        float p = swingTimer / (float)Math.Max(1, prePhaseEndTick);
        float dropEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(p * 1.45f, 0f, 1f));

        if (!state.PreRippleSpawned)
        {
            state.PreRippleSpawned = true;
            katanaVariantCue = 1;
            UltimateChoreoState.SpawnWaterRipple(
                scene,
                new UltCoord3D(
                    state.StageStartPos3D.F,
                    UltimateChoreoState.WaterPlaneU,
                    state.StageStartPos3D.Z
                ),
                safeFrameOrigin,
                lockedFacingDir,
                110f,
                24,
                0.60f,
                doubleRing: false
            );
        }

        state.PlayerPos3D = UltCoord3D.Lerp(state.StageStartPos3D, preLowPos, dropEase);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(
            state.StageStartLean,
            0.36f * lockedFacingDir,
            dropEase
        );
        state.PlayerBodyTilt = 0.06f * lockedFacingDir * dropEase;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.92f, 0.80f, dropEase);

        if (p < 0.72f)
        {
            state.ApplyDashStretch(
                prevPos,
                state.PlayerPos3D,
                safeFrameOrigin,
                lockedFacingDir,
                0.92f * MathF.Sin(MathHelper.Clamp(p / 0.72f, 0f, 1f) * MathHelper.Pi)
            );
            if (swingTimer % 2 == 1)
                state.EmitDashEchoes(
                    scene,
                    prevPos,
                    state.PlayerPos3D,
                    count: 1,
                    starkLead: false,
                    initialAlpha: 0.42f
                );
            state.EmitWaterSprayAlongPath(
                ownerSlot,
                prevPos,
                state.PlayerPos3D,
                safeFrameOrigin,
                lockedFacingDir,
                2
            );
        }
        else
        {
            state.PlayerStretchAmount = 0f;
        }

        SpawnPreemptiveRibbon(state, scene, preFwd, prePhaseEndTick);

        float whipT = MathHelper.Clamp(p * 1.35f, 0f, 1f);
        UltCoord3D lowDir = UltCoord3D
            .Lerp(
                new UltCoord3D(0.55f, 0.34f, -0.15f),
                new UltCoord3D(0.84f, -0.38f, 0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(new UltCoord3D(0.84f, -0.38f, 0.38f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + new UltCoord3D(6f, -6f, 10f),
            lowDir,
            UltimateChoreoState.BaseBladeLength3D * 1.02f,
            new UltCoord3D(0f, 0.9f, 0.4f)
        );
        state.BladeGlowIntensity = 0.48f;
    }

    private static void SpawnPreemptiveRibbon(
        UltimateChoreoState state,
        Ult3DScene scene,
        float preFwd,
        int prePhaseEndTick
    )
    {
        if (Main.dedServ || state.PreRibbonSpawned)
            return;

        state.PreRibbonSpawned = true;
        scene.ActiveRibbons.Add(
            new UltSlashRibbon3D
            {
                Center3D = new UltCoord3D(preFwd * 0.74f, -38f, 118f),
                AxisU3D = new UltCoord3D(0.86f, -0.30f, 0.41f),
                AxisV3D = new UltCoord3D(-0.32f, -0.78f, 0.54f),
                StartAngle = MathHelper.ToRadians(-85f),
                EndAngle = MathHelper.ToRadians(42f),
                RadiusStart = 135f,
                RadiusEnd = 175f,
                WidthStart = 48f,
                WidthEnd = 64f,
                ZBiasEnd = 48f,
                Thick = 0.48f,
                Seed = 0.53f,
                Age = 0,
                MaxAge = Math.Max(10, prePhaseEndTick + 4),
                SweepFrames = Math.Max(2, prePhaseEndTick / 2),
                Opacity = 0.84f,
                RazorWiden = 0.28f,
                IsPreemptive = true,
                IsResurge = false,
                DepthDimBias = 0f,
            }
        );
    }
}
