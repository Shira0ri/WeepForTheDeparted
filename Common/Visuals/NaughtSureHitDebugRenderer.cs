using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtSureHitDebugRenderer
{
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
        bool alreadyHit,
        bool accepted,
        bool isRailExecution
    )
    {
        if (alreadyHit)
            return NaughtSureHitDebugTuning.HitTarget;

        if (!accepted)
            return NaughtSureHitDebugTuning.RejectedTarget;

        return isRailExecution
            ? NaughtSureHitDebugTuning.PrecisionTarget
            : NaughtSureHitDebugTuning.DomainTarget;
    }

    internal static void DrawSureHitDebugTarget(
        SpriteBatch spriteBatch,
        Rectangle hitbox,
        bool alreadyHit,
        bool accepted,
        bool isRailExecution
    ) =>
        DrawNpcHitbox(
            spriteBatch,
            hitbox,
            ResolveSureHitDebugColor(alreadyHit, accepted, isRailExecution)
        );

    internal static void DrawSureHitDebugRail(
        SpriteBatch spriteBatch,
        Vector2 origin,
        float aim,
        bool inDomain,
        bool checking
    )
    {
        Vector2 aimDir = aim.ToRotationVector2();
        Vector2 normal = new(-aimDir.Y, aimDir.X);
        float range = inDomain ? WeepBalance.SureHitDomainRangePx : WeepBalance.SureHitRangePx;
        float halfWidth = WeepBalance.SureHitRailHalfWidthPx;
        Color railColor = checking
            ? NaughtSureHitDebugTuning.RailActive
            : NaughtSureHitDebugTuning.RailDim;
        if (!checking)
            railColor *= NaughtSureHitDebugTuning.DimAlpha;

        Vector2 start = origin - Main.screenPosition;
        Vector2 end = origin + aimDir * range - Main.screenPosition;
        Vector2 startTop = origin + normal * halfWidth - Main.screenPosition;
        Vector2 startBottom = origin - normal * halfWidth - Main.screenPosition;
        Vector2 endTop = origin + aimDir * range + normal * halfWidth - Main.screenPosition;
        Vector2 endBottom = origin + aimDir * range - normal * halfWidth - Main.screenPosition;
        float width = checking
            ? NaughtSureHitDebugTuning.ActiveLineWidth
            : NaughtSureHitDebugTuning.RailLineWidth;

        Weep2DPrimitives.DrawLine(spriteBatch, startTop, endTop, railColor, width);
        Weep2DPrimitives.DrawLine(spriteBatch, startBottom, endBottom, railColor, width);
        Weep2DPrimitives.DrawLine(spriteBatch, startTop, startBottom, railColor, width);
        Weep2DPrimitives.DrawLine(spriteBatch, endTop, endBottom, railColor, width);
        Weep2DPrimitives.DrawLine(spriteBatch, start, end, railColor, width);
        Weep2DPrimitives.DrawCircle(
            spriteBatch,
            start,
            WeepBalance.SureHitPointBlankGracePx,
            NaughtSureHitDebugTuning.PointBlank,
            NaughtSureHitDebugTuning.PointBlankLineWidth,
            NaughtSureHitDebugTuning.CircleSegments
        );
    }

    internal static void DrawNpcHitbox(SpriteBatch spriteBatch, Rectangle hitbox, Color color)
    {
        Vector2 topLeft = new Vector2(hitbox.Left, hitbox.Top) - Main.screenPosition;
        Vector2 topRight = new Vector2(hitbox.Right, hitbox.Top) - Main.screenPosition;
        Vector2 bottomLeft = new Vector2(hitbox.Left, hitbox.Bottom) - Main.screenPosition;
        Vector2 bottomRight = new Vector2(hitbox.Right, hitbox.Bottom) - Main.screenPosition;

        Weep2DPrimitives.DrawLine(
            spriteBatch,
            topLeft,
            topRight,
            color,
            NaughtSureHitDebugTuning.HitboxLineWidth
        );
        Weep2DPrimitives.DrawLine(
            spriteBatch,
            topRight,
            bottomRight,
            color,
            NaughtSureHitDebugTuning.HitboxLineWidth
        );
        Weep2DPrimitives.DrawLine(
            spriteBatch,
            bottomRight,
            bottomLeft,
            color,
            NaughtSureHitDebugTuning.HitboxLineWidth
        );
        Weep2DPrimitives.DrawLine(
            spriteBatch,
            bottomLeft,
            topLeft,
            color,
            NaughtSureHitDebugTuning.HitboxLineWidth
        );
    }
}
