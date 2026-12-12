using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class Ult3DRenderHandle
{
    private static void DrawFramingVignette(GraphicsDevice gd, Effect ultQuad, float intensity)
    {
        gd.BlendState = BlendState.AlphaBlend;
        gd.SamplerStates[0] = SamplerState.LinearClamp;
        ApplyUltQuadPass(
            ultQuad,
            "VignetteTech",
            Matrix.Identity,
            TextureAssets.MagicPixel.Value,
            Color.Black,
            silhouetteStrength: 0f
        );

        Color vigCol = new Color(18, 2, 7, 138) * MathHelper.Clamp(intensity, 0f, 1f);
        VertexPositionColorTexture[] verts =
        {
            new(new Vector3(-1f, 1f, 0f), vigCol, new Vector2(0f, 0f)),
            new(new Vector3(1f, 1f, 0f), vigCol, new Vector2(1f, 0f)),
            new(new Vector3(-1f, -1f, 0f), vigCol, new Vector2(0f, 1f)),
            new(new Vector3(1f, -1f, 0f), vigCol, new Vector2(1f, 1f)),
        };

        gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, 2);
    }

    private static void DrawWaterRipples(
        GraphicsDevice gd,
        Effect ultQuad,
        Matrix transformMatrix,
        SlashedDreamUltimate ult,
        Vector2 origin,
        int facing,
        Vector2 cameraDrift
    )
    {
        if (ult.WaterRipples.Count == 0)
            return;

        gd.BlendState = BlendState.Additive;
        gd.SamplerStates[0] = SamplerState.LinearClamp;
        ApplyUltQuadPass(
            ultQuad,
            "RippleTech",
            transformMatrix,
            TextureAssets.MagicPixel.Value,
            Color.White,
            silhouetteStrength: 0f
        );

        for (int r = 0; r < ult.WaterRipples.Count; r++)
        {
            UltWaterRipple3D ripple = ult.WaterRipples[r];
            DrawWaterRipple(gd, ripple, origin, facing, cameraDrift);
        }
    }

    private static void DrawWaterRipple(
        GraphicsDevice gd,
        UltWaterRipple3D ripple,
        Vector2 origin,
        int facing,
        Vector2 cameraDrift
    )
    {
        const int Segments = 32;

        float progress = MathHelper.Clamp(ripple.Age / (float)Math.Max(1, ripple.MaxAge), 0f, 1f);
        float ease = Ult3DProjection.EaseOutCubic(progress);
        float alpha = (1f - progress * progress) * ripple.Opacity;
        if (alpha <= 0.01f)
            return;

        float depthParallaxFactor =
            MathHelper.Clamp(-ripple.Center3D.Z / 420f, -0.35f, 0.35f) * 0.14f;
        Vector2 parallaxOrigin = origin + cameraDrift * depthParallaxFactor;

        float radius = MathHelper.Lerp(10f, ripple.MaxRadius, ease);
        float thickness = MathHelper.Lerp(5.5f, 1.4f, progress);

        // Outer crimson ring
        Color outerCol = new Color(238, 30, 68, 0) * (alpha * 0.65f);
        EmitProjectedWaterRing(
            gd,
            ripple.Center3D,
            parallaxOrigin,
            facing,
            radius,
            thickness * 1.6f,
            outerCol,
            Segments
        );

        // Crisp pale rose-white crest ring
        Color innerCol = new Color(255, 220, 232, 0) * (alpha * 0.85f);
        EmitProjectedWaterRing(
            gd,
            ripple.Center3D,
            parallaxOrigin,
            facing,
            radius * 0.96f,
            thickness * 0.65f,
            innerCol,
            Segments
        );

        if (ripple.DoubleRing && progress > 0.14f)
            DrawSecondaryWaterRing(
                gd,
                ripple,
                parallaxOrigin,
                facing,
                progress,
                thickness,
                Segments
            );
    }

    private static void DrawSecondaryWaterRing(
        GraphicsDevice gd,
        UltWaterRipple3D ripple,
        Vector2 parallaxOrigin,
        int facing,
        float progress,
        float thickness,
        int segments
    )
    {
        float subProg = MathHelper.Clamp((progress - 0.14f) / 0.86f, 0f, 1f);
        float subEase = Ult3DProjection.EaseOutCubic(subProg);
        float subRadius = MathHelper.Lerp(8f, ripple.MaxRadius * 0.72f, subEase);
        float subAlpha = (1f - subProg * subProg) * ripple.Opacity * 0.55f;
        Color subCol = new Color(220, 40, 85, 0) * subAlpha;
        EmitProjectedWaterRing(
            gd,
            ripple.Center3D,
            parallaxOrigin,
            facing,
            subRadius,
            thickness * 0.9f,
            subCol,
            segments
        );
    }

    private static void EmitProjectedWaterRing(
        GraphicsDevice gd,
        UltCoord3D center3D,
        Vector2 origin,
        int facing,
        float radius,
        float baseWidth,
        Color color,
        int segments
    )
    {
        if (radius <= 1f || color.R + color.G + color.B == 0)
            return;

        rippleVertsScratch.Clear();
        float halfW = Math.Max(0.8f, baseWidth * 0.5f);

        for (int i = 0; i <= segments; i++)
        {
            float u = i / (float)segments;
            float theta = MathHelper.TwoPi * u;
            float cos = MathF.Cos(theta);
            float sin = MathF.Sin(theta);

            // Flatten vertical radius slightly on the horizontal (F, Z) water plane so rings squash cleanly in perspective
            UltCoord3D outer3D = new(
                center3D.F + cos * radius,
                center3D.U,
                center3D.Z + sin * radius * 0.82f
            );
            UltCoord3D inner3D = new(
                center3D.F + cos * Math.Max(1f, radius - halfW * 2f),
                center3D.U,
                center3D.Z + sin * Math.Max(1f, radius - halfW * 2f) * 0.82f
            );

            Vector2 outer2D = Ult3DProjection.Project(outer3D, origin, facing, out float perspOut);
            Vector2 inner2D = Ult3DProjection.Project(inner3D, origin, facing, out _);

            // Ensure minimum visible pixel band even near perspective horizon
            Vector2 radial2D = outer2D - inner2D;
            float minBand = Math.Max(1.0f, baseWidth * perspOut * 0.5f);
            if (radial2D.LengthSquared() < minBand * minBand)
            {
                Vector2 center2D = Ult3DProjection.Project(center3D, origin, facing, out _);
                Vector2 outDir = outer2D - center2D;
                if (outDir.LengthSquared() > 1e-4f)
                {
                    outDir.Normalize();
                    outer2D = inner2D + outDir * minBand;
                }
            }

            rippleVertsScratch.Add(
                new VertexPositionColorTexture(new Vector3(outer2D, 0f), color, new Vector2(u, 0f))
            );
            rippleVertsScratch.Add(
                new VertexPositionColorTexture(new Vector3(inner2D, 0f), color, new Vector2(u, 1f))
            );
        }

        VertexPositionColorTexture[] verts = rippleVertsScratch.ToArray();
        gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, segments * 2);
    }

    private static void DrawAfterimages(
        SpriteBatch sb,
        SlashedDreamUltimate ult,
        Vector2 origin,
        int facing
    )
    {
        if (ult.Owner == null || ult.Afterimages.Count == 0)
            return;

        sortedAfterimagesScratch.Clear();
        sortedAfterimagesScratch.AddRange(ult.Afterimages);
        sortedAfterimagesScratch.Sort(static (a, b) => a.Pos3D.Z.CompareTo(b.Pos3D.Z));

        NihilityAfterimageRenderer.SyncAppearance(ult.Owner);

        bool batchBegan = false;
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
            batchBegan = true;

            for (int i = 0; i < sortedAfterimagesScratch.Count; i++)
                DrawAfterimage(ult, sortedAfterimagesScratch[i], origin, facing);

            sb.End();
            batchBegan = false;
        }
        catch
        {
            if (batchBegan)
            {
                try
                {
                    sb.End();
                }
                catch (Exception ex)
                    when (ex is InvalidOperationException or ObjectDisposedException)
                {
                    // Best-effort SpriteBatch cleanup before rethrowing the original render error.
                }
            }
            throw;
        }
    }

    private static void DrawAfterimage(
        SlashedDreamUltimate ult,
        UltAfterimage3D ghost,
        Vector2 origin,
        int facing
    )
    {
        if (ult.Owner == null)
            return;

        float life = 1f - MathHelper.Clamp(ghost.Age / (float)Math.Max(1, ghost.MaxAge), 0f, 1f);
        float alpha = life * life * ghost.InitialAlpha;
        if (alpha <= 0.01f)
            return;

        Vector2 projectedCenter = Ult3DProjection.Project(
            ghost.Pos3D,
            origin,
            facing,
            out float perspScale
        );
        float depthRatio = MathHelper.Clamp(
            (ghost.Pos3D.Z - Ult3DProjection.MinZ) / (Ult3DProjection.MaxZ - Ult3DProjection.MinZ),
            0f,
            1f
        );
        Color inkTint = ghost.StarkWhiteLead
            ? Color.Lerp(new Color(255, 80, 115), new Color(255, 220, 232), 0.55f)
            : Color.Lerp(new Color(145, 16, 42), new Color(238, 30, 62), depthRatio);

        NihilityAfterimageRenderer.RenderUltGhost(
            ult.Owner,
            projectedCenter,
            perspScale,
            ghost,
            inkTint,
            tintStrength: ghost.StarkWhiteLead ? 0.85f : 0.72f,
            alpha: Math.Min(1f, ghost.StarkWhiteLead ? alpha * 1.15f : alpha)
        );
    }
}
