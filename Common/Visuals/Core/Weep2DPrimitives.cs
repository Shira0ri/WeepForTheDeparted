using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.GameContent;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Lightweight MagicPixel 2D world-VFX drawing primitives (fallback overlays and debuff indicators).
/// </summary>
internal static class Weep2DPrimitives
{
    private const float MaxDiscRadiusPx = 4096f;
    private const int MaxCircleSegments = 512;

    public static void DrawLine(
        SpriteBatch sb,
        Vector2 start,
        Vector2 end,
        Color color,
        float width = 2f
    )
    {
        if (
            !float.IsFinite(start.X)
            || !float.IsFinite(start.Y)
            || !float.IsFinite(end.X)
            || !float.IsFinite(end.Y)
            || !float.IsFinite(width)
            || width <= 0f
        )
            return;

        Texture2D? pixel = TextureAssets.MagicPixel?.Value;
        if (pixel is not { IsDisposed: false })
            return;

        Vector2 diff = end - start;
        float length = diff.Length();
        if (!float.IsFinite(length) || length < 0.001f)
            return;

        float rot = MathF.Atan2(diff.Y, diff.X);
        sb.Draw(
            pixel,
            start,
            new Rectangle(0, 0, 1, 1),
            color,
            rot,
            new Vector2(0f, 0.5f),
            new Vector2(length, width),
            SpriteEffects.None,
            0f
        );
    }

    public static void DrawGlowLine(
        SpriteBatch sb,
        Vector2 start,
        Vector2 end,
        Color coreColor,
        Color glowColor,
        float width = 2f,
        float glowWidth = 6f
    )
    {
        DrawLine(sb, start, end, glowColor, glowWidth);
        DrawLine(sb, start, end, coreColor, width);
    }

    public static void DrawCircle(
        SpriteBatch sb,
        Vector2 center,
        float radius,
        Color color,
        float thickness = 2f,
        int segments = 36
    )
    {
        if (
            segments <= 0
            || !float.IsFinite(center.X)
            || !float.IsFinite(center.Y)
            || !float.IsFinite(radius)
            || !float.IsFinite(thickness)
            || radius <= 0f
            || thickness <= 0f
        )
            return;

        int clampedSegments = Math.Min(segments, MaxCircleSegments);
        float angleStep = MathHelper.TwoPi / clampedSegments;
        Vector2 prev = center + new Vector2(radius, 0f);

        for (int i = 1; i <= clampedSegments; i++)
        {
            float a = i * angleStep;
            Vector2 curr = center + new Vector2(MathF.Cos(a) * radius, MathF.Sin(a) * radius);
            DrawLine(sb, prev, curr, color, thickness);
            prev = curr;
        }
    }

    public static void DrawFilledCircle(
        SpriteBatch sb,
        Vector2 center,
        float radius,
        Color color,
        int segments = 24
    )
    {
        if (
            segments <= 0
            || !float.IsFinite(center.X)
            || !float.IsFinite(center.Y)
            || !float.IsFinite(radius)
            || radius <= 0f
        )
            return;
        Texture2D? pixel = TextureAssets.MagicPixel?.Value;
        if (pixel is not { IsDisposed: false })
            return;

        float safeRadius = MathF.Min(radius, MaxDiscRadiusPx);
        int strips = Math.Clamp((int)MathF.Ceiling(safeRadius), Math.Min(segments, 256), 256);
        DrawStripDiscCore(sb, pixel, center, safeRadius, strips, color, false);
    }

    public static void DrawStripDisc(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        int strips,
        bool alphaFade
    )
    {
        DrawStripDiscCore(sb, pixel, center, radius, strips, Color.White, alphaFade);
    }

    private static void DrawStripDiscCore(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        int strips,
        Color color,
        bool alphaFade
    )
    {
        if (
            strips <= 0
            || !float.IsFinite(center.X)
            || !float.IsFinite(center.Y)
            || !float.IsFinite(radius)
            || radius <= 0f
            || pixel.IsDisposed
        )
            return;
        float safeRadius = MathF.Min(radius, MaxDiscRadiusPx);
        const float maxCoordPx = 1e7f;
        if (MathF.Abs(center.X) > maxCoordPx || MathF.Abs(center.Y) > maxCoordPx)
            return;
        int minY = (int)MathF.Floor(center.Y - safeRadius);
        int maxY = (int)MathF.Ceiling(center.Y + safeRadius);
        long totalRows = Math.Max(1L, (long)maxY - minY);
        int maxStrips = Math.Clamp(strips, 1, 256);
        int rowStep = (int)Math.Max(1L, (totalRows + maxStrips - 1) / maxStrips);
        for (int y = minY; y < maxY; y += rowStep)
        {
            int bandH = Math.Min(rowStep, maxY - y);
            float sampleY = y + bandH * 0.5f;
            float normalizedY = Math.Clamp((sampleY - center.Y) / safeRadius, -1f, 1f);
            float halfWidth = safeRadius * MathF.Sqrt(Math.Max(0f, 1f - normalizedY * normalizedY));
            int left = (int)MathF.Floor(center.X - halfWidth);
            int width = Math.Max(1, (int)MathF.Ceiling(center.X + halfWidth) - left);
            Color tint = alphaFade ? color * (1f - Math.Abs(normalizedY)) : color;
            sb.Draw(pixel, new Rectangle(left, y, width, bandH), tint);
        }
    }
}
