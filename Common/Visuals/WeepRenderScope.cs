using System;
using System.Diagnostics.CodeAnalysis;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class WeepRenderScope
{
    private static readonly VertexPositionColorTexture[] QuadScratch =
        new VertexPositionColorTexture[4];

    public static bool TryGetLoaded<T>(Asset<T>? asset, [NotNullWhen(true)] out T? value)
        where T : GraphicsResource
    {
        if (asset is { IsLoaded: true } && asset.Value is { IsDisposed: false } loaded)
        {
            value = loaded;
            return true;
        }

        value = null;
        return false;
    }

    public static Matrix BuildWorldViewProjection(GraphicsDevice gd, float zRange = 4000f) =>
        Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0f)
        * (
            IsReflectionCapture
                ? Main.GameViewMatrix.TransformationMatrix
                    * Matrix.CreateOrthographicOffCenter(
                        0f,
                        Main.screenWidth,
                        Main.screenHeight,
                        0f,
                        -zRange,
                        zRange
                    )
                : ChrysosRenderState.BuildWorldProjection(gd, zRange)
        );

    public static void DrawQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 topLeft,
        Vector2 topRight,
        Vector2 bottomLeft,
        Vector2 bottomRight,
        Color? color = null
    )
    {
        Color c = color ?? Color.White;
        QuadScratch[0] = new VertexPositionColorTexture(
            new Vector3(topLeft, 0f),
            c,
            new Vector2(0f, 0f)
        );
        QuadScratch[1] = new VertexPositionColorTexture(
            new Vector3(topRight, 0f),
            c,
            new Vector2(1f, 0f)
        );
        QuadScratch[2] = new VertexPositionColorTexture(
            new Vector3(bottomLeft, 0f),
            c,
            new Vector2(0f, 1f)
        );
        QuadScratch[3] = new VertexPositionColorTexture(
            new Vector3(bottomRight, 0f),
            c,
            new Vector2(1f, 1f)
        );

        foreach (EffectPass pass in fx.CurrentTechnique.Passes)
        {
            pass.Apply();
            gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, QuadScratch, 0, 2);
        }
    }

    public static void DrawCenteredQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 center,
        float halfWidth,
        float halfHeight,
        float rotation = 0f,
        Color? color = null
    )
    {
        if (rotation == 0f)
        {
            DrawQuad(
                gd,
                fx,
                new Vector2(center.X - halfWidth, center.Y - halfHeight),
                new Vector2(center.X + halfWidth, center.Y - halfHeight),
                new Vector2(center.X - halfWidth, center.Y + halfHeight),
                new Vector2(center.X + halfWidth, center.Y + halfHeight),
                color
            );
            return;
        }

        float cosR = MathF.Cos(rotation);
        float sinR = MathF.Sin(rotation);
        Vector2 right = new Vector2(cosR, sinR) * halfWidth;
        Vector2 down = new Vector2(-sinR, cosR) * halfHeight;
        DrawAxesQuad(gd, fx, center, right, down, color);
    }

    public static void DrawAxesQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 center,
        Vector2 halfAxisX,
        Vector2 halfAxisY,
        Color? color = null
    )
    {
        DrawQuad(
            gd,
            fx,
            center - halfAxisX - halfAxisY,
            center + halfAxisX - halfAxisY,
            center - halfAxisX + halfAxisY,
            center + halfAxisX + halfAxisY,
            color
        );
    }

    public static void DrawSpanQuad(
        GraphicsDevice gd,
        Effect fx,
        Vector2 start,
        Vector2 end,
        Vector2 halfNormal,
        Color? color = null
    )
    {
        DrawQuad(
            gd,
            fx,
            start - halfNormal,
            end - halfNormal,
            start + halfNormal,
            end + halfNormal,
            color
        );
    }
}
