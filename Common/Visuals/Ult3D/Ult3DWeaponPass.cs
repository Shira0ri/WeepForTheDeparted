using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal static class Ult3DWeaponPass
{
    private static readonly VertexPositionColorTexture[] bladeQuadScratch =
        new VertexPositionColorTexture[4];

    internal static void DrawBladeGhostsAndSword(
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        Ult3DScene scene,
        Vector2 origin,
        int facing,
        Texture2D? bladeTexture
    )
    {
        if (bladeTexture is not { IsDisposed: false })
            return;

        gd.SamplerStates[0] = SamplerState.LinearClamp;
        var bladeQuad = bladeQuadScratch;

        DrawBladeGhosts(
            gd,
            ultQuad,
            transformMatrix,
            scene,
            origin,
            facing,
            bladeQuad,
            bladeTexture
        );

        float midZ = scene.BladeMidZ;
        float farFactor = MathHelper.Clamp(-midZ / 340f, 0f, 1f);
        DrawBladeAura(
            gd,
            ultQuad,
            transformMatrix,
            scene,
            origin,
            facing,
            bladeQuad,
            farFactor,
            bladeTexture
        );

        // 3. Main perspective-warped 3D Odachi sprite
        gd.BlendState = BlendState.AlphaBlend;
        var mainTint = Color.Lerp(Color.White, new Color(165, 115, 145), farFactor * 0.45f);
        BuildBlade3DQuad(
            scene.Hilt3D,
            scene.Tip3D,
            scene.BladeBroadsideNormal3D,
            scene.VisualDrawDirection,
            origin,
            facing,
            mainTint,
            widthBoost: 1.0f,
            bladeQuad
        );

        if (
            Ult3DRenderPrimitives.ApplyUltQuadPass(
                ultQuad,
                "QuadLinearTech",
                transformMatrix,
                bladeTexture,
                Color.White,
                silhouetteStrength: 0f
            )
        )
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
    }

    private static void DrawBladeGhosts(
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        Ult3DScene scene,
        Vector2 origin,
        int facing,
        VertexPositionColorTexture[] bladeQuad,
        Texture2D bladeTexture
    )
    {
        // 1. Trailing blade motion ghosts
        for (int i = 0; i < scene.BladeGhosts.Count; i++)
        {
            UltBladeGhost3D bg = scene.BladeGhosts[i];
            float life = 1f - MathHelper.Clamp(bg.Age / (float)Math.Max(1, bg.MaxAge), 0f, 1f);
            float alpha = life * life * bg.Opacity;
            if (alpha <= 0.01f)
                continue;

            gd.BlendState = ChrysosRenderState.PremultipliedAdditive;
            BuildBlade3DQuad(
                bg.Hilt3D,
                bg.Tip3D,
                bg.BroadsideNormal3D,
                bg.DrawDirection,
                origin,
                facing,
                new Color(255, 32, 62, 0) * alpha,
                widthBoost: 1.18f,
                bladeQuad
            );

            if (
                Ult3DRenderPrimitives.ApplyUltQuadPass(
                    ultQuad,
                    "QuadLinearTech",
                    transformMatrix,
                    bladeTexture,
                    Color.White,
                    silhouetteStrength: 0f
                )
            )
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
        }
    }

    private static void DrawBladeAura(
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        Ult3DScene scene,
        Vector2 origin,
        int facing,
        VertexPositionColorTexture[] bladeQuad,
        float farFactor,
        Texture2D bladeTexture
    )
    {
        // 2. Crimson/White blade aura glow pass
        float auraAlpha = scene.BladeGlowIntensity * (1f - farFactor * 0.35f);
        if (auraAlpha > 0.02f)
        {
            gd.BlendState = ChrysosRenderState.PremultipliedAdditive;
            Color auraCol =
                Color.Lerp(
                    new Color(255, 28, 56, 0),
                    new Color(255, 225, 235, 0),
                    MathHelper.Clamp(auraAlpha - 0.5f, 0f, 0.8f)
                ) * auraAlpha;
            BuildBlade3DQuad(
                scene.Hilt3D,
                scene.Tip3D,
                scene.BladeBroadsideNormal3D,
                scene.VisualDrawDirection,
                origin,
                facing,
                auraCol,
                widthBoost: 1.24f,
                bladeQuad
            );

            if (
                Ult3DRenderPrimitives.ApplyUltQuadPass(
                    ultQuad,
                    "QuadLinearTech",
                    transformMatrix,
                    bladeTexture,
                    Color.White,
                    silhouetteStrength: 0f
                )
            )
                gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
        }
    }

    /// <summary>
    /// Projects NaughtUltBlade.png (180x180, grip at (27,155), tip at (172,8)) into a 3D perspective quad
    /// so the blade naturally swells when whipping toward +Z and foreshortens/tapers into -Z.
    /// </summary>
    private static void BuildBlade3DQuad(
        UltCoord3D hilt3D,
        UltCoord3D tip3D,
        UltCoord3D broadsideNormal3D,
        int drawDirection,
        Vector2 origin,
        int facing,
        Color vertexColor,
        float widthBoost,
        VertexPositionColorTexture[] verts
    )
    {
        // NaughtUltBlade.png (180x180): grip=(27,155), tip=(172,8)
        const float texSize = 180f;
        Vector2 tGrip = new(27f, 155f);
        Vector2 tTip = new(172f, 8f);
        Vector2 dTex = tTip - tGrip; // (145, -147)
        float dTexLen = dTex.Length(); // ~206.48px
        Vector2 dTexNorm = dTex / dTexLen;
        Vector2 nTex = new(-dTexNorm.Y, dTexNorm.X); // perpendicular in texture pixel space

        UltCoord3D orthoSide3D = ComputeBladeSide(hilt3D, tip3D, broadsideNormal3D, drawDirection);

        float spriteScaleRatio = (tip3D - hilt3D).Length() / dTexLen;
        float sideFlip = drawDirection < 0 ? -1f : 1f;
        Vector2 hilt2D = Ult3DProjection.Project(hilt3D, origin, facing, out float hiltPersp);
        Vector2 tip2D = Ult3DProjection.Project(tip3D, origin, facing, out _);
        Vector2 axis2D = tip2D - hilt2D;
        bool hasAxis = axis2D.LengthSquared() > 4f;
        Vector2 perp2D = hasAxis
            ? Vector2.Normalize(new Vector2(-axis2D.Y, axis2D.X))
            : Vector2.Zero;

        // Map the 4 texture corners (0,0), (180,0), (0,180), (180,180)
        for (int k = 0; k < 4; k++)
        {
            float px = (k % 2 == 0) ? 0f : texSize;
            float py = (k < 2) ? 0f : texSize;

            Vector2 relTex = new Vector2(px, py) - tGrip;
            float alongFrac = Vector2.Dot(relTex, dTexNorm) / dTexLen;
            float acrossPx = -Vector2.Dot(relTex, nTex) * sideFlip * spriteScaleRatio * widthBoost;

            UltCoord3D corner3D =
                UltCoord3D.Lerp(hilt3D, tip3D, alongFrac) + orthoSide3D * acrossPx;
            Vector2 corner2D = Ult3DProjection.Project(corner3D, origin, facing, out _);

            // Ensure blade never collapses to 0px thickness on pure Z edge-on frames
            if (hasAxis)
            {
                var spinePoint = Vector2.Lerp(hilt2D, tip2D, alongFrac);
                float signedOffset = Vector2.Dot(corner2D - spinePoint, perp2D);
                float minHalfPx = Math.Abs(acrossPx) * hiltPersp * 0.22f;
                if (Math.Abs(signedOffset) < minHalfPx)
                {
                    float sign = signedOffset >= 0f ? 1f : -1f;
                    if (Math.Abs(signedOffset) < 0.01f)
                        sign = (Vector2.Dot(relTex, nTex) * sideFlip) >= 0f ? 1f : -1f;
                    corner2D = spinePoint + perp2D * (sign * minHalfPx);
                }
            }

            verts[k] = new VertexPositionColorTexture(
                new Vector3(corner2D, 0f),
                vertexColor,
                new Vector2(px / texSize, py / texSize)
            );
        }
    }

    private static UltCoord3D ComputeBladeSide(
        UltCoord3D hilt3D,
        UltCoord3D tip3D,
        UltCoord3D broadsideNormal3D,
        int drawDirection
    )
    {
        // Normalize broadside normal perpendicular to blade axis in 3D
        UltCoord3D bladeDir3D = (tip3D - hilt3D).SafeNormalize(
            new UltCoord3D(drawDirection, 0.2f, 0f)
        );
        UltCoord3D orthoSide3D =
            broadsideNormal3D
            - bladeDir3D
                * (
                    broadsideNormal3D.F * bladeDir3D.F
                    + broadsideNormal3D.U * bladeDir3D.U
                    + broadsideNormal3D.Z * bladeDir3D.Z
                );
        return orthoSide3D.SafeNormalize(new UltCoord3D(0f, 1f, 0f));
    }
}
