using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    private const int SocketBarHeight = 68;
    private const int SectionGap = 12;
    private const int CardHeight = 96;
    private const int CardGap = 10;

    private static int _selectedSlot;
    private static string _focusedCharmKey;
    private static float _gridScroll;
    private static float _gridMaxScroll;
    private static float _inspectorScroll;
    private static float _inspectorMaxScroll;

    private static readonly List<AcheronCharmDef> _slotCharms = new(6);

    public static ChrysosLedgerCustomTab CreateTab()
    {
        return new ChrysosLedgerCustomTab
        {
            Id = "inscriptions",
            Label = "Inscriptions",
            IconGlyph = "V",
            ScreenTitle = "Nihility Inscriptions",
            Draw = Draw,
            HandleClick = HandleClick,
            HandleScroll = HandleScroll
        };
    }

    public static void Unload()
    {
        _selectedSlot = 0;
        _focusedCharmKey = null;
        _gridScroll = 0f;
        _gridMaxScroll = 0f;
        _inspectorScroll = 0f;
        _inspectorMaxScroll = 0f;
        _slotCharms.Clear();
        _descWrapScratch.Clear();
        _loreWrapScratch.Clear();
    }

    private readonly struct TabLayout
    {
        public readonly Rectangle SocketBar;
        public readonly Rectangle GridPanel;
        public readonly Rectangle GridViewport;
        public readonly Rectangle InspectorPanel;
        public readonly Rectangle InspectorBody;
        public readonly int Columns;
        public readonly int CardWidth;

        public TabLayout(Rectangle bodyRect)
        {
            SocketBar = new Rectangle(bodyRect.X, bodyRect.Y, bodyRect.Width, SocketBarHeight);

            int contentTop = SocketBar.Bottom + SectionGap;
            int contentH = Math.Max(140, bodyRect.Bottom - contentTop);
            int inspectorW = Math.Clamp((int)(bodyRect.Width * 0.36f), 230, 390);
            if (bodyRect.Width - inspectorW - SectionGap < 260)
                inspectorW = Math.Max(180, bodyRect.Width / 3);

            int gridW = Math.Max(220, bodyRect.Width - inspectorW - SectionGap);
            GridPanel = new Rectangle(bodyRect.X, contentTop, gridW, contentH);
            InspectorPanel = new Rectangle(GridPanel.Right + SectionGap, contentTop, bodyRect.Right - (GridPanel.Right + SectionGap), contentH);

            GridViewport = new Rectangle(GridPanel.X + 10, GridPanel.Y + 34, Math.Max(60, GridPanel.Width - 20), Math.Max(60, GridPanel.Height - 44));
            InspectorBody = new Rectangle(InspectorPanel.X + 14, InspectorPanel.Y + 104, Math.Max(60, InspectorPanel.Width - 28), Math.Max(40, InspectorPanel.Height - 144));

            Columns = GridViewport.Width >= 420 ? 2 : 1;
            int totalColGap = (Columns - 1) * CardGap;
            CardWidth = Math.Max(120, (GridViewport.Width - totalColGap - 8) / Columns);
        }

        public Rectangle GetSocketRect(int slot)
        {
            int gap = 10;
            int w = (SocketBar.Width - gap * 2) / 3;
            int x = SocketBar.X + slot * (w + gap);
            int width = slot == 2 ? SocketBar.Right - x : w;
            return new Rectangle(x, SocketBar.Y, width, SocketBar.Height);
        }

        public Rectangle GetSocketClearRect(int slot)
        {
            Rectangle r = GetSocketRect(slot);
            return new Rectangle(r.Right - 26, r.Y + 6, 20, 20);
        }

        public Rectangle GetCardRect(int index, float scrollY)
        {
            int col = index % Columns;
            int row = index / Columns;
            int x = GridViewport.X + col * (CardWidth + CardGap);
            int y = GridViewport.Y + row * (CardHeight + CardGap) - (int)MathF.Round(scrollY);
            return new Rectangle(x, y, CardWidth, CardHeight);
        }

        public int ComputeGridContentHeight(int itemCount)
        {
            if (itemCount <= 0)
                return 0;
            int rows = (itemCount + Columns - 1) / Columns;
            return rows * CardHeight + Math.Max(0, rows - 1) * CardGap;
        }
    }

    private static void PopulateSlotCharms(int slot)
    {
        _slotCharms.Clear();
        AcheronCharmDef[] all = AcheronCharmsCatalog.AllCharms;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].Slot == slot)
                _slotCharms.Add(all[i]);
        }
    }

    private static AcheronCharmDef ResolveInspectedCharm(NaughtPlayer mp, in TabLayout layout, Point mouse)
    {
        // Prefer hovered card in the active grid viewport.
        if (layout.GridViewport.Contains(mouse))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                if (layout.GetCardRect(i, _gridScroll).Contains(mouse))
                {
                    if (!string.Equals(_focusedCharmKey, _slotCharms[i].Key, StringComparison.Ordinal))
                    {
                        _focusedCharmKey = _slotCharms[i].Key;
                        _inspectorScroll = 0f;
                    }
                    return _slotCharms[i];
                }
            }
        }

        if (!string.IsNullOrEmpty(_focusedCharmKey))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                if (string.Equals(_slotCharms[i].Key, _focusedCharmKey, StringComparison.Ordinal))
                    return _slotCharms[i];
            }
        }

        string equipped = mp?.EquippedCharms != null && _selectedSlot < mp.EquippedCharms.Length
            ? mp.EquippedCharms[_selectedSlot]
            : null;
        if (!string.IsNullOrEmpty(equipped))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                if (string.Equals(_slotCharms[i].Key, equipped, StringComparison.Ordinal))
                    return _slotCharms[i];
            }
        }

        return _slotCharms.Count > 0 ? _slotCharms[0] : default;
    }

    private static void HandleClick(Player player, Rectangle bodyRect, Point mouse)
    {
        if (player == null || !player.active)
            return;

        NaughtPlayer mp = player.GetModPlayer<NaughtPlayer>();
        TabLayout layout = new(bodyRect);
        PopulateSlotCharms(_selectedSlot);

        // 1. Socket strip clicks (clear button or slot switch)
        for (int slot = 0; slot < 3; slot++)
        {
            Rectangle clearRect = layout.GetSocketClearRect(slot);
            if (!string.IsNullOrEmpty(mp.EquippedCharms[slot]) && clearRect.Contains(mouse))
            {
                mp.SetCharmPreference(slot, string.Empty);
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -0.25f, Volume = 0.72f });
                return;
            }

            if (layout.GetSocketRect(slot).Contains(mouse))
            {
                if (_selectedSlot != slot)
                {
                    _selectedSlot = slot;
                    _focusedCharmKey = null;
                    _gridScroll = 0f;
                    _inspectorScroll = 0f;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                }
                return;
            }
        }

        // 2. Charm card clicks (equip / toggle unequip)
        if (!layout.GridViewport.Contains(mouse))
            return;

        for (int i = 0; i < _slotCharms.Count; i++)
        {
            if (!layout.GetCardRect(i, _gridScroll).Contains(mouse))
                continue;

            AcheronCharmDef charm = _slotCharms[i];
            _focusedCharmKey = charm.Key;
            _inspectorScroll = 0f;

            if (!NihilityProgression.IsCharmUnlocked(charm.Key))
            {
                SoundEngine.PlaySound(SoundID.MenuClose with { Pitch = -0.25f, Volume = 0.55f });
                return;
            }

            bool alreadyEquipped = string.Equals(mp.EquippedCharms[charm.Slot], charm.Key, StringComparison.Ordinal);
            mp.SetCharmPreference(charm.Slot, alreadyEquipped ? string.Empty : charm.Key);
            SoundEngine.PlaySound(SoundID.Item37 with
            {
                Pitch = alreadyEquipped ? -0.22f : 0.18f,
                Volume = 0.78f
            });
            return;
        }
    }

    private static void HandleScroll(Player player, Rectangle bodyRect, Point mouse, int wheelDelta)
    {
        TabLayout layout = new(bodyRect);
        float delta = -(wheelDelta / 120f) * 34f;

        if (layout.InspectorPanel.Contains(mouse) && _inspectorMaxScroll > 0f)
        {
            _inspectorScroll = MathHelper.Clamp(_inspectorScroll + delta, 0f, _inspectorMaxScroll);
            return;
        }

        if (layout.GridPanel.Contains(mouse) && _gridMaxScroll > 0f)
            _gridScroll = MathHelper.Clamp(_gridScroll + delta, 0f, _gridMaxScroll);
    }

    private static readonly RasterizerState ScissorRaster = new()
    {
        CullMode = CullMode.None,
        ScissorTestEnable = true
    };

    private static ScissorGuard BeginScissor(SpriteBatch sb, Rectangle uiRect) => new(sb, uiRect);

    private readonly struct ScissorGuard : IDisposable
    {
        private readonly SpriteBatch _sb;
        private readonly GraphicsDevice _gd;
        private readonly Rectangle _prevScissor;
        private readonly ChrysosRenderState.SpriteBatchSnapshot _snap;
        private readonly bool _active;

        public ScissorGuard(SpriteBatch sb, Rectangle uiRect)
        {
            _sb = sb;
            _gd = Main.graphics?.GraphicsDevice;
            if (sb == null || _gd == null)
            {
                _prevScissor = Rectangle.Empty;
                _snap = default;
                _active = false;
                return;
            }

            _prevScissor = _gd.ScissorRectangle;
            _snap = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
            if (_snap.BeginCalled)
                sb.End();

            _gd.ScissorRectangle = ChrysosUiUtils.GetClippingRectangle(sb, uiRect);
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                ScissorRaster,
                null,
                Main.UIScaleMatrix);
            _active = true;
        }

        public void Dispose()
        {
            if (!_active)
                return;

            _sb.End();
            _gd.ScissorRectangle = _prevScissor;
            _snap.Restore(_sb);
        }
    }
}
