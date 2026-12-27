using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EvaluateRainblade3Coil(UltCoord3D coilHighPos)
    {
        // Sub-phase 1: Tight torque spin/step-through high in Upper-Left (+U, -Z)
        float c = swingTimer / (float)Math.Max(1, coilEndTick);
        float easeC = Ult3DProjection.EaseOutCubic(c);
        PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, coilHighPos, easeC);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(stageStartLean, -0.24f * LockedFacingDir, easeC);
        PlayerBodyTilt = MathHelper.Lerp(-0.10f, 0.14f, easeC) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.96f, 0.88f, easeC);
        PlayerStretchAmount = 0f;
        BladeGlowIntensity = 0.60f + 0.30f * easeC;

        UltCoord3D windDir = UltCoord3D
            .Lerp(Screen3D(0.55f, 0.74f, -0.38f), Screen3D(-0.55f, 0.78f, -0.28f), easeC)
            .SafeNormalize(Screen3D(-0.5f, 0.8f, -0.3f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(-4f, 10f, -4f),
            windDir,
            BaseBladeLength3D,
            Screen3D(0.3f, 0.2f, 0.9f)
        );
    }

    private void SpawnRainblade3Ribbon(UltCoord3D crashLowPos)
    {
        if (!Main.dedServ && !realRibbonSpawned)
        {
            realRibbonSpawned = true;
            ActiveRibbons.Add(
                new UltSlashRibbon3D
                {
                    Center3D = Screen3D(12f, 20f, -40f),
                    AxisU3D = Screen3D(-0.52f, 0.65f, -0.55f),
                    AxisV3D = Screen3D(0.68f, -0.55f, 0.48f),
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
            SpawnWaterRipple(
                new UltCoord3D(crashLowPos.F, WaterPlaneU, crashLowPos.Z),
                220f,
                36,
                0.92f,
                doubleRing: true
            );
        }
    }

    private void EvaluateRainblade3Dash(
        UltCoord3D prevPos,
        UltCoord3D coilHighPos,
        UltCoord3D crashLowPos
    )
    {
        // Sub-phase 2: Blinding plunging dash-blur from Upper-Left (+U, -Z) crashing down-outward to Bottom-Right (-U, +Z)
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        PlayerPos3D = UltCoord3D.Lerp(coilHighPos, crashLowPos, dashEase);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(-0.20f, 0.50f, dashEase) * LockedFacingDir;
        PlayerBodyTilt = 0.24f * MathF.Sin(dashEase * MathHelper.PiOver2) * LockedFacingDir;
        PlayerWidthScale = 1.12f;
        PlayerSquashY = MathHelper.Lerp(0.92f, 0.82f, dashEase);
        ApplyDashStretch(
            prevPos,
            PlayerPos3D,
            1.75f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi)
        );
        EmitDashEchoes(prevPos, PlayerPos3D, count: 4, starkLead: true, initialAlpha: 0.74f);
        EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 4);

        SpawnRainblade3Ribbon(crashLowPos);

        float whipT = MathHelper.Clamp(u * 1.18f - 0.12f, 0f, 1f);
        UltCoord3D bladeDir = UltCoord3D
            .Lerp(
                Screen3D(-0.55f, 0.78f, -0.28f),
                Screen3D(0.84f, -0.42f, 0.34f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(Screen3D(0.8f, -0.4f, 0.35f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(12f, -6f, 14f),
            bladeDir,
            BaseBladeLength3D * 1.12f,
            Screen3D(0.35f, 0.82f, -0.45f)
        );
        BladeGlowIntensity = 1.18f;
    }

    private void EvaluateRainblade3Zanshin(UltCoord3D crashLowPos, UltCoord3D zanshinLowPos)
    {
        // Sub-phase 3: Hardest Rainblade hitstop & lower/wider crouched Zanshin in Bottom-Right foreground
        SpawnRainblade3Ribbon(crashLowPos);
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        PlayerPos3D = UltCoord3D.Lerp(crashLowPos, zanshinLowPos, settle);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(0.50f, 0.36f, settle) * LockedFacingDir;
        PlayerBodyTilt = MathHelper.Lerp(0.20f, 0.08f, settle) * LockedFacingDir;
        PlayerWidthScale = 1.06f;
        PlayerSquashY = MathHelper.Lerp(0.80f, 0.78f, settle);
        PlayerStretchAmount = 0f;

        UltCoord3D extDir = Screen3D(0.86f, -0.36f, 0.35f)
            .SafeNormalize(Screen3D(0.86f, -0.36f, 0.35f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(12f, -6f, 12f),
            extDir,
            BaseBladeLength3D * 1.05f,
            Screen3D(0.35f, 0.82f, -0.45f)
        );
        BladeGlowIntensity = MathHelper.Lerp(0.95f, 0.45f, settle);
    }
}
