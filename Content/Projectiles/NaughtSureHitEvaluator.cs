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

    internal static bool IsSureHitDebugChecking(float lastCheckAge, float currentAge) =>
        MathF.Abs(lastCheckAge - currentAge) <= NaughtSureHitDebugTuning.CheckAgeTolerance;

    internal static Rectangle ComputeDebugViewport()
    {
        float zoomX = Math.Max(0.25f, MathF.Abs(Main.GameViewMatrix.Zoom.X));
        float zoomY = Math.Max(0.25f, MathF.Abs(Main.GameViewMatrix.Zoom.Y));
        float viewW = Main.screenWidth / zoomX;
        float viewH = Main.screenHeight / zoomY;
        return new Rectangle(
            (int)(Main.screenPosition.X + (Main.screenWidth - viewW) * 0.5f),
            (int)(Main.screenPosition.Y + (Main.screenHeight - viewH) * 0.5f),
            (int)viewW,
            (int)viewH
        );
    }

    internal static bool IsNearbyAndVisible(
        NPC npc,
        Vector2 ownerCenter,
        float maxRangeSq,
        Rectangle viewport
    )
    {
        Vector2 nearestPoint = npc.Hitbox.ClosestPointInRect(ownerCenter);
        if (Vector2.DistanceSquared(nearestPoint, ownerCenter) > maxRangeSq)
            return false;

        return viewport.Intersects(npc.Hitbox);
    }

    internal static Color ResolveSureHitDebugColor(
        Vector2 ownerCenter,
        NPC npc,
        bool alreadyHit,
        int beat,
        float aim,
        bool inDomain
    )
    {
        if (alreadyHit)
            return NaughtSureHitDebugTuning.HitTarget;

        bool accepted = IsSureHitTarget(
            ownerCenter,
            npc,
            alreadyHit: false,
            beat,
            inDomain,
            aim.ToRotationVector2(),
            out _,
            out bool isRailExecution
        );
        if (!accepted)
            return NaughtSureHitDebugTuning.RejectedTarget;

        return isRailExecution
            ? NaughtSureHitDebugTuning.PrecisionTarget
            : NaughtSureHitDebugTuning.DomainTarget;
    }
}
