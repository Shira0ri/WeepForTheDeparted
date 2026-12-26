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
    private static void DrawSocketBar(
        SpriteBatch sb,
        NaughtPlayer mp,
        in TabLayout layout,
        Point mouse,
        float alpha
    )
    {
        if (
            layout.SocketBar.Width <= 0
            || layout.SocketBar.Height <= 0
            || FontAssets.MouseText is not { IsLoaded: true, Value: { } font }
        )
            return;

        for (int slot = 0; slot < 3; slot++)
            DrawSocketSlot(sb, font, mp, in layout, slot, mouse, alpha);
    }

    private static void DrawSocketSlot(
        SpriteBatch sb,
        DynamicSpriteFont font,
        NaughtPlayer mp,
        in TabLayout layout,
        int slot,
        Point mouse,
        float alpha
    )
    {
        Rectangle rect = layout.GetSocketRect(slot);
        if (rect.Width <= 0 || rect.Height <= 0)
            return;

        bool selected = slot == _selectedSlot;
        bool hovered = rect.Contains(mouse);
        string eqKey = GetEquippedCharm(mp, slot);
        bool hasEquipped = !string.IsNullOrEmpty(eqKey);
        bool eqUnlocked = hasEquipped && NihilityProgression.IsCharmUnlocked(eqKey);

        Color bg;
        if (selected)
            bg =
                Color.Lerp(
                    NihilityLedgerTheme.CosmicSurfaceAlt,
                    NihilityLedgerTheme.CosmicCrimson,
                    0.12f
                ) * (0.88f * alpha);
        else
            bg =
                (
                    hovered
                        ? NihilityLedgerTheme.CosmicSurfaceHover
                        : NihilityLedgerTheme.CosmicSurface
                ) * ((hovered ? 0.84f : 0.72f) * alpha);
        Color border;
        if (selected)
            border = NihilityLedgerTheme.CosmicCrimson * (0.90f * alpha);
        else if (hovered)
            border = NihilityLedgerTheme.CosmicGold * (0.72f * alpha);
        else
            border = Color.White * (0.14f * alpha);

        NihilityLedgerTheme.DrawBeveledBox(sb, rect, bg, border, 1f);
        DrawSocketSlotText(sb, font, rect, slot, selected, eqKey, hasEquipped, eqUnlocked, alpha);
        if (hasEquipped)
            DrawSocketClearButton(sb, font, layout.GetSocketClearRect(slot), mouse, alpha);
    }

    private static void DrawSocketSlotText(
        SpriteBatch sb,
        DynamicSpriteFont font,
        Rectangle rect,
        int slot,
        bool selected,
        string eqKey,
        bool hasEquipped,
        bool eqUnlocked,
        float alpha
    )
    {
        string header =
            $"{AcheronCharmsCatalog.GetSlotRoman(slot)} · {AcheronCharmsCatalog.GetSlotName(slot).ToUpperInvariant()}";
        Color headerCol =
            (selected ? NihilityLedgerTheme.CosmicGold : NihilityLedgerTheme.CosmicTextDim) * alpha;
        DrawClippedSingleLine(
            sb,
            font,
            header,
            new Vector2(rect.X + 12, rect.Y + 8),
            rect.Width - 24,
            0.76f,
            headerCol,
            rect.Bottom
        );

        string eqLabel = Text("EmptySocket");
        if (hasEquipped)
            eqLabel = AcheronCharmsCatalog.TryFind(eqKey, out AcheronCharmDef def)
                ? def.Title
                : eqKey;
        if (hasEquipped && !eqUnlocked)
            eqLabel = Text("SocketLocked", eqLabel);

        Color eqCol;
        if (!hasEquipped)
            eqCol = NihilityLedgerTheme.CosmicTextMuted * alpha;
        else if (eqUnlocked)
            eqCol = NihilityLedgerTheme.PaperWhite * alpha;
        else
            eqCol = new Color(220, 128, 142) * alpha;
        DrawClippedSingleLine(
            sb,
            font,
            eqLabel,
            new Vector2(rect.X + 12, rect.Y + 33),
            rect.Width - 38,
            0.78f,
            eqCol,
            rect.Bottom
        );
    }

    private static void DrawSocketClearButton(
        SpriteBatch sb,
        DynamicSpriteFont font,
        Rectangle clearRect,
        Point mouse,
        float alpha
    )
    {
        if (clearRect.Width <= 0 || clearRect.Height <= 0)
            return;
        Color clearBg =
            (
                clearRect.Contains(mouse)
                    ? NihilityLedgerTheme.CosmicCrimson * 0.85f
                    : NihilityLedgerTheme.CosmicSurfaceAlt * 0.85f
            ) * alpha;
        NihilityLedgerTheme.DrawBeveledBox(
            sb,
            clearRect,
            clearBg,
            Color.White * ((clearRect.Contains(mouse) ? 0.35f : 0.16f) * alpha),
            1f
        );
        Utils.DrawBorderStringFourWay(
            sb,
            font,
            "x",
            clearRect.X + 6,
            clearRect.Y + 1,
            NihilityLedgerTheme.PaperWhite * alpha,
            Color.Black * alpha,
            Vector2.Zero,
            0.70f
        );
    }
}
