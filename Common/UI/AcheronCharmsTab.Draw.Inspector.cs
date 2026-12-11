using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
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
        string tag = $"{AcheronCharmsCatalog.SlotNames[charm.Slot].ToUpperInvariant()} INSCRIPTION";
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
            statusLine = $"Locked — Defeat {NihilityProgression.GetCharmUnlockHint(key)}";
            statusCol = new Color(220, 115, 130) * alpha;
        }
        else if (equipped)
        {
            statusLine = "Active in Loadout · Click card to unequip";
            statusCol = NihilityLedgerTheme.LacquerGold * alpha;
        }
        else
        {
            statusLine = "Unlocked · Click card to equip";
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

        WrapText(
            font,
            AcheronCharmsCatalog.GetDescription(charm.Key),
            maxW - 8,
            textScale,
            _descWrapScratch
        );
        WrapText(font, charm.Lore, maxW - 8, loreScale, _loreWrapScratch);
        float totalH = _descWrapScratch.Count * lineH + 14f + _loreWrapScratch.Count * loreH + 8f;

        _inspectorMaxScroll = Math.Max(0f, totalH - layout.InspectorBody.Height);
        _inspectorScroll = MathHelper.Clamp(_inspectorScroll, 0f, _inspectorMaxScroll);

        using (BeginScissor(sb, layout.InspectorBody))
        {
            float y = layout.InspectorBody.Y - _inspectorScroll;
            DrawWrappedLines(
                sb,
                font,
                _descWrapScratch,
                x,
                ref y,
                lineH,
                textScale,
                NihilityLedgerTheme.PaperWhite * alpha,
                alpha
            );
            y += 12f;
            DrawWrappedLines(
                sb,
                font,
                _loreWrapScratch,
                x,
                ref y,
                loreH,
                loreScale,
                NihilityLedgerTheme.TextDim * alpha,
                alpha
            );
        }
    }

    private static void DrawWrappedLines(
        SpriteBatch sb,
        DynamicSpriteFont font,
        List<string> lines,
        int x,
        ref float y,
        float lineHeight,
        float scale,
        Color color,
        float alpha
    )
    {
        for (int i = 0; i < lines.Count; i++)
        {
            Utils.DrawBorderStringFourWay(
                sb,
                font,
                lines[i],
                x,
                y,
                color,
                Color.Black * alpha,
                Vector2.Zero,
                scale
            );
            y += lineHeight;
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

    private static void WrapText(
        DynamicSpriteFont font,
        string text,
        float maxWidth,
        float scale,
        List<string> dst
    )
    {
        dst.Clear();
        if (string.IsNullOrEmpty(text))
            return;

        string[] paragraphs = text.Split('\n');
        for (int p = 0; p < paragraphs.Length; p++)
        {
            string para = paragraphs[p];
            if (string.IsNullOrWhiteSpace(para))
            {
                dst.Add(string.Empty);
                continue;
            }

            string[] words = para.Split(' ');
            string current = string.Empty;
            for (int w = 0; w < words.Length; w++)
            {
                string candidate = string.IsNullOrEmpty(current)
                    ? words[w]
                    : current + " " + words[w];
                if (
                    !string.IsNullOrEmpty(current)
                    && font.MeasureString(candidate).X * scale > maxWidth
                )
                {
                    dst.Add(current);
                    current = words[w];
                }
                else
                {
                    current = candidate;
                }
            }

            if (!string.IsNullOrEmpty(current))
                dst.Add(current);
        }
    }
}
