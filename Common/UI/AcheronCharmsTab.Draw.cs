using System;
using System.Collections.Generic;
using ChrysosLib.UI;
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
    private static readonly List<string> _descWrapScratch = new(24);
    private static readonly List<string> _loreWrapScratch = new(8);

    private static void Draw(SpriteBatch sb, Player player, Rectangle bodyRect, Point mouse, float alpha)
    {
        if (player == null || !player.active || alpha <= 0.01f)
            return;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        TabLayout layout = new(bodyRect);
        PopulateSlotCharms(_selectedSlot);

        int contentH = layout.ComputeGridContentHeight(_slotCharms.Count);
        _gridMaxScroll = Math.Max(0f, contentH - layout.GridViewport.Height);
        _gridScroll = MathHelper.Clamp(_gridScroll, 0f, _gridMaxScroll);

        DrawSocketBar(sb, mp, in layout, mouse, alpha);
        DrawGridPanel(sb, mp, in layout, mouse, alpha);

        AcheronCharmDef inspected = ResolveInspectedCharm(mp, in layout, mouse);
        DrawInspectorPanel(sb, mp, in layout, inspected, alpha);
    }

    private static void DrawSocketBar(SpriteBatch sb, NaughtPlayer mp, in TabLayout layout, Point mouse, float alpha)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null)
            return;

        for (int slot = 0; slot < 3; slot++)
        {
            Rectangle rect = layout.GetSocketRect(slot);
            bool selected = slot == _selectedSlot;
            bool hovered = rect.Contains(mouse);
            string eqKey = mp.EquippedCharms[slot];
            bool hasEquipped = !string.IsNullOrEmpty(eqKey);
            bool eqUnlocked = hasEquipped && NihilityProgression.IsCharmUnlocked(eqKey);

            Color bg = selected
                ? Color.Lerp(NihilityLedgerTheme.LacquerBlack, NihilityLedgerTheme.DeepBurgundy, 0.38f) * (0.94f * alpha)
                : NihilityLedgerTheme.LacquerBlack * ((hovered ? 0.88f : 0.74f) * alpha);
            Color border = selected
                ? NihilityLedgerTheme.AcheronScarlet * alpha
                : (hovered ? NihilityLedgerTheme.LacquerGold * (0.85f * alpha) : NihilityLedgerTheme.LacquerBorder * alpha);

            NihilityLedgerTheme.DrawBeveledBox(sb, rect, bg, border, selected ? 2f : 1f);

            string header = $"{AcheronCharmsCatalog.SlotRoman[slot]} · {AcheronCharmsCatalog.SlotNames[slot].ToUpperInvariant()}";
            Color headerCol = (selected ? NihilityLedgerTheme.LacquerGold : NihilityLedgerTheme.TextDim) * alpha;
            Utils.DrawBorderStringFourWay(sb, font, header, rect.X + 12, rect.Y + 8, headerCol, Color.Black * alpha, Vector2.Zero, 0.76f);

            string eqLabel = !hasEquipped
                ? "Empty Socket"
                : (AcheronCharmsCatalog.TryFind(eqKey, out AcheronCharmDef def) ? def.Title : eqKey);
            if (hasEquipped && !eqUnlocked)
                eqLabel += " [Locked]";

            Color eqCol = !hasEquipped
                ? NihilityLedgerTheme.TextDisabled * alpha
                : (eqUnlocked ? NihilityLedgerTheme.PaperWhite * alpha : new Color(210, 120, 130) * alpha);
            DrawClippedSingleLine(sb, font, eqLabel, new Vector2(rect.X + 12, rect.Y + 33), rect.Width - 38, 0.78f, eqCol);

            if (hasEquipped)
            {
                Rectangle clearRect = layout.GetSocketClearRect(slot);
                bool clearHover = clearRect.Contains(mouse);
                Color clearBg = (clearHover ? NihilityLedgerTheme.AcheronScarlet : NihilityLedgerTheme.DarkShadow) * (0.85f * alpha);
                NihilityLedgerTheme.DrawBeveledBox(sb, clearRect, clearBg, NihilityLedgerTheme.LacquerBorder * alpha, 1f);
                Utils.DrawBorderStringFourWay(sb, font, "x", clearRect.X + 6, clearRect.Y + 1, NihilityLedgerTheme.PaperWhite * alpha, Color.Black * alpha, Vector2.Zero, 0.70f);
            }
        }
    }

    private static void DrawGridPanel(SpriteBatch sb, NaughtPlayer mp, in TabLayout layout, Point mouse, float alpha)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null)
            return;

        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            layout.GridPanel,
            NihilityLedgerTheme.VoidBg * (0.82f * alpha),
            NihilityLedgerTheme.LacquerBorder * alpha,
            1f);

        string slotHeader = $"{AcheronCharmsCatalog.SlotNames[_selectedSlot]} Inscriptions — {AcheronCharmsCatalog.SlotSubtitles[_selectedSlot]}";
        DrawClippedSingleLine(
            sb, font, slotHeader,
            new Vector2(layout.GridPanel.X + 12, layout.GridPanel.Y + 9),
            layout.GridPanel.Width - 24, 0.76f, NihilityLedgerTheme.LacquerGold * alpha);

        using (BeginScissor(sb, layout.GridViewport))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                Rectangle cardRect = layout.GetCardRect(i, _gridScroll);
                if (cardRect.Bottom < layout.GridViewport.Top || cardRect.Top > layout.GridViewport.Bottom)
                    continue;

                DrawCharmCard(sb, font, mp, _slotCharms[i], cardRect, layout.GridViewport.Contains(mouse) && cardRect.Contains(mouse), alpha);
            }
        }

        if (_gridMaxScroll > 0.5f)
            DrawScrollbar(sb, layout.GridViewport, _gridScroll, _gridMaxScroll, alpha);
    }

    private static void DrawCharmCard(
        SpriteBatch sb,
        DynamicSpriteFont font,
        NaughtPlayer mp,
        AcheronCharmDef charm,
        Rectangle rect,
        bool hovered,
        float alpha)
    {
        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(mp.EquippedCharms[charm.Slot], charm.Key, StringComparison.Ordinal);

        Color bg = equipped
            ? Color.Lerp(NihilityLedgerTheme.LacquerBlack, NihilityLedgerTheme.DeepBurgundy, 0.45f) * (0.95f * alpha)
            : (hovered ? new Color(34, 20, 28) * (0.92f * alpha) : NihilityLedgerTheme.LacquerBlack * (0.80f * alpha));
        Color border = equipped
            ? NihilityLedgerTheme.LacquerGold * alpha
            : (hovered
                ? (unlocked ? NihilityLedgerTheme.AcheronScarlet : NihilityLedgerTheme.TextDim) * alpha
                : NihilityLedgerTheme.LacquerBorder * alpha);

        NihilityLedgerTheme.DrawBeveledBox(sb, rect, bg, border, equipped ? 2f : 1f);

        Color titleCol = equipped
            ? NihilityLedgerTheme.LacquerGold * alpha
            : (unlocked ? NihilityLedgerTheme.PaperWhite * alpha : NihilityLedgerTheme.TextDisabled * alpha);
        DrawClippedSingleLine(sb, font, charm.Title, new Vector2(rect.X + 10, rect.Y + 8), rect.Width - 20, 0.80f, titleCol);

        Color subCol = (unlocked ? NihilityLedgerTheme.TextDim : NihilityLedgerTheme.TextDisabled) * alpha;
        DrawClippedSingleLine(sb, font, charm.Subtitle, new Vector2(rect.X + 10, rect.Y + 30), rect.Width - 20, 0.66f, subCol);

        string badgeText;
        Color badgeCol;
        if (!unlocked)
        {
            badgeText = $"Locked · {NihilityProgression.GetCharmUnlockHint(charm.Key)}";
            badgeCol = new Color(210, 110, 125) * alpha;
        }
        else if (equipped)
        {
            badgeText = hovered ? "EQUIPPED · Click to Unequip" : "EQUIPPED";
            badgeCol = NihilityLedgerTheme.LacquerGold * alpha;
        }
        else
        {
            badgeText = hovered ? "Click to Equip" : "Unlocked";
            badgeCol = (hovered ? NihilityLedgerTheme.AcheronScarlet : new Color(135, 225, 165)) * alpha;
        }

        DrawClippedSingleLine(sb, font, badgeText, new Vector2(rect.X + 10, rect.Bottom - 24), rect.Width - 20, 0.68f, badgeCol);
    }

    private static void DrawInspectorPanel(
        SpriteBatch sb,
        NaughtPlayer mp,
        in TabLayout layout,
        AcheronCharmDef charm,
        float alpha)
    {
        DynamicSpriteFont font = FontAssets.MouseText.Value;
        if (font == null || string.IsNullOrEmpty(charm.Key))
            return;

        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            layout.InspectorPanel,
            NihilityLedgerTheme.VoidBg * (0.88f * alpha),
            NihilityLedgerTheme.LacquerBorder * alpha,
            1f);

        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(mp.EquippedCharms[charm.Slot], charm.Key, StringComparison.Ordinal);

        int x = layout.InspectorPanel.X + 14;
        int maxW = layout.InspectorPanel.Width - 28;
        string tag = $"{AcheronCharmsCatalog.SlotNames[charm.Slot].ToUpperInvariant()} INSCRIPTION";
        Utils.DrawBorderStringFourWay(sb, font, tag, x, layout.InspectorPanel.Y + 12, NihilityLedgerTheme.AcheronScarlet * alpha, Color.Black * alpha, Vector2.Zero, 0.68f);

        DrawClippedSingleLine(sb, font, charm.Title, new Vector2(x, layout.InspectorPanel.Y + 32), maxW, 0.90f, NihilityLedgerTheme.PaperWhite * alpha);
        DrawClippedSingleLine(sb, font, charm.Subtitle, new Vector2(x, layout.InspectorPanel.Y + 58), maxW, 0.68f, NihilityLedgerTheme.TextDim * alpha);

        string statusLine = !unlocked
            ? $"Locked — Defeat {NihilityProgression.GetCharmUnlockHint(charm.Key)}"
            : (equipped ? "Active in Loadout · Click card to unequip" : "Unlocked · Click card to equip");
        Color statusCol = !unlocked
            ? new Color(220, 115, 130) * alpha
            : (equipped ? NihilityLedgerTheme.LacquerGold * alpha : new Color(135, 225, 165) * alpha);
        DrawClippedSingleLine(sb, font, statusLine, new Vector2(x, layout.InspectorPanel.Y + 80), maxW, 0.68f, statusCol);

        string fullDesc = AcheronCharmsCatalog.GetDescription(charm.Key);
        float textScale = 0.74f;
        float loreScale = 0.68f;
        float lineH = font.LineSpacing * textScale;
        float loreH = font.LineSpacing * loreScale;

        WrapText(font, fullDesc, maxW - 8, textScale, _descWrapScratch);
        WrapText(font, charm.Lore, maxW - 8, loreScale, _loreWrapScratch);
        float totalH = _descWrapScratch.Count * lineH + 14f + _loreWrapScratch.Count * loreH + 8f;

        _inspectorMaxScroll = Math.Max(0f, totalH - layout.InspectorBody.Height);
        _inspectorScroll = MathHelper.Clamp(_inspectorScroll, 0f, _inspectorMaxScroll);

        using (BeginScissor(sb, layout.InspectorBody))
        {
            float y = layout.InspectorBody.Y - _inspectorScroll;
            for (int i = 0; i < _descWrapScratch.Count; i++)
            {
                Utils.DrawBorderStringFourWay(sb, font, _descWrapScratch[i], x, y, NihilityLedgerTheme.PaperWhite * alpha, Color.Black * alpha, Vector2.Zero, textScale);
                y += lineH;
            }

            y += 12f;
            for (int i = 0; i < _loreWrapScratch.Count; i++)
            {
                Utils.DrawBorderStringFourWay(sb, font, _loreWrapScratch[i], x, y, NihilityLedgerTheme.TextDim * alpha, Color.Black * alpha, Vector2.Zero, loreScale);
                y += loreH;
            }
        }

        if (_inspectorMaxScroll > 0.5f)
            DrawScrollbar(sb, layout.InspectorBody, _inspectorScroll, _inspectorMaxScroll, alpha);
    }

    private static void DrawScrollbar(SpriteBatch sb, Rectangle viewport, float scroll, float maxScroll, float alpha)
    {
        Texture2D pixel = TextureAssets.MagicPixel.Value;
        if (pixel == null || viewport.Height <= 8)
            return;

        int trackX = viewport.Right - 4;
        sb.Draw(pixel, new Rectangle(trackX, viewport.Y, 3, viewport.Height), NihilityLedgerTheme.LacquerBorder * (0.65f * alpha));

        float ratio = viewport.Height / (viewport.Height + maxScroll);
        int thumbH = Math.Max(22, (int)(viewport.Height * ratio));
        float progress = maxScroll > 0f ? scroll / maxScroll : 0f;
        int thumbY = viewport.Y + (int)((viewport.Height - thumbH) * progress);
        sb.Draw(pixel, new Rectangle(trackX, thumbY, 3, thumbH), NihilityLedgerTheme.AcheronScarlet * alpha);
    }

    private static void DrawClippedSingleLine(
        SpriteBatch sb, DynamicSpriteFont font, string text, Vector2 pos, float maxWidth, float scale, Color color)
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

        Utils.DrawBorderStringFourWay(sb, font, output, pos.X, pos.Y, color, Color.Black * (color.A / 255f), Vector2.Zero, scale);
    }

    private static void WrapText(DynamicSpriteFont font, string text, float maxWidth, float scale, List<string> dst)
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
                string candidate = string.IsNullOrEmpty(current) ? words[w] : current + " " + words[w];
                if (!string.IsNullOrEmpty(current) && font.MeasureString(candidate).X * scale > maxWidth)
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
