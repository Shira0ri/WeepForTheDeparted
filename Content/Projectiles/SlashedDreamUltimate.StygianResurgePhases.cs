using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EmitResurgeWindupSpark()
    {
        if (!Main.dedServ && swingTimer % 2 == 0)
        {
            Vector2 tipWorld = Ult3DProjection.Project(
                Tip3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out _
            );
            Vector2 hiltWorld = Ult3DProjection.Project(
                Hilt3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out _
            );
            var edgePos = Vector2.Lerp(hiltWorld, tipWorld, Main.rand.NextFloat());
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                CasterProjectile.Slot(Projectile),
                edgePos + Main.rand.NextVector2Circular(12f, 12f),
                (hiltWorld - edgePos).SafeNormalize(Vector2.Zero) * 1.8f,
                new Color(255, 65, 95),
                0.65f
            );
        }
    }

    private void EmitResurgeWindupGleam(float c)
    {
        if (
            Owner == null
            || (c < 0.70f && !(IsFastUltimateEnabled && swingTimer >= coilEndTick - 1))
        )
            return;

        if (!Main.dedServ)
        {
            Vector2 hiltWorld = Ult3DProjection.Project(
                Hilt3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out float persp
            );
            Vector2 tipWorld = Ult3DProjection.Project(
                Tip3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out _
            );
            float gProg = c >= 0.70f ? (c - 0.70f) / 0.30f : 0.5f;
            float gAlpha = MathF.Sin(gProg * MathHelper.Pi);
            ActiveGleams.Add(
                new UltGleamFlash3D
                {
                    WorldPos = Vector2.Lerp(hiltWorld, tipWorld, 0.35f),
                    AxisAngle = (tipWorld - hiltWorld).ToRotation(),
                    Alpha = gAlpha * 0.95f,
                    Scale = persp * 0.85f,
                }
            );
        }
        if (!resurgeWindupFlashSpawned)
        {
            resurgeWindupFlashSpawned = true;
            if (Main.netMode == NetmodeID.SinglePlayer)
                SoundEngine.PlaySound(
                    SoundID.Item29 with
                    {
                        Pitch = 0.65f,
                        Volume = 0.65f,
                    },
                    Owner.Center
                );
            else if (Main.netMode == NetmodeID.Server)
                Cue(WeepCueId.UltKatanaVariant, 2);
        }
    }

    private void EvaluateResurgeWindup(UltCoord3D windupPoisedPos)
    {
        // Sub-phase 1: Calm Lethal Windup in Foreground Right (+Z)
        float c = swingTimer / (float)Math.Max(1, coilEndTick);
        float riseEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(c * 1.4f, 0f, 1f));
        PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, windupPoisedPos, riseEase);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(stageStartLean, 0.08f * LockedFacingDir, riseEase);
        PlayerBodyTilt = MathHelper.Lerp(0.08f, 0f, riseEase) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.78f, 1.0f, riseEase);
        PlayerStretchAmount = 0f;

        // Draw Naught cleanly back across body while crimson energy condenses to a razor-thin glow
        UltCoord3D drawBackDir = UltCoord3D
            .Lerp(Screen3D(0.75f, -0.32f, 0.35f), Screen3D(0.88f, -0.18f, 0.42f), riseEase)
            .SafeNormalize(Screen3D(0.88f, -0.18f, 0.42f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(6f, -2f, 10f),
            drawBackDir,
            BaseBladeLength3D * 1.04f,
            Screen3D(0.15f, 0.92f, -0.35f)
        );
        BladeGlowIntensity = 0.55f + 0.85f * c;

        if (swingTimer == Math.Min(2, Math.Max(1, coilEndTick - 1)))
        {
            SpawnWaterRipple(
                new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z),
                120f,
                34,
                0.45f,
                doubleRing: false
            );
        }

        EmitResurgeWindupSpark();

        // Sharp razor condensation gleam right before the instantaneous flash-step
        EmitResurgeWindupGleam(c);
    }

    private void SpawnResurgeRibbon(UltCoord3D windupPoisedPos, UltCoord3D flashEndLeftPos)
    {
        if (!Main.dedServ && !realRibbonSpawned)
        {
            realRibbonSpawned = true;
            ActiveRibbons.Add(
                new UltSlashRibbon3D
                {
                    Center3D = Screen3D(0f, 0f, -60f),
                    AxisU3D = Screen3D(0.90f, 0.02f, 0.44f),
                    AxisV3D = Screen3D(-0.44f, 0.05f, 0.90f),
                    StartAngle = MathHelper.ToRadians(25f),
                    EndAngle = MathHelper.ToRadians(185f),
                    RadiusStart = 285f,
                    RadiusEnd = 335f,
                    WidthStart = 175f,
                    WidthEnd = 105f,
                    ZBiasEnd = -280f,
                    Thick = 0.72f,
                    Seed = 0.95f,
                    Age = 0,
                    MaxAge = 36,
                    SweepFrames = Math.Max(1, blurEndTick - coilEndTick),
                    Opacity = 1.0f,
                    RazorWiden = 0.60f,
                    IsPreemptive = false,
                    IsResurge = true,
                    DepthDimBias = 0f,
                }
            );
            SpawnWaterRipple(
                new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z),
                230f,
                36,
                0.90f,
                doubleRing: true
            );
            SpawnWaterRipple(
                new UltCoord3D(flashEndLeftPos.F, WaterPlaneU, flashEndLeftPos.Z),
                190f,
                34,
                0.75f,
                doubleRing: true
            );
        }
    }

    private void EvaluateResurgeDash(
        UltCoord3D prevPos,
        UltCoord3D windupPoisedPos,
        UltCoord3D flashEndLeftPos
    )
    {
        // Sub-phase 2: Instantaneous 2-frame Flash-Step Smear from Right (+Z) all the way to Left (-Z)
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        PlayerPos3D = UltCoord3D.Lerp(windupPoisedPos, flashEndLeftPos, dashEase);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = -0.52f * LockedFacingDir;
        PlayerBodyTilt = -0.14f * LockedFacingDir;
        PlayerWidthScale = 1.0f;
        PlayerSquashY = 0.92f;
        ApplyDashStretch(prevPos, PlayerPos3D, 2.45f);
        EmitDashEchoes(prevPos, PlayerPos3D, count: 5, starkLead: true, initialAlpha: 0.85f);
        EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 6);

        SpawnResurgeRibbon(windupPoisedPos, flashEndLeftPos);

        UltCoord3D cleaveBladeDir = UltCoord3D
            .Lerp(Screen3D(0.88f, -0.18f, 0.42f), Screen3D(-0.92f, 0.06f, -0.38f), dashEase)
            .SafeNormalize(Screen3D(-0.92f, 0.06f, -0.38f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(-8f, 0f, -6f),
            cleaveBladeDir,
            BaseBladeLength3D * 1.15f,
            Screen3D(0f, 1f, 0.15f)
        );
        BladeGlowIntensity = 1.35f;
    }

    private void EvaluateResurgeZanshin(
        UltCoord3D windupPoisedPos,
        UltCoord3D flashEndLeftPos,
        UltCoord3D finalSettleLeftPos
    )
    {
        // Sub-phase 3: Composed follow-through in deep -Z Left
        SpawnResurgeRibbon(windupPoisedPos, flashEndLeftPos);
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        PlayerPos3D = UltCoord3D.Lerp(flashEndLeftPos, finalSettleLeftPos, settle);
        VisualDrawDirection = -LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(-0.46f, -0.18f, settle) * LockedFacingDir;
        PlayerBodyTilt = MathHelper.Lerp(-0.12f, 0f, settle) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.90f, 0.94f, settle);
        PlayerStretchAmount = 0f;

        UltCoord3D followDir = Screen3D(-0.88f, -0.22f, -0.42f)
            .SafeNormalize(Screen3D(-0.88f, -0.22f, -0.42f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(-6f, -4f, -6f),
            followDir,
            BaseBladeLength3D,
            Screen3D(0f, 0.9f, 0.35f)
        );
        BladeGlowIntensity = MathHelper.Lerp(1.0f, 0.40f, settle);
    }
}
