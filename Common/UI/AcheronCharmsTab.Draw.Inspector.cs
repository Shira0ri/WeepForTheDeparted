using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.UI.Chat;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    private static DynamicSpriteFont? _cachedWrapFont;
    private static string? _cachedWrapKey;
    private static int _cachedWrapWidth;
    private static string? _cachedDescSource;
    private static string? _cachedLoreSource;

    private static readonly Dictionary<
        (string Text, int MaxWidthPx, int ScaleKey),
        string
    > _truncateCache = new(64);
    private const int MaxTruncateCacheEntries = 128;

    private static void ResetWrapCache()
    {
        _cachedWrapFont = null;
        _cachedWrapKey = null;
        _cachedWrapWidth = 0;
        _cachedDescSource = null;
        _cachedLoreSource = null;
        _descWrapScratch.Clear();
        _loreWrapScratch.Clear();
        _truncateCache.Clear();
    }

    private static void DrawInspectorPanel(
        SpriteBatch sb,
        NaughtPlayer mp,
        in TabLayout layout,
        AcheronCharmDef charm,
        float alpha
    )
    {
        if (
            layout.InspectorPanel.Width <= 0
            || layout.InspectorPanel.Height <= 0
            || FontAssets.MouseText is not { IsLoaded: true, Value: { } font }
            || string.IsNullOrEmpty(charm.Key)
        )
            return;

        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            layout.InspectorPanel,
            NihilityLedgerTheme.VoidBg * (0.88f * alpha),
            NihilityLedgerTheme.LacquerBorder * alpha,
            1f
        );

        int x = layout.InspectorPanel.X + 14;
        int maxW = Math.Max(0, layout.InspectorPanel.Width - 28);
        DrawInspectorHeader(sb, font, mp, in layout, charm, x, maxW, alpha);
        DrawInspectorBody(sb, font, in layout, charm, x, maxW, alpha);

        if (
            _inspectorMaxScroll > 0.5f
            && layout.InspectorBody.Width > 0
            && layout.InspectorBody.Height > 0
        )
            DrawScrollbar(sb, layout.InspectorBody, _inspectorScroll, _inspectorMaxScroll, alpha);
    }

    private static void DrawInspectorHeader(
        SpriteBatch sb,
        DynamicSpriteFont font,
        NaughtPlayer mp,
        in TabLayout layout,
        AcheronCharmDef charm,
        int x,
        int maxW,
        float alpha
    )
    {
        if (layout.InspectorPanel.Height < 36 || maxW <= 8)
            return;

        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(
            GetEquippedCharm(mp, charm.Slot),
            charm.Key,
            StringComparison.Ordinal
        );
        string tag = Text(
            "InspectorTag",
            AcheronCharmsCatalog.GetSlotName(charm.Slot).ToUpperInvariant()
        );
        DrawClippedSingleLine(
            sb,
            font,
            tag,
            new Vector2(x, layout.InspectorPanel.Y + 12),
            maxW,
            0.68f,
            NihilityLedgerTheme.AcheronScarlet * alpha,
            layout.InspectorPanel.Bottom
        );

        DrawClippedSingleLine(
            sb,
            font,
            charm.Title,
            new Vector2(x, layout.InspectorPanel.Y + 32),
            maxW,
            0.90f,
            NihilityLedgerTheme.PaperWhite * alpha,
            layout.InspectorPanel.Bottom
        );
        DrawClippedSingleLine(
            sb,
            font,
            charm.Subtitle,
            new Vector2(x, layout.InspectorPanel.Y + 58),
            maxW,
            0.68f,
            NihilityLedgerTheme.TextDim * alpha,
            layout.InspectorPanel.Bottom
        );

        ResolveInspectorStatus(
            charm.Key,
            unlocked,
            equipped,
            alpha,
            out string statusLine,
            out Color statusCol
        );
        DrawClippedSingleLine(
            sb,
            font,
            statusLine,
            new Vector2(x, layout.InspectorPanel.Y + 80),
            maxW,
            0.68f,
            statusCol,
            layout.InspectorPanel.Bottom
        );
    }

    private static void ResolveInspectorStatus(
        string key,
        bool unlocked,
        bool equipped,
        float alpha,
        out string statusLine,
        out Color statusCol
    )
    {
        if (!unlocked)
        {
            statusLine = Text("InspectorLocked", NihilityProgression.GetCharmUnlockHint(key));
            statusCol = new Color(220, 115, 130) * alpha;
        }
        else if (equipped)
        {
            statusLine = Text("InspectorEquipped");
            statusCol = NihilityLedgerTheme.LacquerGold * alpha;
        }
        else
        {
            statusLine = Text("InspectorUnlocked");
            statusCol = new Color(135, 225, 165) * alpha;
        }
    }

    private static void DrawInspectorBody(
        SpriteBatch sb,
        DynamicSpriteFont font,
        in TabLayout layout,
        AcheronCharmDef charm,
        int x,
        int maxW,
        float alpha
    )
    {
        if (layout.InspectorBody.Width <= 0 || layout.InspectorBody.Height <= 0 || maxW <= 16)
        {
            _inspectorMaxScroll = 0f;
            _inspectorScroll = 0f;
            return;
        }

        const float textScale = 0.74f;
        const float loreScale = 0.68f;
        float lineH = font.LineSpacing * textScale;
        float loreH = font.LineSpacing * loreScale;

        int wrapWidth = Math.Max(40, maxW - 8);
        string descText = AcheronCharmsCatalog.GetDescription(charm.Key);
        string loreText = charm.Lore;
        if (
            !ReferenceEquals(_cachedWrapFont, font)
            || _cachedWrapWidth != wrapWidth
            || !string.Equals(_cachedWrapKey, charm.Key, StringComparison.Ordinal)
            || !string.Equals(_cachedDescSource, descText, StringComparison.Ordinal)
            || !string.Equals(_cachedLoreSource, loreText, StringComparison.Ordinal)
        )
        {
            WrapRichText(
                font,
                descText,
                wrapWidth,
                textScale,
                NihilityLedgerTheme.PaperWhite,
                _descWrapScratch
            );
            WrapRichText(
                font,
                loreText,
                wrapWidth,
                loreScale,
                NihilityLedgerTheme.TextDim,
                _loreWrapScratch
            );
            _cachedWrapFont = font;
            _cachedWrapKey = charm.Key;
            _cachedWrapWidth = wrapWidth;
            _cachedDescSource = descText;
            _cachedLoreSource = loreText;
        }
        float totalH = _descWrapScratch.Count * lineH + 14f + _loreWrapScratch.Count * loreH + 8f;
        float maxScroll = Math.Max(0f, totalH - layout.InspectorBody.Height);
        float drawScroll;
        if (_isHoverPreview)
        {
            drawScroll = 0f;
        }
        else
        {
            _inspectorMaxScroll = maxScroll;
            _inspectorScroll = MathHelper.Clamp(_inspectorScroll, 0f, _inspectorMaxScroll);
            drawScroll = _inspectorScroll;
        }

        using var scissor = ChrysosUiScissorScope.Begin(
            sb,
            layout.InspectorBody,
            SamplerState.PointClamp
        );
        if (!scissor.IsActive)
            return;

        float y = layout.InspectorBody.Y - drawScroll;
        DrawWrappedRichLines(sb, font, _descWrapScratch, x, ref y, lineH, textScale, alpha);
        y += 12f;
        DrawWrappedRichLines(sb, font, _loreWrapScratch, x, ref y, loreH, loreScale, alpha);
    }

    private static void DrawWrappedRichLines(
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
                Color.White * alpha,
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

    private static void DrawScrollbar(
        SpriteBatch sb,
        Rectangle viewport,
        float scroll,
        float maxScroll,
        float alpha
    )
    {
        if (
            viewport.Width <= 4
            || viewport.Height <= 8
            || TextureAssets.MagicPixel
                is not { IsLoaded: true, Value: { IsDisposed: false } pixel }
        )
            return;

        int trackX = viewport.Right - 4;
        sb.Draw(
            pixel,
            new Rectangle(trackX, viewport.Y, 3, viewport.Height),
            NihilityLedgerTheme.LacquerBorder * (0.65f * alpha)
        );

        float ratio = viewport.Height / (viewport.Height + maxScroll);
        int thumbH = Math.Min(viewport.Height, Math.Max(22, (int)(viewport.Height * ratio)));
        float progress = maxScroll > 0f ? MathHelper.Clamp(scroll / maxScroll, 0f, 1f) : 0f;
        int thumbY = viewport.Y + (int)((viewport.Height - thumbH) * progress);
        sb.Draw(
            pixel,
            new Rectangle(trackX, thumbY, 3, thumbH),
            NihilityLedgerTheme.AcheronScarlet * alpha
        );
    }

    private static void DrawClippedSingleLine(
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

    private static void WrapRichText(
        DynamicSpriteFont font,
        string text,
        float maxWidth,
        float scale,
        Color baseColor,
        List<TextSnippet[]> dst
    )
    {
        dst.Clear();
        if (string.IsNullOrEmpty(text))
            return;

        float invScale = scale > 0.01f ? 1f / scale : 1f;
        int unscaledMaxWidth = Math.Max(40, (int)MathF.Floor(maxWidth * invScale));
        string[] paragraphs = text.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Split('\n');
        for (int p = 0; p < paragraphs.Length; p++)
        {
            string para = paragraphs[p];
            if (string.IsNullOrEmpty(para))
            {
                dst.Add(Array.Empty<TextSnippet>());
                continue;
            }

            List<List<TextSnippet>> wrapped = Utils.WordwrapStringSmart(
                para,
                baseColor,
                font,
                unscaledMaxWidth,
                200
            );
            for (int l = 0; l < wrapped.Count; l++)
            {
                List<TextSnippet> snips = wrapped[l];
                dst.Add(
                    snips == null || snips.Count == 0 ? Array.Empty<TextSnippet>() : snips.ToArray()
                );
            }
        }
    }
}
