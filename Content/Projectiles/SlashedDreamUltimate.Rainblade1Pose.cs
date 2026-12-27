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
    private void EvaluateRainblade1(UltCoord3D prevPos)
    {
        float preFwd = ResolvePreemptiveForwardOffset(58f);
        UltCoord3D preEndPos = new(preFwd, -6f, -215f);
        UltCoord3D coilPos = new(preFwd * 0.72f, -12f, -230f);
        UltCoord3D realApexPos = Screen3D(40f, 2f, 166f);
        UltCoord3D zanshinEndPos = Screen3D(44f, -6f, 160f);

        if (swingTimer <= prePhaseEndTick)
        {
            EvaluateRainblade1Preemptive(prevPos, preFwd, preEndPos);
        }
        else if (swingTimer < coilEndTick)
        {
            EvaluateRainblade1Coil(preEndPos, coilPos);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateRainblade1Dash(prevPos, coilPos, realApexPos);
        }
        else
        {
            EvaluateRainblade1Zanshin(realApexPos, zanshinEndPos);
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }

    private void EvaluateRainblade1Preemptive(
        UltCoord3D prevPos,
        float preFwd,
        UltCoord3D preEndPos
    )
    {
        if (Owner == null)
            return;

        // Sub-phase 1: Committed Forward-into-Background (+F, -Z) preemptive lunge across the enemy plane
        float p = swingTimer / (float)Math.Max(1, prePhaseEndTick);
        int preDashStart = Math.Max(1, prePhaseEndTick / 4);
        int preDashEnd = Math.Max(preDashStart + 1, (int)MathF.Round(prePhaseEndTick * 0.62f));

        if (!preRippleSpawned)
        {
            preRippleSpawned = true;
            if (Main.netMode == NetmodeID.SinglePlayer)
                SoundEngine.PlaySound(
                    WeepSound.KatanaA with
                    {
                        Volume = 0.62f,
                        Pitch = 0.25f,
                    },
                    Owner.Center
                );
            else if (Main.netMode == NetmodeID.Server)
                Cue(WeepCueId.UltKatanaVariant, 0);
            SpawnWaterRipple(
                new UltCoord3D(stageStartPos3D.F, WaterPlaneU, stageStartPos3D.Z),
                95f,
                24,
                0.55f,
                doubleRing: false
            );
        }

        if (swingTimer < preDashStart)
        {
            EvaluateRainblade1PreDraw(preDashStart);
        }
        else if (swingTimer <= preDashEnd)
        {
            EvaluateRainblade1PreDash(prevPos, preFwd, preEndPos, preDashStart, preDashEnd);
        }
        else
        {
            PlayerPos3D = preEndPos;
            VisualDrawDirection = LockedFacingDir;
            PlayerLeanShear = 0.26f * LockedFacingDir;
            PlayerSquashY = 0.88f;
            PlayerStretchAmount = 0f;
            SetBladeFromDirection(
                PlayerPos3D + new UltCoord3D(6f, -4f, -6f),
                new UltCoord3D(-0.35f, -0.12f, -0.92f),
                BaseBladeLength3D,
                new UltCoord3D(0f, 1f, 0f)
            );
        }

        BladeGlowIntensity = 0.42f;
        PlayerWidthScale = 1f;
        PlayerBodyTilt = 0.06f * LockedFacingDir * p;
    }
}
