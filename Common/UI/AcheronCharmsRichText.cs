using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.UI.Chat;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronCharmsRichText
{
    private static readonly Dictionary<
        (string Text, int MaxWidthPx, int ScaleKey),
        string
    > _truncateCache = new(64);
    private const int MaxTruncateCacheEntries = 128;

    internal static void ResetCache() => _truncateCache.Clear();

    internal static void DrawWrappedRichLines(
        SpriteBatch sb,
        DynamicSpriteFont font,
        List<TextSnippet[]> lines,
        int x,
        ref float y,
        float lineHeight,
        float scale,
        float alpha
    )
    {
        Vector2 scaleVec = new(scale);
        Color shadowCol = Color.Black * (0.85f * alpha);

        for (int i = 0; i < lines.Count; i++)
        {
            TextSnippet[] line = lines[i];
            if (line.Length > 0)
            {
                Vector2 pos = new(x, y);
                if (alpha >= 0.99f)
                {
                    ChatManager.DrawColorCodedStringWithShadow(
                        sb,
                        font,
                        line,
                        pos,
                        0f,
                        Vector2.Zero,
                        scaleVec,
                        out _,
                        -1f,
                        1.5f
                    );
                }
                else
                {
                    DrawFadedRichLine(sb, font, line, pos, shadowCol, scaleVec, alpha);
                }
            }

            y += lineHeight;
        }
    }

    private static void DrawFadedRichLine(
        SpriteBatch sb,
        DynamicSpriteFont font,
        TextSnippet[] line,
        Vector2 pos,
        Color shadowCol,
        Vector2 scaleVec,
        float alpha
    )
    {
        Span<Color> savedBuf = stackalloc Color[32];
        Span<Color> saved =
            line.Length <= savedBuf.Length ? savedBuf[..line.Length] : new Color[line.Length];
        for (int s = 0; s < line.Length; s++)
        {
            saved[s] = line[s].Color;
            line[s].Color = saved[s] * alpha;
        }

        try
        {
            ChatManager.DrawColorCodedStringShadow(
                sb,
                font,
                line,
                pos,
                shadowCol,
                0f,
                Vector2.Zero,
                scaleVec,
                -1f,
                1.5f
            );
            ChatManager.DrawColorCodedString(
                sb,
                font,
                line,
                pos,
                Color.White,
                0f,
                Vector2.Zero,
                scaleVec,
                out _,
                -1f,
                ignoreColors: false
            );
        }
        finally
        {
            for (int s = 0; s < line.Length; s++)
                line[s].Color = saved[s];
        }
    }

    internal static void DrawClippedSingleLine(
        SpriteBatch sb,
        DynamicSpriteFont font,
        string text,
        Vector2 pos,
        float maxWidth,
        float scale,
        Color color,
        int? panelBottom = null
    )
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 8f)
            return;
        if (panelBottom.HasValue && pos.Y + font.LineSpacing * scale > panelBottom.Value - 4)
            return;

        var cacheKey = (text, (int)MathF.Floor(maxWidth), (int)MathF.Round(scale * 1000f));
        if (!_truncateCache.TryGetValue(cacheKey, out string? output))
        {
            output = TruncateWithEllipsis(text, maxWidth, candidate =>
                font.MeasureString(candidate).X * scale
            );
            if (_truncateCache.Count >= MaxTruncateCacheEntries)
                _truncateCache.Clear();
            _truncateCache[cacheKey] = output;
        }

        if (string.IsNullOrEmpty(output))
            return;

        Utils.DrawBorderStringFourWay(
            sb,
            font,
            output,
            pos.X,
            pos.Y,
            color,
            Color.Black * (color.A / 255f),
            Vector2.Zero,
            scale
        );
    }

    internal static string TruncateWithEllipsis(
        string text,
        float maxWidth,
        Func<string, float> measure
    )
    {
        if (string.IsNullOrEmpty(text) || maxWidth <= 0f)
            return string.Empty;
        if (measure(text) <= maxWidth)
            return text;
        if (measure("...") > maxWidth)
            return string.Empty;

        int[] elements = StringInfo.ParseCombiningCharacters(text);
        int lo = 0;
        int hi = elements.Length;
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            int charEnd = mid == elements.Length ? text.Length : elements[mid];
            if (measure(text[..charEnd] + "...") <= maxWidth)
                lo = mid;
            else
                hi = mid - 1;
        }

        int finalEnd = lo == elements.Length ? text.Length : elements[lo];
        return finalEnd <= 0 ? "..." : text[..finalEnd] + "...";
    }

    internal static void WrapRichText(
        DynamicSpriteFont font,
        string text,
        float maxWidth,
        float scale,
        Color baseColor,
        List<TextSnippet[]> dst
    ) => ChrysosUiText.WrapRichText(text, font, maxWidth, scale, baseColor, dst, 200);
}
