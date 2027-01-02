using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Players;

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
        AcheronCharmsGridRenderer.DrawGridPanel(
            sb,
            _selectedSlot,
            GetEquippedCharm(mp, _selectedSlot),
            _slotCharms,
            in layout,
            mouse,
            _gridScroll,
            _gridMaxScroll,
            alpha
        );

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
}
