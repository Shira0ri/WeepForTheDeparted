using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void UpdateIdleZanshinStance(UltCoord3D prevPos)
    {
        readyStanceTicks++;
        float breathe = MathF.Sin(readyStanceTicks * 0.08f);

        if (SlashStage == 0)
        {
            // Low, poised Zanshin ready stance right after unsheathing
            float settle = Ult3DProjection.EaseOutCubic(
                MathHelper.Clamp(readyStanceTicks / 12f, 0f, 1f)
            );
            PlayerPos3D = new UltCoord3D(4f * settle, -5f * settle + breathe * 1.1f, 0f);
            VisualDrawDirection = LockedFacingDir;
            PlayerLeanShear = 0.24f * settle * LockedFacingDir;
            PlayerBodyTilt = 0f;
            PlayerWidthScale = 1f;
            PlayerSquashY = MathHelper.Lerp(0.97f, 0.90f, settle);
            PlayerStretchAmount = 0f;
            BladeGlowIntensity = 0.32f + 0.10f * breathe;

            // Blade trailed low and back into -Z behind wielder
            UltCoord3D handOffset = Screen3D(-4f * VisualDrawDirection, -4f, -4f);
            UltCoord3D bladeDir = Screen3D(-0.82f * VisualDrawDirection, -0.44f, -0.36f)
                .SafeNormalize(Screen3D(-1f, -0.4f, -0.3f));
            SetBladeFromDirection(
                PlayerPos3D + handOffset,
                bladeDir,
                BaseBladeLength3D,
                Screen3D(0f, 1f, 0.25f)
            );

            EmitReadyStanceAccents();
        }
        else
        {
            // Hold settled Zanshin posture from whichever slash just ended
            PlayerVel3D = PlayerPos3D - prevPos;
            PlayerStretchAmount = 0f;
            BladeGlowIntensity = 0.36f + 0.08f * breathe;

            if (!Main.dedServ && readyStanceTicks % 7 == 0)
            {
                Vector2 tipWorld = Ult3DProjection.Project(
                    Tip3D,
                    SafeFrameOrigin,
                    LockedFacingDir,
                    out _
                );
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    Projectile.owner,
                    tipWorld,
                    new Vector2(0f, -0.7f),
                    new Color(255, 50, 85),
                    0.50f
                );
            }
        }
    }

    private void EmitReadyStanceAccents()
    {
        if (readyStanceTicks % 24 == 10)
        {
            SpawnWaterRipple(
                new UltCoord3D(PlayerPos3D.F, WaterPlaneU, PlayerPos3D.Z),
                88f,
                34,
                0.45f,
                doubleRing: false
            );
        }

        if (!Main.dedServ && readyStanceTicks % 5 == 0)
        {
            Vector2 tipWorld = Ult3DProjection.Project(
                Tip3D,
                SafeFrameOrigin,
                LockedFacingDir,
                out _
            );
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Projectile.owner,
                tipWorld,
                new Vector2(-VisualDrawDirection * 0.8f, -0.6f),
                new Color(245, 35, 70),
                0.55f
            );
        }
    }
}
