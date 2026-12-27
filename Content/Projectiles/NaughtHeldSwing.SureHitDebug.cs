using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    internal void DrawSureHitDebug(SpriteBatch spriteBatch)
    {
        if (
            Main.dedServ
            || Owner is not { active: true, dead: false } owner
            || owner.whoAmI != Main.myPlayer
            || !WeepClientConfig.Instance.ShowSureHitDebug
        )
            return;

        for (int i = 0; i < ActiveSlashes.Count; i++)
        {
            ActiveSlash slash = ActiveSlashes[i];
            if (slash.Beat != 3)
                continue;

            float localTick = ComboAge - slash.BirthAge;
            if (localTick < 0f || localTick >= slash.Def.Life)
                continue;

            bool inDomain =
                slash.DomainRed
                || owner.GetModPlayer<NaughtPlayer>().IsTargetInAnyDomainForE4(owner.MountedCenter);
            bool checking = IsSureHitDebugChecking(slash, ComboAge);
            DrawSureHitRail(spriteBatch, owner, slash, inDomain, checking);
            DrawSureHitTargets(spriteBatch, owner, slash, inDomain);
        }
    }

    private static bool IsSureHitDebugChecking(ActiveSlash slash, float currentAge) =>
        MathF.Abs(slash.LastSureHitCheckAge - currentAge)
        <= NaughtSureHitDebugTuning.CheckAgeTolerance;

    private static void DrawSureHitRail(
        SpriteBatch spriteBatch,
        Player owner,
        ActiveSlash slash,
        bool inDomain,
        bool checking
    )
    {
        Vector2 origin = owner.Center;
        Vector2 aimDir = slash.Aim.ToRotationVector2();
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

    private static void DrawSureHitTargets(
        SpriteBatch spriteBatch,
        Player owner,
        ActiveSlash slash,
        bool inDomain
    )
    {
        float maxRange = inDomain ? WeepBalance.SureHitDomainRangePx : WeepBalance.SureHitRangePx;
        float maxRangeSq = maxRange * maxRange;
        float zoomX = Math.Max(0.25f, MathF.Abs(Main.GameViewMatrix.Zoom.X));
        float zoomY = Math.Max(0.25f, MathF.Abs(Main.GameViewMatrix.Zoom.Y));
        float viewW = Main.screenWidth / zoomX;
        float viewH = Main.screenHeight / zoomY;
        Rectangle viewport = new(
            (int)(Main.screenPosition.X + (Main.screenWidth - viewW) * 0.5f),
            (int)(Main.screenPosition.Y + (Main.screenHeight - viewH) * 0.5f),
            (int)viewW,
            (int)viewH
        );

        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (!IsSureHitCandidate(npc) || !IsNearbyAndVisible(npc, owner, maxRangeSq, viewport))
                continue;

            Color color = ResolveSureHitDebugColor(owner, npc, slash, inDomain);
            DrawNpcHitbox(spriteBatch, npc.Hitbox, color);
        }
    }

    private static bool IsNearbyAndVisible(
        NPC npc,
        Player owner,
        float maxRangeSq,
        Rectangle viewport
    )
    {
        Vector2 nearestPoint = npc.Hitbox.ClosestPointInRect(owner.Center);
        if (Vector2.DistanceSquared(nearestPoint, owner.Center) > maxRangeSq)
            return false;

        return viewport.Intersects(npc.Hitbox);
    }

    private static Color ResolveSureHitDebugColor(
        Player owner,
        NPC npc,
        ActiveSlash slash,
        bool inDomain
    )
    {
        if (slash.SureHitTargets.Contains(npc.whoAmI))
            return NaughtSureHitDebugTuning.HitTarget;

        bool accepted = IsSureHitTarget(
            owner,
            npc,
            slash,
            inDomain,
            slash.Aim.ToRotationVector2(),
            out _,
            out bool isRailExecution
        );
        if (!accepted)
            return NaughtSureHitDebugTuning.RejectedTarget;

        return isRailExecution
            ? NaughtSureHitDebugTuning.PrecisionTarget
            : NaughtSureHitDebugTuning.DomainTarget;
    }

    private static void DrawNpcHitbox(SpriteBatch spriteBatch, Rectangle hitbox, Color color)
    {
        Vector2 topLeft = new(hitbox.Left, hitbox.Top);
        Vector2 topRight = new(hitbox.Right, hitbox.Top);
        Vector2 bottomLeft = new(hitbox.Left, hitbox.Bottom);
        Vector2 bottomRight = new(hitbox.Right, hitbox.Bottom);
        topLeft -= Main.screenPosition;
        topRight -= Main.screenPosition;
        bottomLeft -= Main.screenPosition;
        bottomRight -= Main.screenPosition;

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
