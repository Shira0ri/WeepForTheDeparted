using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles;

internal static class NaughtSureHitEvaluator
{
    private const float SureHitRangeSq = WeepBalance.SureHitRangePx * WeepBalance.SureHitRangePx;
    private const float SureHitDomainRangeSq =
        WeepBalance.SureHitDomainRangePx * WeepBalance.SureHitDomainRangePx;
    private const float SureHitPointBlankGraceSq =
        WeepBalance.SureHitPointBlankGracePx * WeepBalance.SureHitPointBlankGracePx;

    internal static bool IsSureHitCandidate(NPC npc)
    {
        bool isDummy = npc.type == NPCID.TargetDummy;
        return npc.active
            && !npc.friendly
            && !npc.dontTakeDamage
            && npc.lifeMax > 5
            && (!npc.immortal || isDummy);
    }

    internal static bool IsSureHitTarget(
        Vector2 ownerCenter,
        NPC npc,
        bool alreadyHit,
        int beat,
        bool inDomain,
        Vector2 aimDir,
        out float distSq,
        out bool isRailExecution
    )
    {
        distSq = float.MaxValue;
        isRailExecution = false;
        if (!IsSureHitCandidate(npc) || alreadyHit)
            return false;

        float maxRangeSq = inDomain ? SureHitDomainRangeSq : SureHitRangeSq;
        Vector2 targetPoint = npc.Hitbox.ClosestPointInRect(ownerCenter);
        Vector2 delta = targetPoint - ownerCenter;
        distSq = delta.LengthSquared();
        if (distSq > maxRangeSq)
            return false;

        if (inDomain)
        {
            if (beat == 3)
            {
                isRailExecution =
                    distSq <= SureHitPointBlankGraceSq
                    || Beat3HitGeometry.IsTargetInPrecisionRail(
                        ownerCenter,
                        aimDir,
                        npc.Hitbox,
                        WeepBalance.SureHitRailHalfWidthPx,
                        WeepBalance.SureHitDomainRangePx
                    );
            }

            return true;
        }

        if (!Collision.CanHitLine(ownerCenter, 1, 1, targetPoint, 1, 1))
            return false;

        isRailExecution = true;
        return distSq <= SureHitPointBlankGraceSq
            || Beat3HitGeometry.IsTargetInPrecisionRail(
                ownerCenter,
                aimDir,
                npc.Hitbox,
                WeepBalance.SureHitRailHalfWidthPx,
                WeepBalance.SureHitRangePx
            );
    }

    internal static void ComputeMiniCutParams(
        int beat,
        float aim,
        float speedMult,
        int targetIndex,
        bool isRailExecution,
        out float cutAngle,
        out int miniCutDuration
    )
    {
        float beatTicks = (beat == 3 ? 20f : 14f) / MathF.Max(0.1f, speedMult);
        if (isRailExecution)
            beatTicks *= 1.25f;
        miniCutDuration = Math.Clamp(
            (int)(beatTicks * 2.6f),
            WeepBalance.SureHitMiniCutMinTicks,
            WeepBalance.SureHitMiniCutMaxTicks
        );
        float diagonalSign = ((beat + targetIndex) & 1) == 0 ? 1f : -1f;
        float fanOffset = ((targetIndex / 2) % 3 - 1) * 0.14f;
        cutAngle = isRailExecution ? aim : aim + diagonalSign * 0.62f + fanOffset;
    }
}
