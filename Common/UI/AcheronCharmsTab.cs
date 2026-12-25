using System;
using System.Collections.Generic;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    private static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.WeepForTheDeparted.InscriptionsUI." + key, args);

    private const int SocketBarHeight = 68;
    private const int SectionGap = 12;
    private const int CardHeight = 96;
    private const int CardGap = 10;

    private static int _selectedSlot;
    private static string? _focusedCharmKey;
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
            Label = Text("Tab"),
            IconGlyph = "V",
            ScreenTitle = Text("Title"),
            Draw = Draw,
            HandleClick = HandleClick,
            HandleScroll = HandleScroll,
        };
    }

    internal static void ResetSessionState()
    {
        _selectedSlot = 0;
        _focusedCharmKey = null;
        _gridScroll = 0f;
        _gridMaxScroll = 0f;
        _inspectorScroll = 0f;
        _inspectorMaxScroll = 0f;
        _slotCharms.Clear();
        ResetWrapCache();
    }

    public static void Unload()
    {
        ResetSessionState();
        RasterizerState? raster = _scissorRaster;
        _scissorRaster = null;
        if (!Main.dedServ && raster is { IsDisposed: false })
        {
            Main.QueueMainThreadAction(() =>
            {
                if (!raster.IsDisposed)
                    raster.Dispose();
            });
        }
    }

    private static string GetEquippedCharm(NaughtPlayer? mp, int slot) =>
        mp?.EquippedCharms != null && (uint)slot < (uint)mp.EquippedCharms.Length
            ? mp.EquippedCharms[slot] ?? string.Empty
            : string.Empty;

    private static bool CanInteract(
        Player? player,
        [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out NaughtPlayer? mp
    )
    {
        mp = null;
        if (
            Main.dedServ
            || player is not { active: true, dead: false }
            || player.whoAmI != Main.myPlayer
            || Main.drawingPlayerChat
            || Main.editSign
            || Main.editChest
        )
            return false;

        mp = player.GetModPlayer<NaughtPlayer>();
        return !mp.IsInUltimate;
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

    private static AcheronCharmDef ResolveInspectedCharm(
        NaughtPlayer mp,
        in TabLayout layout,
        Point mouse
    )
    {
        // Prefer hovered card in the active grid viewport.
        if (layout.GridViewport.Contains(mouse))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                if (layout.GetCardRect(i, _gridScroll).Contains(mouse))
                {
                    if (
                        !string.Equals(
                            _focusedCharmKey,
                            _slotCharms[i].Key,
                            StringComparison.Ordinal
                        )
                    )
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

        string equipped = GetEquippedCharm(mp, _selectedSlot);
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
        if (!CanInteract(player, out NaughtPlayer? mp))
            return;

        TabLayout layout = new(bodyRect);
        PopulateSlotCharms(_selectedSlot);

        if (TryHandleSocketClick(mp, in layout, mouse))
            return;
        if (layout.GridViewport.Contains(mouse))
            TryHandleCardClick(mp, in layout, mouse);
    }

    private static bool TryHandleSocketClick(NaughtPlayer mp, in TabLayout layout, Point mouse)
    {
        for (int slot = 0; slot < 3; slot++)
        {
            if (
                !string.IsNullOrEmpty(GetEquippedCharm(mp, slot))
                && layout.GetSocketClearRect(slot).Contains(mouse)
            )
            {
                mp.SetCharmPreference(slot, string.Empty);
                SoundEngine.PlaySound(SoundID.Item37 with { Pitch = -0.25f, Volume = 0.72f });
                return true;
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
                return true;
            }
        }
        return false;
    }

    private static void TryHandleCardClick(NaughtPlayer mp, in TabLayout layout, Point mouse)
    {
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

            if ((uint)charm.Slot >= 3)
                return;

            bool alreadyEquipped = string.Equals(
                GetEquippedCharm(mp, charm.Slot),
                charm.Key,
                StringComparison.Ordinal
            );
            mp.SetCharmPreference(charm.Slot, alreadyEquipped ? string.Empty : charm.Key);
            SoundEngine.PlaySound(
                SoundID.Item37 with
                {
                    Pitch = alreadyEquipped ? -0.22f : 0.18f,
                    Volume = 0.78f,
                }
            );
            return;
        }
    }

    private static void HandleScroll(Player player, Rectangle bodyRect, Point mouse, int wheelDelta)
    {
        if (!CanInteract(player, out _))
            return;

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

    private static RasterizerState? _scissorRaster;

    private static RasterizerState GetScissorRaster()
    {
        if (_scissorRaster is not { IsDisposed: false })
        {
            _scissorRaster = new RasterizerState
            {
                CullMode = CullMode.None,
                ScissorTestEnable = true,
            };
        }

        return _scissorRaster;
    }

    private static ScissorGuard BeginScissor(SpriteBatch sb, Rectangle uiRect) => new(sb, uiRect);

    private readonly struct ScissorGuard : IDisposable
    {
        private readonly SpriteBatch? _sb;
        private readonly GraphicsDevice? _gd;
        private readonly Rectangle _prevScissor;
        private readonly ChrysosSpriteBatchSnapshot _snap;
        private readonly bool _active;

        public ScissorGuard(SpriteBatch? sb, Rectangle uiRect)
        {
            _sb = sb;
            _gd = null;
            if (
                Main.dedServ
                || sb is not { IsDisposed: false }
                || uiRect.Width <= 0
                || uiRect.Height <= 0
                || !ChrysosRenderState.TryGetGraphicsDevice(out _gd)
                || _gd.IsDisposed
            )
            {
                _prevScissor = Rectangle.Empty;
                _snap = default;
                _active = false;
                return;
            }

            _prevScissor = _gd.ScissorRectangle;
            _snap = ChrysosSpriteBatchSnapshot.Capture(sb);
            if (_snap.BeginCalled)
                sb.End();

            _gd.ScissorRectangle = ChrysosUiUtils.GetClippingRectangle(sb, uiRect);
            sb.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.PointClamp,
                DepthStencilState.None,
                GetScissorRaster(),
                null,
                Main.UIScaleMatrix
            );
            _active = true;
        }

        public void Dispose()
        {
            if (!_active)
                return;

            if (_sb is { IsDisposed: false })
                _sb.End();
            if (_gd is { IsDisposed: false })
                _gd.ScissorRectangle = _prevScissor;
            if (_sb is { IsDisposed: false })
                _snap.Restore(_sb);
        }
    }
}
