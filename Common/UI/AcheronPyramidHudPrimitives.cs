using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronPyramidHudPrimitives
{
    internal static string FormatCompactSeconds(int ticks)
    {
        float sec = ticks / 60f;
        return sec >= 9.95f
            ? ((int)MathF.Ceiling(sec)).ToString(CultureInfo.InvariantCulture)
            : sec.ToString("0.0", CultureInfo.InvariantCulture);
    }

    internal static string FormatTooltipSeconds(int ticks) =>
        string.Create(CultureInfo.InvariantCulture, $"{ticks / 60f:0.0}s");

    internal static void DrawCenteredText(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 center,
        float scale,
        Color color
    )
    {
        Vector2 size = font.MeasureString(text) * scale;
        Utils.DrawBorderStringFourWay(
            sb,
            font,
            text,
            MathF.Round(center.X - (size.X * 0.5f)),
            MathF.Round(center.Y - (size.Y * 0.5f) + 1f),
            color,
            Color.Black,
            Vector2.Zero,
            scale
        );
    }

    internal static void DrawFilledDisc(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        Color color
    )
    {
        int r = (int)MathF.Ceiling(radius);
        float rSq = radius * radius;
        for (int dy = -r; dy <= r; dy++)
        {
            float halfW = MathF.Sqrt(MathF.Max(0f, rSq - (dy * dy)));
            if (halfW <= 0.1f)
                continue;
            int x = (int)MathF.Round(center.X - halfW);
            int y = (int)MathF.Round(center.Y + dy);
            int w = Math.Max(1, (int)MathF.Round(halfW * 2f));
            sb.Draw(pixel, new Rectangle(x, y, w, 1), color);
        }
    }

    internal static void DrawRadialArc(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        float progress,
        float thickness,
        Color color
    )
    {
        float clamped = Math.Clamp(progress, 0f, 1f);
        if (clamped <= 0.001f)
            return;

        int totalSegs = AcheronPyramidHudTuning.RingSegments;
        int activeSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * clamped));
        float step = MathHelper.TwoPi / totalSegs;
        float segLength = (radius * step) + 0.85f;
        var sourceRect = new Rectangle(0, 0, 1, 1);
        var origin = new Vector2(0.5f, 0.5f);
        var scale = new Vector2(segLength, thickness);

        for (int i = 0; i < activeSegs; i++)
        {
            float frac = i / (float)totalSegs;
            float angle =
                ((frac + (step * 0.5f / MathHelper.TwoPi)) * MathHelper.TwoPi) - MathHelper.PiOver2;
            Vector2 pos = center + (new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius);
            sb.Draw(
                pixel,
                pos,
                sourceRect,
                color,
                angle + MathHelper.PiOver2,
                origin,
                scale,
                SpriteEffects.None,
                0f
            );
        }
    }

    internal static void DrawRedOniPrimedGlint(
        SpriteBatch sb,
        Texture2D pixel,
        Vector2 center,
        float radius,
        float time
    )
    {
        float pulse = 0.5f + (0.5f * MathF.Sin(time * AcheronPyramidHudTuning.RedOniPulseSpeed));
        float haloRadius = radius + (1.4f * pulse);
        DrawFilledDisc(sb, pixel, center, radius, AcheronPyramidHudTuning.DiscFill);
        DrawRadialArc(
            sb,
            pixel,
            center,
            haloRadius,
            1f,
            1.4f,
            AcheronPyramidHudTuning.RedOniGlintCrimson * (0.38f + (0.32f * pulse))
        );
        DrawRadialArc(
            sb,
            pixel,
            center,
            radius,
            1f,
            1.6f,
            AcheronPyramidHudTuning.RedOniGlintCrimson * (0.80f + (0.20f * pulse))
        );
        float coreSize = MathF.Max(2f, (radius * 0.72f) + (0.8f * pulse));
        sb.Draw(
            pixel,
            center,
            new Rectangle(0, 0, 1, 1),
            Color.Lerp(
                AcheronPyramidHudTuning.RedOniGlintCrimson,
                AcheronPyramidHudTuning.RedOniGlintCore,
                0.55f + (0.45f * pulse)
            ),
            MathHelper.PiOver4,
            new Vector2(0.5f, 0.5f),
            new Vector2(coreSize, coreSize),
            SpriteEffects.None,
            0f
        );
    }

    internal static bool IsInsideRedOniApex(Vector2 mouse, Vector2 apexCenter)
    {
        float r =
            AcheronPyramidHudTuning.RedOniApexRadiusPx
            + AcheronPyramidHudTuning.RedOniApexHoverPadPx;
        return Vector2.DistanceSquared(mouse, apexCenter) <= r * r;
    }
}
