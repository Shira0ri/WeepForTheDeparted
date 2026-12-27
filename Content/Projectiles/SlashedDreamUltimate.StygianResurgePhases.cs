using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal UltCoord3D WorldPosTo3DAtZ(Vector2 worldPos, float z)
    {
        float clampedZ = MathHelper.Clamp(z, Ult3DProjection.MinZ, Ult3DProjection.MaxZ);
        float persp = Ult3DProjection.GetPerspectiveScale(clampedZ);
        float dir = LockedFacingDir < 0 ? -1f : 1f;
        float f =
            ((worldPos.X - SafeFrameOrigin.X) - clampedZ * Ult3DProjection.ZHorizontalSkew)
            / (dir * persp);
        float u =
            (-(worldPos.Y - SafeFrameOrigin.Y) + clampedZ * Ult3DProjection.ZVerticalHorizonBias)
            / persp;
        return new UltCoord3D(f, u, clampedZ);
    }

    private UltCoord3D WorldPosToFlat3D(Vector2 worldPos) => WorldPosTo3DAtZ(worldPos, 0f);

    private UltCoord3D WorldDirToFlat3D(Vector2 worldDir)
    {
        float dir = LockedFacingDir < 0 ? -1f : 1f;
        return new(worldDir.X * dir, -worldDir.Y, 0f);
    }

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

    private void EvaluateResurgeWindup(UltCoord3D prevPos, Vector2 windupWorld)
    {
        float c = swingTimer / (float)Math.Max(1, coilEndTick);
        float riseEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(c * 1.4f, 0f, 1f));
        Vector2 stageStartWorld = Ult3DProjection.Project(
            stageStartPos3D,
            SafeFrameOrigin,
            LockedFacingDir,
            out _
        );
        var posWorld = Vector2.Lerp(stageStartWorld, windupWorld, riseEase);
        float posZ = MathHelper.Lerp(
            stageStartPos3D.Z,
            ScreenBreakFinisherTuning.ResurgeWindupZ,
            riseEase
        );
        PlayerPos3D = WorldPosTo3DAtZ(posWorld, posZ);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(stageStartLean, -0.08f * LockedFacingDir, riseEase);
        PlayerBodyTilt = MathHelper.Lerp(-0.08f, 0f, riseEase) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.78f, 1.0f, riseEase);
        PlayerStretchAmount = 0f;

        Vector2 prevWorld = Ult3DProjection.Project(
            prevPos,
            SafeFrameOrigin,
            LockedFacingDir,
            out _
        );
        float stepDist = Vector2.Distance(prevWorld, posWorld);
        if (stepDist >= ScreenBreakFinisherTuning.ResurgeWindupEchoMinStepPx)
        {
            int echoCount = stepDist >= 110f ? 3 : 2;
            EmitDashEchoes(
                prevPos,
                PlayerPos3D,
                count: echoCount,
                starkLead: false,
                initialAlpha: 0.42f
            );
        }

        UltCoord3D drawBackDir = UltCoord3D
            .Lerp(
                Screen3D(-0.75f * LockedFacingDir, -0.32f, -0.35f),
                Screen3D(-0.88f * LockedFacingDir, -0.18f, -0.42f),
                riseEase
            )
            .SafeNormalize(Screen3D(-0.88f * LockedFacingDir, -0.18f, -0.42f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(-6f * LockedFacingDir, -2f, -10f),
            drawBackDir,
            BaseBladeLength3D * 1.04f,
            Screen3D(0.15f * LockedFacingDir, 0.92f, 0.35f)
        );
        BladeGlowIntensity = 0.55f + 0.85f * c;

        if (swingTimer == Math.Min(2, Math.Max(1, coilEndTick - 1)))
        {
            UltCoord3D windupPoisedPos = WorldPosTo3DAtZ(
                windupWorld,
                ScreenBreakFinisherTuning.ResurgeWindupZ
            );
            SpawnWaterRipple(
                new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z),
                120f,
                34,
                0.45f,
                doubleRing: false
            );
        }

        EmitResurgeWindupSpark();
        EmitResurgeWindupGleam(c);
    }

    private void SpawnResurgeRibbon(
        Vector2 windupWorld,
        Vector2 flashEndWorld,
        Vector2 epicenterWorld,
        float worldSeamAngle,
        float zoom
    )
    {
        if (!Main.dedServ && !realRibbonSpawned)
        {
            realRibbonSpawned = true;
            float dirSign = LockedFacingDir < 0 ? -1f : 1f;
            Vector2 baseSeamDir = new(MathF.Cos(worldSeamAngle), MathF.Sin(worldSeamAngle));
            Vector2 sweepDir = dirSign < 0f ? -baseSeamDir : baseSeamDir;
            Vector2 perpDown = new(-sweepDir.Y * dirSign, sweepDir.X * dirSign);
            float safeZoom = MathF.Max(zoom, 0.5f);
            float arcRadius = 6400f / safeZoom;
            float halfSpan = MathF.Max(Main.screenWidth, 960) * 0.85f / safeZoom;
            float halfArc = MathF.Atan2(halfSpan, arcRadius);
            Vector2 arcCenterWorld = epicenterWorld + perpDown * arcRadius;

            ActiveRibbons.Add(
                new UltSlashRibbon3D
                {
                    Center3D = WorldPosToFlat3D(arcCenterWorld),
                    AxisU3D = WorldDirToFlat3D(-perpDown),
                    AxisV3D = WorldDirToFlat3D(sweepDir),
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
                    SweepFrames = Math.Max(1, blurEndTick - coilEndTick),
                    Opacity = 1.0f,
                    RazorWiden = 0.60f,
                    IsPreemptive = false,
                    IsResurge = true,
                    DepthDimBias = 0f,
                }
            );
            UltCoord3D windupPoisedPos = WorldPosTo3DAtZ(
                windupWorld,
                ScreenBreakFinisherTuning.ResurgeWindupZ
            );
            UltCoord3D flashEndPos = WorldPosTo3DAtZ(
                flashEndWorld,
                ScreenBreakFinisherTuning.ResurgeOvershootZ
            );
            SpawnWaterRipple(
                new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z),
                230f,
                36,
                0.90f,
                doubleRing: true
            );
            SpawnWaterRipple(
                new UltCoord3D(flashEndPos.F, WaterPlaneU, flashEndPos.Z),
                190f,
                34,
                0.75f,
                doubleRing: true
            );
        }
    }

    private void EvaluateResurgeDash(
        UltCoord3D prevPos,
        Vector2 windupWorld,
        Vector2 flashEndWorld,
        Vector2 epicenterWorld,
        float worldSeamAngle,
        float ribbonZoom
    )
    {
        float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
        float dashEase = Ult3DProjection.EaseOutCubic(u);
        var posWorld = Vector2.Lerp(windupWorld, flashEndWorld, dashEase);
        float posZ = MathHelper.Lerp(
            ScreenBreakFinisherTuning.ResurgeWindupZ,
            ScreenBreakFinisherTuning.ResurgeOvershootZ,
            dashEase
        );
        PlayerPos3D = WorldPosTo3DAtZ(posWorld, posZ);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = 0.52f * LockedFacingDir;
        PlayerBodyTilt = 0.14f * LockedFacingDir;
        PlayerWidthScale = 1.0f;
        PlayerSquashY = 0.92f;
        ApplyDashStretch(prevPos, PlayerPos3D, 2.45f);
        EmitDashEchoes(prevPos, PlayerPos3D, count: 5, starkLead: true, initialAlpha: 0.85f);
        EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 6);

        SpawnResurgeRibbon(windupWorld, flashEndWorld, epicenterWorld, worldSeamAngle, ribbonZoom);

        UltCoord3D cleaveBladeDir = UltCoord3D
            .Lerp(
                Screen3D(-0.88f * LockedFacingDir, -0.18f, -0.42f),
                Screen3D(0.92f * LockedFacingDir, 0.18f, 0.34f),
                dashEase
            )
            .SafeNormalize(Screen3D(0.92f * LockedFacingDir, 0.18f, 0.34f));
        SetBladeFromDirection(
            PlayerPos3D + Screen3D(8f * LockedFacingDir, 0f, 6f),
            cleaveBladeDir,
            BaseBladeLength3D * 1.15f,
            Screen3D(0f, 1f, 0.15f)
        );
        BladeGlowIntensity = 1.35f;
    }

    private void EvaluateResurgeZanshin(
        Vector2 windupWorld,
        Vector2 flashEndWorld,
        Vector2 finalSettleWorld,
        Vector2 epicenterWorld,
        float worldSeamAngle,
        float ribbonZoom
    )
    {
        SpawnResurgeRibbon(windupWorld, flashEndWorld, epicenterWorld, worldSeamAngle, ribbonZoom);
        float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
        float settle = Ult3DProjection.EaseOutCubic(z);
        var posWorld = Vector2.Lerp(flashEndWorld, finalSettleWorld, settle);
        float posZ = MathHelper.Lerp(ScreenBreakFinisherTuning.ResurgeOvershootZ, 0f, settle);
        PlayerPos3D = WorldPosTo3DAtZ(posWorld, posZ);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear =
            MathHelper.Lerp(0.46f, ScreenBreakFinisherTuning.HoldLean, settle) * LockedFacingDir;
        PlayerBodyTilt = MathHelper.Lerp(0.12f, 0f, settle) * LockedFacingDir;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.90f, ScreenBreakFinisherTuning.HoldSquashStart, settle);
        PlayerStretchAmount = 0f;

        UltCoord3D followDir = Screen3D(
            ScreenBreakFinisherTuning.HoldBladeX * LockedFacingDir,
            ScreenBreakFinisherTuning.HoldBladeY,
            ScreenBreakFinisherTuning.HoldBladeZ
        );
        SetBladeFromDirection(
            PlayerPos3D
                + Screen3D(
                    ScreenBreakFinisherTuning.HoldHandX * LockedFacingDir,
                    ScreenBreakFinisherTuning.HoldHandY,
                    ScreenBreakFinisherTuning.HoldHandZ
                ),
            followDir.SafeNormalize(Screen3D(-1f, 0f, 0f)),
            BaseBladeLength3D,
            Screen3D(0f, 1f, ScreenBreakFinisherTuning.HoldBroadsideZ)
        );
        BladeGlowIntensity = MathHelper.Lerp(1.0f, ScreenBreakFinisherTuning.HoldGlowStart, settle);
    }
}
