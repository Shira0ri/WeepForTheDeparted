using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace WeepForTheDeparted.Common.Visuals.Ult3D;

internal static class Ult3DEnvironmentPass
{
    private static readonly List<UltAfterimage3D> sortedAfterimagesScratch = new();
    private static readonly VertexPositionColorTexture[] vignetteQuadScratch =
        new VertexPositionColorTexture[4];

    internal static void ClearScratch() => sortedAfterimagesScratch.Clear();

    internal static void DrawFramingVignette(GraphicsDevice gd, Effect ultQuad, float intensity)
    {
        Texture2D? magicPixel = TextureAssets.MagicPixel?.Value;
        if (magicPixel is not { IsDisposed: false })
            return;
        gd.BlendState = BlendState.AlphaBlend;
        gd.SamplerStates[0] = SamplerState.LinearClamp;
        if (
            !Ult3DRenderPrimitives.ApplyUltQuadPass(
                ultQuad,
                "VignetteTech",
                Matrix.Identity,
                magicPixel,
                Color.Black,
                silhouetteStrength: 0f
            )
        )
            return;

        Color vigCol =
            Color.FromNonPremultiplied(18, 2, 7, 138) * MathHelper.Clamp(intensity, 0f, 1f);
        vignetteQuadScratch[0] = new(new Vector3(-1f, 1f, 0f), vigCol, new Vector2(0f, 0f));
        vignetteQuadScratch[1] = new(new Vector3(1f, 1f, 0f), vigCol, new Vector2(1f, 0f));
        vignetteQuadScratch[2] = new(new Vector3(-1f, -1f, 0f), vigCol, new Vector2(0f, 1f));
        vignetteQuadScratch[3] = new(new Vector3(1f, -1f, 0f), vigCol, new Vector2(1f, 1f));

        gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, vignetteQuadScratch, 0, 2);
    }

    internal static void DrawAfterimages(
        SpriteBatch sb,
        Ult3DScene scene,
        Vector2 origin,
        int facing
    )
    {
        if (scene.Owner == null || scene.Afterimages.Count == 0)
            return;

        sortedAfterimagesScratch.Clear();
        sortedAfterimagesScratch.AddRange(scene.Afterimages);
        sortedAfterimagesScratch.Sort(static (a, b) => a.Pos3D.Z.CompareTo(b.Pos3D.Z));

        NihilityAfterimageRenderer.SyncAppearance(scene.Owner);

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
                DrawAfterimage(scene, sortedAfterimagesScratch[i], origin, facing);

            batchBegan = false;
            sb.End();
        }
        catch
        {
            if (batchBegan && !sb.IsDisposed)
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
        Ult3DScene scene,
        UltAfterimage3D ghost,
        Vector2 origin,
        int facing
    )
    {
        if (scene.Owner == null)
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
            scene.Owner,
            projectedCenter,
            perspScale,
            ghost,
            inkTint,
            tintStrength: ghost.StarkWhiteLead ? 0.85f : 0.72f,
            alpha: Math.Min(1f, ghost.StarkWhiteLead ? alpha * 1.15f : alpha)
        );
    }
}
