using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    private void EvaluateRainblade3(UltCoord3D prevPos)
    {
        // Chains directly from Upper-Left (+U, -Z) end-pose of Rainblade 2 with ZERO preemptive slash!
        UltCoord3D coilHighPos = Screen3D(-20f, 144f, -296f);
        UltCoord3D crashLowPos = Screen3D(42f, -78f, 178f);
        UltCoord3D zanshinLowPos = Screen3D(44f, -82f, 174f);

        if (swingTimer < coilEndTick)
        {
            EvaluateRainblade3Coil(coilHighPos);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateRainblade3Dash(prevPos, coilHighPos, crashLowPos);
        }
        else
        {
            EvaluateRainblade3Zanshin(crashLowPos, zanshinLowPos);
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }

    private void EvaluateStygianResurge(UltCoord3D prevPos)
    {
        UltCoord3D windupPoisedPos = Screen3D(36f, -10f, 166f);
        UltCoord3D flashEndLeftPos = Screen3D(-34f, 12f, -328f);
        UltCoord3D finalSettleLeftPos = Screen3D(-36f, 12f, -330f);

        if (swingTimer < coilEndTick)
        {
            EvaluateResurgeWindup(windupPoisedPos);
        }
        else if (swingTimer <= blurEndTick)
        {
            EvaluateResurgeDash(prevPos, windupPoisedPos, flashEndLeftPos);
        }
        else
        {
            EvaluateResurgeZanshin(windupPoisedPos, flashEndLeftPos, finalSettleLeftPos);
        }

        PlayerVel3D = PlayerPos3D - prevPos;
    }
}
