using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EvaluateRainblade2(UltCoord3D prevPos)
    {
        float preFwd = ResolvePreemptiveForwardOffset(56f);
        UltCoord3D preLowPos = new(preFwd, -68f, 172f);
        UltCoord3D coilLowPos = Screen3D(38f, -76f, 174f);
        UltCoord3D skyApexPos = Screen3D(-22f, 136f, -295f);
        UltCoord3D skyZanshinPos = Screen3D(-24f, 138f, -298f);

        if (swingTimer <= prePhaseEndTick)
        {
            EvaluateRainblade2Preemptive(prevPos, preFwd, preLowPos);
        }
        else if (swingTimer < coilEndTick)
        {
            EvaluateRainblade2Coil(preLowPos, coilLowPos);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateRainblade2Dash(prevPos, coilLowPos, skyApexPos);
        }
        else
        {
            EvaluateRainblade2Zanshin(coilLowPos, skyApexPos, skyZanshinPos);
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }

    private void EvaluateRainblade2Preemptive(
        UltCoord3D prevPos,
        float preFwd,
        UltCoord3D preLowPos
    )
    {
        // Sub-phase 1: Committed Forward-Low-to-Screen (+F, -U, +Z) preemptive draw-slash across enemy plane
        float p = swingTimer / (float)Math.Max(1, prePhaseEndTick);
        float dropEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(p * 1.45f, 0f, 1f));

        BeginRainblade2Preemptive();

        PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, preLowPos, dropEase);
        VisualDrawDirection = LockedFacingDir;
        PlayerLeanShear = MathHelper.Lerp(stageStartLean, 0.36f * LockedFacingDir, dropEase);
        PlayerBodyTilt = 0.06f * LockedFacingDir * dropEase;
        PlayerWidthScale = 1f;
        PlayerSquashY = MathHelper.Lerp(0.92f, 0.80f, dropEase);

        if (p < 0.72f)
        {
            ApplyDashStretch(
                prevPos,
                PlayerPos3D,
                0.92f * MathF.Sin(MathHelper.Clamp(p / 0.72f, 0f, 1f) * MathHelper.Pi)
            );
            if (swingTimer % 2 == 1)
                EmitDashEchoes(
                    prevPos,
                    PlayerPos3D,
                    count: 1,
                    starkLead: false,
                    initialAlpha: 0.42f
                );
            EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 2);
        }
        else
        {
            PlayerStretchAmount = 0f;
        }

        SpawnRainblade2PreemptiveRibbon(preFwd);

        float whipT = MathHelper.Clamp(p * 1.35f, 0f, 1f);
        UltCoord3D lowDir = UltCoord3D
            .Lerp(
                new UltCoord3D(0.55f, 0.34f, -0.15f),
                new UltCoord3D(0.84f, -0.38f, 0.38f),
                Ult3DProjection.EaseOutCubic(whipT)
            )
            .SafeNormalize(new UltCoord3D(0.84f, -0.38f, 0.38f));
        SetBladeFromDirection(
            PlayerPos3D + new UltCoord3D(6f, -6f, 10f),
            lowDir,
            BaseBladeLength3D * 1.02f,
            new UltCoord3D(0f, 0.9f, 0.4f)
        );
        BladeGlowIntensity = 0.48f;
    }
}
