using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class UltimateRainblade1Pose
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
        UltCoord3D preEndPos = new(preFwd, -6f, -215f);
        UltCoord3D coilPos = new(preFwd * 0.72f, -12f, -230f);
        UltCoord3D realApexPos = UltimateChoreoState.Screen3D(lockedFacingDir, 40f, 2f, 166f);
        UltCoord3D zanshinEndPos = UltimateChoreoState.Screen3D(lockedFacingDir, 44f, -6f, 160f);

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
                preEndPos,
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
                preEndPos,
                coilPos,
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
                coilPos,
                realApexPos,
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
                realApexPos,
                zanshinEndPos,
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
        UltCoord3D preEndPos,
        UltCoord3D coilPos,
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
                new UltCoord3D(coilPos.F, UltimateChoreoState.WaterPlaneU, coilPos.Z),
                safeFrameOrigin,
                lockedFacingDir,
                110f,
                26,
                0.60f,
                doubleRing: true
            );
        }

        float c =
            (swingTimer - prePhaseEndTick) / (float)Math.Max(1, coilEndTick - prePhaseEndTick);
        state.PlayerPos3D = UltCoord3D.Lerp(preEndPos, coilPos, c);
        state.VisualDrawDirection = -lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(
            0.18f * lockedFacingDir,
            -0.34f * lockedFacingDir,
            c
        );
        state.PlayerBodyTilt = -0.06f * lockedFacingDir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.88f, 0.82f, c);
        state.PlayerStretchAmount = 0f;
        state.BladeGlowIntensity = 0.55f + 0.25f * c;

        state.SetBladeFromDirection(
            state.PlayerPos3D + new UltCoord3D(-4f, -6f, -6f),
            new UltCoord3D(-0.88f, -0.18f, -0.44f),
            UltimateChoreoState.BaseBladeLength3D,
            new UltCoord3D(0f, 0.9f, 0.35f)
        );
    }

    internal static void EvaluateDash(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D coilPos,
        UltCoord3D realApexPos,
        int swingTimer,
        int coilEndTick,
        int blurEndTick
    )
    {
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        state.PlayerPos3D = UltCoord3D.Lerp(coilPos, realApexPos, dashEase);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(-0.15f, 0.46f, dashEase) * lockedFacingDir;
        state.PlayerBodyTilt = 0.08f * dashEase * lockedFacingDir;
        state.PlayerWidthScale = 1.08f;
        state.PlayerSquashY = 0.90f;
        state.ApplyDashStretch(
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            1.55f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi)
        );
        state.EmitDashEchoes(
            scene,
            prevPos,
            state.PlayerPos3D,
            count: 3,
            starkLead: true,
            initialAlpha: 0.65f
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
            realApexPos,
            coilEndTick,
            blurEndTick
        );

        float whipT = MathHelper.Clamp(u * 1.18f - 0.12f, 0f, 1f);
        UltCoord3D bladeDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, -0.85f, -0.10f, -0.48f),
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.92f, 0.08f, 0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, 1f, 0f, 0.4f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 10f, -2f, 14f),
            bladeDir,
            UltimateChoreoState.BaseBladeLength3D * 1.06f,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0f, 0.94f, -0.34f)
        );
        state.BladeGlowIntensity = 1.05f;
    }

    private static void SpawnRibbon(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D realApexPos,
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
                Center3D = UltimateChoreoState.Screen3D(lockedFacingDir, 18f, -2f, 20f),
                AxisU3D = UltimateChoreoState.Screen3D(lockedFacingDir, 0.88f, -0.04f, 0.47f),
                AxisV3D = UltimateChoreoState.Screen3D(lockedFacingDir, -0.45f, 0.12f, 0.89f),
                StartAngle = MathHelper.ToRadians(-140f),
                EndAngle = MathHelper.ToRadians(28f),
                RadiusStart = 175f,
                RadiusEnd = 245f,
                WidthStart = 76f,
                WidthEnd = 132f,
                ZBiasEnd = 148f,
                Thick = 0.62f,
                Seed = 0.31f,
                Age = 0,
                MaxAge = 26,
                SweepFrames = Math.Max(2, blurEndTick - coilEndTick),
                Opacity = 1.0f,
                RazorWiden = 0.48f,
                IsPreemptive = false,
                IsResurge = false,
                DepthDimBias = 0f,
            }
        );
        UltimateChoreoState.SpawnWaterRipple(
            scene,
            new UltCoord3D(realApexPos.F, UltimateChoreoState.WaterPlaneU, realApexPos.Z),
            safeFrameOrigin,
            lockedFacingDir,
            190f,
            34,
            0.85f,
            doubleRing: true
        );
    }

    private static void EvaluateZanshin(
        UltimateChoreoState state,
        Ult3DScene scene,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        UltCoord3D realApexPos,
        UltCoord3D zanshinEndPos,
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
            realApexPos,
            coilEndTick,
            blurEndTick
        );
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        state.PlayerPos3D = UltCoord3D.Lerp(realApexPos, zanshinEndPos, settle);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = MathHelper.Lerp(0.46f, 0.22f, settle) * lockedFacingDir;
        state.PlayerBodyTilt = MathHelper.Lerp(0.08f, 0.02f, settle) * lockedFacingDir;
        state.PlayerWidthScale = 1f;
        state.PlayerSquashY = MathHelper.Lerp(0.88f, 0.92f, settle);
        state.PlayerStretchAmount = 0f;

        UltCoord3D followDir = UltCoord3D
            .Lerp(
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.92f, 0.08f, 0.38f),
                UltimateChoreoState.Screen3D(lockedFacingDir, 0.76f, -0.14f, -0.63f),
                settle
            )
            .SafeNormalize(UltimateChoreoState.Screen3D(lockedFacingDir, 0.8f, -0.1f, -0.5f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + UltimateChoreoState.Screen3D(lockedFacingDir, 8f, -3f, 8f),
            followDir,
            UltimateChoreoState.BaseBladeLength3D,
            UltimateChoreoState.Screen3D(lockedFacingDir, 0.2f, 0.92f, -0.32f)
        );
        state.BladeGlowIntensity = MathHelper.Lerp(0.85f, 0.38f, settle);
    }

    private static void EvaluatePreemptive(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float preFwd,
        UltCoord3D preEndPos,
        int swingTimer,
        int prePhaseEndTick,
        ref int katanaVariantCue
    )
    {
        float p = swingTimer / (float)Math.Max(1, prePhaseEndTick);
        int preDashStart = Math.Max(1, prePhaseEndTick / 4);
        int preDashEnd = Math.Max(preDashStart + 1, (int)MathF.Round(prePhaseEndTick * 0.62f));

        if (!state.PreRippleSpawned)
        {
            state.PreRippleSpawned = true;
            katanaVariantCue = 0;
            UltimateChoreoState.SpawnWaterRipple(
                scene,
                new UltCoord3D(
                    state.StageStartPos3D.F,
                    UltimateChoreoState.WaterPlaneU,
                    state.StageStartPos3D.Z
                ),
                safeFrameOrigin,
                lockedFacingDir,
                95f,
                24,
                0.55f,
                doubleRing: false
            );
        }

        if (swingTimer < preDashStart)
        {
            state.PlayerPos3D = UltCoord3D.Lerp(
                state.StageStartPos3D,
                state.StageStartPos3D + new UltCoord3D(-8f, -5f, 18f),
                swingTimer / (float)Math.Max(1, preDashStart)
            );
            state.VisualDrawDirection = lockedFacingDir;
            state.PlayerLeanShear = -0.14f * lockedFacingDir;
            state.PlayerSquashY = 0.88f;
            state.PlayerStretchAmount = 0f;
            state.SetBladeFromDirection(
                state.PlayerPos3D + new UltCoord3D(6f, -2f, 8f),
                new UltCoord3D(0.55f, 0.22f, 0.80f),
                UltimateChoreoState.BaseBladeLength3D,
                new UltCoord3D(0f, 1f, 0f)
            );
        }
        else if (swingTimer <= preDashEnd)
        {
            EvaluatePreDash(
                state,
                scene,
                prevPos,
                ownerSlot,
                safeFrameOrigin,
                lockedFacingDir,
                preFwd,
                preEndPos,
                swingTimer,
                prePhaseEndTick,
                preDashStart,
                preDashEnd
            );
        }
        else
        {
            state.PlayerPos3D = preEndPos;
            state.VisualDrawDirection = lockedFacingDir;
            state.PlayerLeanShear = 0.26f * lockedFacingDir;
            state.PlayerSquashY = 0.88f;
            state.PlayerStretchAmount = 0f;
            state.SetBladeFromDirection(
                state.PlayerPos3D + new UltCoord3D(6f, -4f, -6f),
                new UltCoord3D(-0.35f, -0.12f, -0.92f),
                UltimateChoreoState.BaseBladeLength3D,
                new UltCoord3D(0f, 1f, 0f)
            );
        }

        state.BladeGlowIntensity = 0.42f;
        state.PlayerWidthScale = 1f;
        state.PlayerBodyTilt = 0.06f * lockedFacingDir * p;
    }

    private static void EvaluatePreDash(
        UltimateChoreoState state,
        Ult3DScene scene,
        UltCoord3D prevPos,
        int ownerSlot,
        Vector2 safeFrameOrigin,
        int lockedFacingDir,
        float preFwd,
        UltCoord3D preEndPos,
        int swingTimer,
        int prePhaseEndTick,
        int preDashStart,
        int preDashEnd
    )
    {
        float u = (swingTimer - preDashStart) / (float)Math.Max(1, preDashEnd - preDashStart);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        state.PlayerPos3D = UltCoord3D.Lerp(state.StageStartPos3D, preEndPos, dashEase);
        state.VisualDrawDirection = lockedFacingDir;
        state.PlayerLeanShear = 0.36f * lockedFacingDir;
        state.PlayerSquashY = 0.90f;
        state.ApplyDashStretch(
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            1.12f * MathF.Sin(u * MathHelper.Pi)
        );
        state.EmitDashEchoes(
            scene,
            prevPos,
            state.PlayerPos3D,
            count: 2,
            starkLead: false,
            initialAlpha: 0.44f
        );
        state.EmitWaterSprayAlongPath(
            ownerSlot,
            prevPos,
            state.PlayerPos3D,
            safeFrameOrigin,
            lockedFacingDir,
            2
        );

        if (!Main.dedServ && !state.PreRibbonSpawned)
        {
            state.PreRibbonSpawned = true;
            scene.ActiveRibbons.Add(
                new UltSlashRibbon3D
                {
                    Center3D = new UltCoord3D(preFwd * 0.78f, -3f, -85f),
                    AxisU3D = new UltCoord3D(0.86f, -0.05f, 0.50f),
                    AxisV3D = new UltCoord3D(-0.48f, 0.08f, 0.87f),
                    StartAngle = MathHelper.ToRadians(30f),
                    EndAngle = MathHelper.ToRadians(-140f),
                    RadiusStart = 140f,
                    RadiusEnd = 180f,
                    WidthStart = 46f,
                    WidthEnd = 62f,
                    ZBiasEnd = -95f,
                    Thick = 0.48f,
                    Seed = 0.17f,
                    Age = 0,
                    MaxAge = Math.Max(10, prePhaseEndTick + 4),
                    SweepFrames = Math.Max(2, preDashEnd - preDashStart + 1),
                    Opacity = 0.82f,
                    RazorWiden = 0.24f,
                    IsPreemptive = true,
                    IsResurge = false,
                    DepthDimBias = 0.14f,
                }
            );
        }

        float whipT = MathHelper.Clamp(u * 1.15f - 0.10f, 0f, 1f);
        UltCoord3D sweepDir = UltCoord3D
            .Lerp(
                new UltCoord3D(0.50f, 0.14f, 0.85f),
                new UltCoord3D(-0.35f, -0.10f, -0.93f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(new UltCoord3D(0.75f, 0f, -0.65f));
        state.SetBladeFromDirection(
            state.PlayerPos3D + new UltCoord3D(8f, -2f, -4f),
            sweepDir,
            UltimateChoreoState.BaseBladeLength3D * 1.02f,
            new UltCoord3D(0f, 1f, 0f)
        );
    }
}
