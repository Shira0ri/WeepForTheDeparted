using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal static class Ult3DSheathPass
{
    internal static void DrawSheathAndHilt3D(
        SpriteBatch sb,
        Ult3DScene scene,
        Vector2 origin,
        int facing,
        Texture2D? sheathTex,
        Texture2D? hiltTex,
        Texture2D? fallbackBladeTex
    )
    {
        if (scene.Owner == null)
            return;

        if (sheathTex is not { IsDisposed: false })
            return;

        Texture2D? resolvedHiltTex = hiltTex is { IsDisposed: false } ? hiltTex : fallbackBladeTex;
        if (resolvedHiltTex is not { IsDisposed: false })
            return;

        Vector2 playerWorld = Ult3DProjection.Project(
            scene.PlayerPos3D,
            origin,
            facing,
            out float perspScale
        );
        Vector2 drawOrigin = new(90f, 90f);
        int dir = scene.VisualDrawDirection >= 0 ? 1 : -1;
        bool inverted = scene.Owner.gravDir < 0f;
        SpriteEffects effects = dir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;
        if (inverted)
            effects |= SpriteEffects.FlipVertically;

        float baseAngle = MathHelper.ToRadians(205f);
        float sheathRot = (dir > 0 ? baseAngle : -baseAngle) * (inverted ? -1f : 1f);
        Vector2 slideDir = new(dir * 0.94f, -0.34f * scene.Owner.gravDir);
        Vector2 hipOffset = new Vector2(dir * -6f, 2f * scene.Owner.gravDir) * perspScale;
        Vector2 sheathWorldPos = playerWorld + hipOffset;
        Vector2 sheathScreenPos = sheathWorldPos - Main.screenPosition;

        float slideDist = scene.CurrentSheathSlideDist * perspScale;
        float slideProgress = MathHelper.Clamp(
            slideDist / (22f * Math.Max(0.25f, perspScale)),
            0f,
            1f
        );
        Vector2 hiltScreenPos = sheathScreenPos + slideDir * slideDist;

        float scale = 0.95f * perspScale;
        var bladeAura = Color.Lerp(
            new Color(255, 30, 45, 0),
            new Color(255, 230, 245, 0),
            slideProgress
        );

        DrawSheathLayers(
            sb,
            resolvedHiltTex,
            sheathTex,
            hiltScreenPos,
            sheathScreenPos,
            sheathRot,
            drawOrigin,
            scale,
            effects,
            slideProgress,
            bladeAura
        );
    }

    private static void DrawSheathLayers(
        SpriteBatch sb,
        Texture2D hiltTex,
        Texture2D sheathTex,
        Vector2 hiltScreenPos,
        Vector2 sheathScreenPos,
        float sheathRot,
        Vector2 drawOrigin,
        float scale,
        SpriteEffects effects,
        float slideProgress,
        Color bladeAura
    )
    {
        bool began = false;
        try
        {
            sb.Begin(
                WeepRenderScope.IsReflectionCapture
                    ? SpriteSortMode.Immediate
                    : SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                WeepRenderScope.WorldTransform
            );
            began = true;
            sb.Draw(
                hiltTex,
                hiltScreenPos,
                null,
                Color.White,
                sheathRot,
                drawOrigin,
                scale,
                effects,
                0f
            );
            if (slideProgress > 0.05f)
            {
                sb.Draw(
                    hiltTex,
                    hiltScreenPos,
                    null,
                    bladeAura * (0.85f * slideProgress),
                    sheathRot,
                    drawOrigin,
                    scale * 1.10f,
                    effects,
                    0f
                );
            }

            sb.Draw(
                sheathTex,
                sheathScreenPos,
                null,
                Color.White,
                sheathRot,
                drawOrigin,
                scale,
                effects,
                0f
            );
        }
        finally
        {
            if (began && !sb.IsDisposed)
                sb.End();
        }
    }
}
