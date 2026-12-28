using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateRainblade3Pose
{
    internal static void Evaluate(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        int swingTimer,
        int coilEndTick,
        int blurEndTick,
        int swingDuration
    )
    {
        UltCoord3D coilHighPos = UltimateChoreoState.Screen3D(lockedFacingDir, -20f, 144f, -296f);
        UltCoord3D crashLowPos = UltimateChoreoState.Screen3D(lockedFacingDir, 42f, -78f, 178f);
        UltCoord3D zanshinLowPos = UltimateChoreoState.Screen3D(lockedFacingDir, 44f, -82f, 174f);

        if (swingTimer < coilEndTick)
        {
            EvaluateCoil(state, lockedFacingDir, coilHighPos, swingTimer, coilEndTick);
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
                coilHighPos,
                crashLowPos,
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
                crashLowPos,
                zanshinLowPos,
                swingTimer,
                coilEndTick,
                blurEndTick,
                swingDuration
            );
        }

        state.PlayerVel3D = state.PlayerPos3D - prevPos;
    }

    internal static void EvaluateDash(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D coilHighPos,
        UltCoord3D crashLowPos,
        int swingTimer,
        int coilEndTick,
        int blurEndTick
    )
    {
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        state.PlayerPos3D = UltCoord3D.Lerp(coilHighPos, crashLowPos, dashEase);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(-0.20f, 0.50f, dashEase) * lockedFacingDir;
        state.PlayerBodyTilt = 0.24f * MathF.Sin(dashEase * MathHelper.PiOver2) * lockedFacingDir;
        state.PlayerWidthScale = 1.12f;
        state.PlayerSquashY = MathHelper.Lerp(0.92f, 0.82f, dashEase);
        state.ApplyDashStretch(
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            1.75f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi)
        );
        state.EmitDashEchoes(
            scene,
            prevPos,
            state.PlayerPos3D,
            count: 4,
            starkLead: true,
            initialAlpha: 0.74f
        );
        state.EmitWaterSprayAlongPath(
            ownerSlot,
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            4
        );

        SpawnRibbon(
            state,
            scene,
            safeFrameOrigin,
            lockedFacingDir,
            crashLowPos,
            coilEndTick,
            blurEndTick
        );

        float whipT = MathHelper.Clamp(u * 1.18f - 0.12f, 0f, 1f);
        UltCoord3D bladeDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, -0.55f, 0.78f, -0.28f),
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.84f, -0.42f, 0.34f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, 0.8f, -0.4f, 0.35f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 12f, -6f, 14f),
            bladeDir,
            UltimateChoreoState.BaseBladeLength3D * 1.12f,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.35f, 0.82f, -0.45f)
        );
        state.BladeGlowIntensity = 1.18f;
    }

    private static void EvaluateCoil(
        UltimateChoreoState state,
        int lockedFacingDir,
        UltCoord3D coilHighPos,
        int swingTimer,
        int coilEndTick
    )
    {
        float c = swingTimer / (float)Math.Max(1, coilEndTick);
        float easeC = Ult3DProjection.EaseOutCubic(c);
        state.PlayerPos3D = UltCoord3D.Lerp(state.StageStartPos3D, coilHighPos, easeC);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(
            state.StageStartLean,
            -0.24f * lockedFacingDir,
            easeC
        );
        state.PlayerBodyTilt = MathHelper.Lerp(-0.10f, 0.14f, easeC) * lockedFacingDir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.96f, 0.88f, easeC);
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = 0.60f + 0.30f * easeC;

        UltCoord3D windDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.55f, 0.74f, -0.38f),
                UltimateChoreoState.Screen3D(lockedFacingDir, -0.55f, 0.78f, -0.28f),
                easeC
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, -0.5f, 0.8f, -0.3f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, -4f, 10f, -4f),
            windDir,
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.3f, 0.2f, 0.9f)
        );
    }

    private static void SpawnRibbon(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D crashLowPos,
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
                Center3D = UltimateChoreoState.Screen3D(lockedFacingDir, 12f, 20f, -40f),
                AxisU3D = UltimateChoreoState.Screen3D(lockedFacingDir, -0.52f, 0.65f, -0.55f),
                AxisV3D = UltimateChoreoState.Screen3D(lockedFacingDir, 0.68f, -0.55f, 0.48f),
                StartAngle = MathHelper.ToRadians(-10f),
                EndAngle = MathHelper.ToRadians(142f),
                RadiusStart = 200f,
                RadiusEnd = 275f,
                WidthStart = 72f,
                WidthEnd = 152f,
                ZBiasEnd = 225f,
                Thick = 0.68f,
                Seed = 0.81f,
                Age = 0,
                MaxAge = 32,
                SweepFrames = Math.Max(2, blurEndTick - coilEndTick),
                Opacity = 1.0f,
                RazorWiden = 0.55f,
                IsPreemptive = false,
                IsResurge = false,
                DepthDimBias = 0f,
            }
        );
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(crashLowPos.F, UltimateChoreoState.WaterPlaneU, crashLowPos.Z),
            safeFrameOrigin,
            lockedFacingDir,
            220f,
            36,
            0.92f,
            doubleRing: true
        );
    }

    private static void EvaluateZanshin(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D crashLowPos,
        UltCoord3D zanshinLowPos,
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
            crashLowPos,
            coilEndTick,
            blurEndTick
        );
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        state.PlayerPos3D = UltCoord3D.Lerp(crashLowPos, zanshinLowPos, settle);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(0.50f, 0.36f, settle) * lockedFacingDir;
        state.PlayerBodyTilt = MathHelper.Lerp(0.20f, 0.08f, settle) * lockedFacingDir;
        state.PlayerWidthScale = 1.06f;
        state.PlayerSquashY = MathHelper.Lerp(0.80f, 0.78f, settle);
        state.PlayerStretchAmount = 0f;

        UltCoord3D extDir = UltimateChoreoState
            .Screen3D(lockedFacingDir, 0.86f, -0.36f, 0.35f)
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, 0.86f, -0.36f, 0.35f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 12f, -6f, 12f),
            extDir,
            UltimateChoreoState.BaseBladeLength3D * 1.05f,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.35f, 0.82f, -0.45f)
        );
        state.BladeGlowIntensity = MathHelper.Lerp(0.95f, 0.45f, settle);
    }
}
