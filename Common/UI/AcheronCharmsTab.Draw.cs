using System;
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
    private static void Draw(
        SpriteBatch sb,
        Player player,
        Rectangle bodyRect,
        Point mouse,
        float alpha
    )
    {
        if (
            player == null
            || !player.active
            || alpha <= 0.01f
            || bodyRect.Width <= 0
            || bodyRect.Height <= 0
        )
            return;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        AcheronCharmsLayout layout = new(bodyRect);
        PopulateSlotCharms(_selectedSlot);

        int contentH = layout.ComputeGridContentHeight(_slotCharms.Count);
        _gridMaxScroll = Math.Max(0f, contentH - layout.GridViewport.Height);
        _gridScroll = MathHelper.Clamp(_gridScroll, 0f, _gridMaxScroll);

        AcheronCharmsSocketsRenderer.DrawSocketBar(
            sb,
            in layout,
            _selectedSlot,
            mp.EquippedCharms,
            mouse,
            alpha
        );
        DrawGridPanel(sb, mp, in layout, mouse, alpha);

        AcheronCharmDef inspected = ResolveInspectedCharm(mp, in layout, mouse);
        AcheronCharmsInspectorRenderer.DrawContext inspectorCtx = new(
            GetEquippedCharm(mp, inspected.Slot),
            _isHoverPreview,
            alpha
        );
        AcheronCharmsInspectorRenderer.DrawInspectorPanel(
            sb,
            in layout,
            inspected,
            in inspectorCtx,
            ref _inspectorScroll,
            ref _inspectorMaxScroll
        );
    }

    private static void DrawGridPanel(
        SpriteBatch sb,
        NaughtPlayer mp,
        in AcheronCharmsLayout layout,
        Point mouse,
        float alpha
    )
    {
        if (
            layout.GridPanel.Width <= 0
            || layout.GridPanel.Height <= 0
            || FontAssets.MouseText is not { IsLoaded: true, Value: { } font }
        )
            return;

        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            layout.GridPanel,
            NihilityLedgerTheme.CosmicSurface * (0.76f * alpha),
            Color.White * (0.12f * alpha),
            1f
        );

        string slotHeader = Text(
            "SlotHeader",
            AcheronCharmsCatalog.GetSlotName(_selectedSlot),
            AcheronCharmsCatalog.GetSlotSubtitle(_selectedSlot)
        );
        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            slotHeader,
            new Vector2(layout.GridPanel.X + 12, layout.GridPanel.Y + 9),
            layout.GridPanel.Width - 24,
            0.76f,
            NihilityLedgerTheme.CosmicGold * alpha,
            layout.GridPanel.Bottom
        );

        if (layout.GridViewport.Width <= 0 || layout.GridViewport.Height <= 0)
            return;

        using (
            var scissor = ChrysosUiScissorScope.Begin(
                sb,
                layout.GridViewport,
                SamplerState.PointClamp
            )
        )
        {
            if (!scissor.IsActive || layout.CardWidth <= 0)
                return;
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                Rectangle cardRect = layout.GetCardRect(i, _gridScroll);
                if (
                    cardRect.Bottom < layout.GridViewport.Top
                    || cardRect.Top > layout.GridViewport.Bottom
                )
                    continue;

                DrawCharmCard(
                    sb,
                    font,
                    mp,
                    _slotCharms[i],
                    cardRect,
                    layout.GridViewport.Contains(mouse) && cardRect.Contains(mouse),
                    alpha
                );
            }
        }

        if (_gridMaxScroll > 0.5f)
            AcheronCharmsInspectorRenderer.DrawScrollbar(
                sb,
                layout.GridViewport,
                _gridScroll,
                _gridMaxScroll,
                alpha
            );
    }

    private static void DrawCharmCard(
        SpriteBatch sb,
        DynamicSpriteFont font,
        NaughtPlayer mp,
        AcheronCharmDef charm,
        Rectangle rect,
        bool hovered,
        float alpha
    )
    {
        bool unlocked = NihilityProgression.IsCharmUnlocked(charm.Key);
        bool equipped = string.Equals(
            GetEquippedCharm(mp, charm.Slot),
            charm.Key,
            StringComparison.Ordinal
        );

        ResolveCharmCardColors(
            unlocked,
            equipped,
            hovered,
            alpha,
            out Color bg,
            out Color border,
            out Color titleCol
        );
        NihilityLedgerTheme.DrawBeveledBox(sb, rect, bg, border, 1f);

        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            charm.Title,
            new Vector2(rect.X + 10, rect.Y + 8),
            rect.Width - 20,
            0.80f,
            titleCol
        );
        Color subCol =
            (unlocked ? NihilityLedgerTheme.CosmicTextDim : NihilityLedgerTheme.CosmicTextMuted)
            * alpha;
        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            charm.Subtitle,
            new Vector2(rect.X + 10, rect.Y + 30),
            rect.Width - 20,
            0.66f,
            subCol
        );

        ResolveCharmCardBadge(
            charm.Key,
            unlocked,
            equipped,
            hovered,
            alpha,
            out string badgeText,
            out Color badgeCol
        );
        AcheronCharmsRichText.DrawClippedSingleLine(
            sb,
            font,
            badgeText,
            new Vector2(rect.X + 10, rect.Bottom - 24),
            rect.Width - 20,
            0.68f,
            badgeCol
        );
    }

    private static void ResolveCharmCardColors(
        bool unlocked,
        bool equipped,
        bool hovered,
        float alpha,
        out Color bg,
        out Color border,
        out Color titleCol
    )
    {
        if (equipped)
        {
            bg =
                Color.Lerp(
                    NihilityLedgerTheme.CosmicSurfaceAlt,
                    NihilityLedgerTheme.CosmicGold,
                    hovered ? 0.14f : 0.08f
                ) * (0.90f * alpha);
            border = NihilityLedgerTheme.CosmicGold * ((hovered ? 0.96f : 0.82f) * alpha);
            titleCol = NihilityLedgerTheme.CosmicGold * alpha;
            return;
        }

        bg =
            (
                hovered
                    ? NihilityLedgerTheme.CosmicSurfaceHover
                    : NihilityLedgerTheme.CosmicSurfaceAlt
            ) * ((hovered ? 0.88f : 0.72f) * alpha);
        if (hovered)
            border =
                (unlocked ? NihilityLedgerTheme.CosmicCrimson * 0.85f : Color.White * 0.24f)
                * alpha;
        else
            border = Color.White * ((unlocked ? 0.14f : 0.08f) * alpha);
        titleCol =
            (unlocked ? NihilityLedgerTheme.PaperWhite : NihilityLedgerTheme.CosmicTextMuted)
            * alpha;
    }

    private static void ResolveCharmCardBadge(
        string key,
        bool unlocked,
        bool equipped,
        bool hovered,
        float alpha,
        out string badgeText,
        out Color badgeCol
    )
    {
        if (!unlocked)
        {
            badgeText = Text("LockedHint", NihilityProgression.GetCharmUnlockHint(key));
            badgeCol = new Color(214, 128, 144) * alpha;
        }
        else if (equipped)
        {
            badgeText = hovered ? Text("EquippedUnequip") : Text("Equipped");
            badgeCol = NihilityLedgerTheme.CosmicGold * alpha;
        }
        else
        {
            badgeText = hovered ? Text("ClickEquip") : Text("Unlocked");
            badgeCol =
                (hovered ? NihilityLedgerTheme.CosmicCrimson : new Color(146, 224, 178)) * alpha;
        }
    }
}
