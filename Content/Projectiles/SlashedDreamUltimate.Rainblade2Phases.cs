using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EvaluateRainblade2Coil(UltCoord3D preLowPos, UltCoord3D coilLowPos)
    {
        // Sub-phase 2: Tight coiled low-draw crouch in Bottom-Right (-U, +Z)
        if (!windupAudioPlayed)
        {
            windupAudioPlayed = true;
            PlayWindupSounds();
            SpawnWaterRipple(
                new UltCoord3D(coilLowPos.F, WaterPlaneU, coilLowPos.Z),
                130f,
                28,
                0.68f,
                doubleRing: true
            );
        }

        float c =
            (swingTimer - prePhaseEndTick) / (float)Math.Max(1, coilEndTick - prePhaseEndTick);
        PlayerPos3D = UltCoord3D.Lerp(preLowPos, coilLowPos, c);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(0.30f, 0.14f, c) * LockedFacingDir;
        PlayerBodyTilt = -0.10f * c * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.80f, 0.76f, c);
        PlayerStretchAmount = 0f;
        BladeGlowIntensity = 0.60f + 0.25f * c;

        SetBladeFromDirection(
            PlayerPos3D + Screen3D(4f, -8f, 8f),
            Screen3D(0.78f, -0.45f, 0.42f),
            BaseBladeLength3D,
            Screen3D(0f, 0.9f, 0.3f)
        );
    }

    private void SpawnRainblade2Ribbon(UltCoord3D coilLowPos)
    {
        if (!Main.dedServ && !realRibbonSpawned)
        {
            realRibbonSpawned = true;
            ActiveRibbons.Add(
                new UltSlashRibbon3D
                {
                    Center3D = Screen3D(8f, 24f, -65f),
                    AxisU3D = Screen3D(0.60f, -0.68f, 0.42f),
                    AxisV3D = Screen3D(-0.55f, 0.56f, -0.62f),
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
            SpawnWaterRipple(
                new UltCoord3D(coilLowPos.F, WaterPlaneU, coilLowPos.Z),
                175f,
                30,
                0.80f,
                doubleRing: true
            );
        }
    }

    private void EvaluateRainblade2Dash(
        UltCoord3D prevPos,
        UltCoord3D coilLowPos,
        UltCoord3D skyApexPos
    )
    {
        // Sub-phase 3: Explosive rising diagonal cleave from Bottom-Right (-U, +Z) up into Upper-Left (+U, -Z)
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        PlayerPos3D = UltCoord3D.Lerp(coilLowPos, skyApexPos, dashEase);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(0.10f, -0.38f, dashEase) * LockedFacingDir;
        PlayerBodyTilt = -0.22f * MathF.Sin(dashEase * MathHelper.PiOver2) * LockedFacingDir;
        PlayerWidthScale = 1.05f;
        PlayerSquashY = MathHelper.Lerp(0.82f, 1.06f, dashEase);
        ApplyDashStretch(
            prevPos,
            PlayerPos3D,
            1.65f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi)
        );
        EmitDashEchoes(prevPos, PlayerPos3D, count: 3, starkLead: true, initialAlpha: 0.68f);
        EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 3);

        SpawnRainblade2Ribbon(coilLowPos);

        float whipT = MathHelper.Clamp(u * 1.15f - 0.10f, 0f, 1f);
        UltCoord3D bladeDir = UltCoord3D
            .Lerp(
                Screen3D(0.75f, -0.45f, 0.48f),
                Screen3D(-0.62f, 0.68f, -0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(Screen3D(-0.6f, 0.7f, -0.4f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(-6f, 6f, -8f),
            bladeDir,
            BaseBladeLength3D * 1.08f,
            Screen3D(0.6f, 0.4f, 0.6f)
        );
        BladeGlowIntensity = 1.08f;
    }

    private void EvaluateRainblade2Zanshin(
        UltCoord3D coilLowPos,
        UltCoord3D skyApexPos,
        UltCoord3D skyZanshinPos
    )
    {
        // Sub-phase 4: Held Upper-Left Zanshin end-pose storing gravity & rotational torque for Rainblade 3
        SpawnRainblade2Ribbon(coilLowPos);
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        PlayerPos3D = UltCoord3D.Lerp(skyApexPos, skyZanshinPos, settle);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(-0.38f, -0.22f, settle) * LockedFacingDir;
        PlayerBodyTilt = MathHelper.Lerp(-0.20f, -0.10f, settle) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(1.04f, 0.96f, settle);
        PlayerStretchAmount = 0f;

        // Odachi angled high behind the opposite shoulder, ready to plunge downward in Stage 2 -> 3
        UltCoord3D poisedHighDir = UltCoord3D
            .Lerp(Screen3D(-0.62f, 0.68f, -0.38f), Screen3D(0.55f, 0.74f, -0.38f), settle)
            .SafeNormalize(Screen3D(0.55f, 0.74f, -0.38f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(4f, 10f, -6f),
            poisedHighDir,
            BaseBladeLength3D,
            Screen3D(0.2f, 0.4f, 0.85f)
        );
        BladeGlowIntensity = MathHelper.Lerp(0.85f, 0.42f, settle);
    }

    private void BeginRainblade2Preemptive()
    {
        if (Owner == null)
            return;

        if (!preRippleSpawned)
        {
            preRippleSpawned = true;
            if (Main.netMode == NetmodeID.SinglePlayer)
                SoundEngine.PlaySound(
                    WeepSound.KatanaB with
                    {
                        Volume = 0.62f,
                        Pitch = 0.28f,
                    },
                    Owner.Center
                );
            else if (Main.netMode == NetmodeID.Server)
                Cue(WeepCueId.UltKatanaVariant, 1);
            SpawnWaterRipple(
                new UltCoord3D(stageStartPos3D.F, WaterPlaneU, stageStartPos3D.Z),
                110f,
                24,
                0.60f,
                doubleRing: false
            );
        }
    }

    private void SpawnRainblade2PreemptiveRibbon(float preFwd)
    {
        if (!Main.dedServ && !preRibbonSpawned)
        {
            preRibbonSpawned = true;
            ActiveRibbons.Add(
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
}
