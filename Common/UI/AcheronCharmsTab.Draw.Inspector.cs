using System;
using System.Collections.Generic;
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
    private static void DrawInspectorPanel(
        SpriteBatch sb,
        NaughtPlayer mp,
        in TabLayout layout,
        AcheronCharmDef charm,
        float alpha
    )
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null || string.IsNullOrEmpty(charm.Key))
            return;

        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            layout.InspectorPanel,
            NihilityLedgerTheme.VoidBg * (0.88f * alpha),
            NihilityLedgerTheme.LacquerBorder * alpha,
            1f
        );

        int x = layout.InspectorPanel.X + 14;
        int maxW = layout.InspectorPanel.Width - 28;
        DrawInspectorHeader(sb, font, mp, in layout, charm, x, maxW, alpha);
        DrawInspectorBody(sb, font, in layout, charm, x, maxW, alpha);

        if (_inspectorMaxScroll > 0.5f)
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
        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(
            mp.EquippedCharms[charm.Slot],
            charm.Key,
            StringComparison.Ordinal
        );
        string tag = Text(
            "InspectorTag",
            AcheronCharmsCatalog.GetSlotName(charm.Slot).ToUpperInvariant()
        );
        Utils.DrawBorderStringFourWay(
            sb,
            font,
            tag,
            x,
            layout.InspectorPanel.Y + 12,
            NihilityLedgerTheme.AcheronScarlet * alpha,
            Color.Black * alpha,
            Vector2.Zero,
            0.68f
        );

        DrawClippedSingleLine(
            sb,
            font,
            charm.Title,
            new Vector2(x, layout.InspectorPanel.Y + 32),
            maxW,
            0.90f,
            NihilityLedgerTheme.PaperWhite * alpha
        );
        DrawClippedSingleLine(
            sb,
            font,
            charm.Subtitle,
            new Vector2(x, layout.InspectorPanel.Y + 58),
            maxW,
            0.68f,
            NihilityLedgerTheme.TextDim * alpha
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
            statusCol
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
        const float textScale = 0.74f;
        const float loreScale = 0.68f;
        float lineH = font.LineSpacing * textScale;
        float loreH = font.LineSpacing * loreScale;

        WrapRichText(
            font,
            AcheronCharmsCatalog.GetDescription(charm.Key),
            maxW - 8,
            textScale,
            NihilityLedgerTheme.PaperWhite,
            _descWrapScratch
        );
        WrapRichText(
            font,
            charm.Lore,
            maxW - 8,
            loreScale,
            NihilityLedgerTheme.TextDim,
            _loreWrapScratch
        );
        float totalH = _descWrapScratch.Count * lineH + 14f + _loreWrapScratch.Count * loreH + 8f;

        _inspectorMaxScroll = Math.Max(0f, totalH - layout.InspectorBody.Height);
        _inspectorScroll = MathHelper.Clamp(_inspectorScroll, 0f, _inspectorMaxScroll);

        using (BeginScissor(sb, layout.InspectorBody))
        {
            float y = layout.InspectorBody.Y - _inspectorScroll;
            DrawWrappedRichLines(sb, font, _descWrapScratch, x, ref y, lineH, textScale, alpha);
            y += 12f;
            DrawWrappedRichLines(sb, font, _loreWrapScratch, x, ref y, loreH, loreScale, alpha);
        }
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
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null || viewport.Height <= 8)
            return;

        int trackX = viewport.Right - 4;
        sb.Draw(
            pixel,
            new Rectangle(trackX, viewport.Y, 3, viewport.Height),
            NihilityLedgerTheme.LacquerBorder * (0.65f * alpha)
        );

        float ratio = viewport.Height / (viewport.Height + maxScroll);
        int thumbH = Math.Max(22, (int)(viewport.Height * ratio));
        float progress = maxScroll > 0f ? scroll / maxScroll : 0f;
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
        Color color
    )
    {
        if (string.IsNullOrEmpty(text))
            return;

        string output = text;
        if (font.MeasureString(output).X * scale > maxWidth && maxWidth > 20f)
        {
            while (output.Length > 3 && font.MeasureString(output + "...").X * scale > maxWidth)
                output = output[..^1];
            output += "...";
        }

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
                40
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
