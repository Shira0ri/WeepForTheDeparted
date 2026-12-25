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
    public static void DrawLine(
        SpriteBatch sb,
        Vector2 start,
        Vector2 end,
        Color color,
        float width = 2f
    )
    {
        Texture2D? pixel = TextureAssets.MagicPixel?.Value;
        if (pixel is not { IsDisposed: false })
            return;

        Vector2 diff = end - start;
        float length = diff.Length();
        if (length < 0.001f)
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
        if (segments <= 0 || radius <= 0f)
            return;
        float angleStep = MathHelper.TwoPi / segments;
        Vector2 prev = center + new Vector2(radius, 0f);

        for (int i = 1; i <= segments; i++)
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
        if (segments <= 0 || radius <= 0f)
            return;
        Texture2D? pixel = TextureAssets.MagicPixel?.Value;
        if (pixel is not { IsDisposed: false })
            return;

        float angleStep = MathHelper.TwoPi / segments;
        Vector2 origin = new(0f, 0.5f);

        for (int i = 0; i < segments; i++)
        {
            float a = i * angleStep;
            sb.Draw(
                pixel,
                center,
                new Rectangle(0, 0, 1, 1),
                color,
                a,
                origin,
                new Vector2(radius, 3f),
                SpriteEffects.None,
                0f
            );
        }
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
        if (strips <= 0 || radius <= 0f || pixel.IsDisposed)
            return;
        float height = 2f * radius / strips;
        for (int i = 0; i < strips; i++)
        {
            float normalizedY = 2f * (i + 0.5f) / strips - 1f;
            float halfWidth = radius * MathF.Sqrt(Math.Max(0f, 1f - normalizedY * normalizedY));
            Color tint = alphaFade ? Color.White * (1f - Math.Abs(normalizedY)) : Color.White;
            sb.Draw(
                pixel,
                new Rectangle(
                    (int)(center.X - halfWidth),
                    (int)(center.Y + normalizedY * radius - height * 0.5f),
                    (int)(2f * halfWidth) + 1,
                    (int)height + 1
                ),
                tint
            );
        }
    }
}
