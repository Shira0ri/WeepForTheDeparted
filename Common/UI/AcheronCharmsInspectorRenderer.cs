using System;
using System.Collections.Generic;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.Localization;
using Terraria.UI.Chat;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;

namespace WeepForTheDeparted.Common.UI;

internal static class AcheronCharmsInspectorRenderer
{
    internal readonly record struct DrawContext(
        string EquippedCharmKey,
        bool IsHoverPreview,
        float Alpha
    );

    private static readonly List<TextSnippet[]> _descWrapScratch = new(24);
    private static readonly List<TextSnippet[]> _loreWrapScratch = new(8);

    private static DynamicSpriteFont? _cachedWrapFont;
    private static string? _cachedWrapKey;
    private static int _cachedWrapWidth;
    private static string? _cachedDescSource;
    private static string? _cachedLoreSource;

    private static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.WeepForTheDeparted.InscriptionsUI." + key, args);

    internal static void ResetWrapCache()
    {
        _cachedWrapFont = null;
        _cachedWrapKey = null;
        _cachedWrapWidth = 0;
        _cachedDescSource = null;
        _cachedLoreSource = null;
        _descWrapScratch.Clear();
        _loreWrapScratch.Clear();
        AcheronCharmsRichText.ResetCache();
    }

    internal static void DrawInspectorPanel(
        SpriteBatch sb,
        in AcheronCharmsLayout layout,
        AcheronCharmDef charm,
        in DrawContext context,
        ref float inspectorScroll,
        ref float inspectorMaxScroll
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
            NihilityLedgerTheme.CosmicSurface * (0.84f * context.Alpha),
            Color.White * (0.14f * context.Alpha),
            1f
        );

        DrawInspectorHeader(sb, font, in layout, charm, in context);
        DrawInspectorBody(
            sb,
            font,
            in layout,
            charm,
            in context,
            ref inspectorScroll,
            ref inspectorMaxScroll
        );

        if (
            inspectorMaxScroll > 0.5f
            && layout.InspectorBody.Width > 0
            && layout.InspectorBody.Height > 0
        )
            DrawScrollbar(
                sb,
                layout.InspectorBody,
                inspectorScroll,
                inspectorMaxScroll,
                context.Alpha
            );
    }

    private static void DrawInspectorHeader(
        SpriteBatch sb,
        DynamicSpriteFont font,
        in AcheronCharmsLayout layout,
        AcheronCharmDef charm,
        in DrawContext context
    )
    {
        int x = layout.InspectorPanel.X + 14;
        int maxW = Math.Max(0, layout.InspectorPanel.Width - 28);
        if (layout.InspectorPanel.Height < 36 || maxW <= 8)
            return;

        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(
            context.EquippedCharmKey,
            charm.Key,
            StringComparison.Ordinal
        );
        string tag = Text(
            "InspectorTag",
            AcheronCharmsCatalog.GetSlotName(charm.Slot).ToUpperInvariant()
        );
        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            tag,
            new Vector2(x, layout.InspectorPanel.Y + 12),
            maxW,
            0.68f,
            NihilityLedgerTheme.CosmicCrimson * context.Alpha,
            layout.InspectorPanel.Bottom
        );

        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            charm.Title,
            new Vector2(x, layout.InspectorPanel.Y + 32),
            maxW,
            0.90f,
            NihilityLedgerTheme.PaperWhite * context.Alpha,
            layout.InspectorPanel.Bottom
        );
        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            charm.Subtitle,
            new Vector2(x, layout.InspectorPanel.Y + 58),
            maxW,
            0.68f,
            NihilityLedgerTheme.CosmicTextDim * context.Alpha,
            layout.InspectorPanel.Bottom
        );

        ResolveInspectorStatus(
            charm.Key,
            unlocked,
            equipped,
            context.Alpha,
            out string statusLine,
            out Color statusCol
        );
        AcheronCharmsRichText.DrawClippedSingleLine(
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
            statusCol = new Color(224, 128, 144) * alpha;
        }
        else if (equipped)
        {
            statusLine = Text("InspectorEquipped");
            statusCol = NihilityLedgerTheme.CosmicGold * alpha;
        }
        else
        {
            statusLine = Text("InspectorUnlocked");
            statusCol = new Color(146, 224, 178) * alpha;
        }
    }

    private static void DrawInspectorBody(
        SpriteBatch sb,
        DynamicSpriteFont font,
        in AcheronCharmsLayout layout,
        AcheronCharmDef charm,
        in DrawContext context,
        ref float inspectorScroll,
        ref float inspectorMaxScroll
    )
    {
        int x = layout.InspectorPanel.X + 14;
        int maxW = Math.Max(0, layout.InspectorPanel.Width - 28);
        if (layout.InspectorBody.Width <= 0 || layout.InspectorBody.Height <= 0 || maxW <= 16)
        {
            inspectorMaxScroll = 0f;
            inspectorScroll = 0f;
            return;
        }

        const float textScale = 0.74f;
        const float loreScale = 0.68f;
        float lineH = font.LineSpacing * textScale;
        float loreH = font.LineSpacing * loreScale;

        int wrapWidth = Math.Max(40, maxW - 8);
        string descText = AcheronCharmsCatalog.GetDescription(charm.Key);
        EnsureInspectorWrapCache(
            font,
            charm.Key,
            descText,
            charm.Lore,
            wrapWidth,
            textScale,
            loreScale
        );
        float totalH = _descWrapScratch.Count * lineH + 14f + _loreWrapScratch.Count * loreH + 8f;
        float maxScroll = Math.Max(0f, totalH - layout.InspectorBody.Height);
        float drawScroll;
        if (context.IsHoverPreview)
        {
            drawScroll = 0f;
        }
        else
        {
            inspectorMaxScroll = maxScroll;
            inspectorScroll = MathHelper.Clamp(inspectorScroll, 0f, inspectorMaxScroll);
            drawScroll = inspectorScroll;
        }

        using var scissor = ChrysosUiScissorScope.Begin(
            sb,
            layout.InspectorBody,
            SamplerState.PointClamp
        );
        if (!scissor.IsActive)
            return;

        float y = layout.InspectorBody.Y - drawScroll;
        float descH = ChrysosLedger.DrawWrappedWithTerms(
            sb,
            descText,
            new Vector2(x, y),
            wrapWidth,
            textScale,
            NihilityLedgerTheme.PaperWhite,
            layout.InspectorBody,
            context.Alpha,
            200
        );
        y += descH + 12f;
        AcheronCharmsRichText.DrawWrappedRichLines(
            sb,
            font,
            _loreWrapScratch,
            x,
            ref y,
            loreH,
            loreScale,
            context.Alpha
        );
    }

    private static void EnsureInspectorWrapCache(
        DynamicSpriteFont font,
        string charmKey,
        string descText,
        string loreText,
        int wrapWidth,
        float textScale,
        float loreScale
    )
    {
        if (
            ReferenceEquals(_cachedWrapFont, font)
            && _cachedWrapWidth == wrapWidth
            && string.Equals(_cachedWrapKey, charmKey, StringComparison.Ordinal)
            && string.Equals(_cachedDescSource, descText, StringComparison.Ordinal)
            && string.Equals(_cachedLoreSource, loreText, StringComparison.Ordinal)
        )
            return;

        AcheronCharmsRichText.WrapRichText(
            font,
            descText,
            wrapWidth,
            textScale,
            NihilityLedgerTheme.PaperWhite,
            _descWrapScratch
        );
        AcheronCharmsRichText.WrapRichText(
            font,
            loreText,
            wrapWidth,
            loreScale,
            NihilityLedgerTheme.CosmicTextDim,
            _loreWrapScratch
        );
        _cachedWrapFont = font;
        _cachedWrapKey = charmKey;
        _cachedWrapWidth = wrapWidth;
        _cachedDescSource = descText;
        _cachedLoreSource = loreText;
    }

    internal static void DrawScrollbar(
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
            Color.White * (0.12f * alpha)
        );

        float ratio = viewport.Height / (viewport.Height + maxScroll);
        int thumbH = Math.Min(viewport.Height, Math.Max(22, (int)(viewport.Height * ratio)));
        float progress = maxScroll > 0f ? MathHelper.Clamp(scroll / maxScroll, 0f, 1f) : 0f;
        int thumbY = viewport.Y + (int)((viewport.Height - thumbH) * progress);
        sb.Draw(
            pixel,
            new Rectangle(trackX, thumbY, 3, thumbH),
            NihilityLedgerTheme.CosmicCrimson * (0.88f * alpha)
        );
    }
}
