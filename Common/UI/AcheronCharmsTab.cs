using System;
using System.Collections.Generic;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronCharmsTab
{
    private static string Text(string key, params object[] args) =>
        Language.GetTextValue("Mods.WeepForTheDeparted.InscriptionsUI." + key, args);

    private static int _selectedSlot;
    private static string? _focusedCharmKey;
    private static bool _isHoverPreview;
    private static float _gridScroll;
    private static float _gridMaxScroll;
    private static float _inspectorScroll;
    private static float _inspectorMaxScroll;

    private static readonly List<AcheronCharmDef> _slotCharms = new(6);
    private static readonly List<ChrysosLedgerUnlockable> _unlockablesScratch = new(15);

    public static ChrysosLedgerCustomTab CreateTab()
    {
        return new ChrysosLedgerCustomTab
        {
            Id = "inscriptions",
            GetLabel = static () => Text("Tab"),
            IconGlyph = "V",
            GetScreenTitle = static () => Text("Title"),
            Draw = Draw,
            HandleClick = HandleClick,
            HandleScroll = HandleScroll,
            GetUnlockables = BuildUnlockables,
            IsUnlockOverrideActive = static () =>
                WeepConfig.Instance?.UnlockAllInscriptions == true,
            SelectNode = FocusCharmFromDeepLink,
        };
    }

    internal static IReadOnlyList<ChrysosLedgerUnlockable> BuildUnlockables(Player _)
    {
        _unlockablesScratch.Clear();
        AcheronCharmDef[] all = AcheronCharmsCatalog.AllCharms;
        for (int i = 0; i < all.Length; i++)
        {
            AcheronCharmDef charm = all[i];
            _unlockablesScratch.Add(
                new ChrysosLedgerUnlockable
                {
                    Id = charm.Key,
                    Title = charm.Title,
                    Subtitle = charm.Subtitle,
                    IsUnlocked = NihilityProgression.IsCharmUnlocked(charm.Key),
                    Category = ChrysosUnlockCategory.Inscription,
                    TargetTab = LedgerTab.Custom,
                }
            );
        }

        return _unlockablesScratch;
    }

    internal static void FocusCharmFromDeepLink(string charmKey)
    {
        if (!AcheronCharmsCatalog.TryFind(charmKey, out AcheronCharmDef charm))
            return;

        _selectedSlot = charm.Slot;
        _focusedCharmKey = charm.Key;
        _isHoverPreview = false;
        _gridScroll = 0f;
        _inspectorScroll = 0f;
        ChrysosNotifications.MarkNodeRead(
            NihilityProgression.AcheronHeirKey,
            LedgerTab.Custom,
            charm.Key
        );
    }

    internal static void ResetSessionState()
    {
        _selectedSlot = 0;
        _focusedCharmKey = null;
        _isHoverPreview = false;
        _gridScroll = 0f;
        _gridMaxScroll = 0f;
        _inspectorScroll = 0f;
        _inspectorMaxScroll = 0f;
        _slotCharms.Clear();
        _unlockablesScratch.Clear();
        AcheronCharmsInspectorRenderer.ResetWrapCache();
    }

    public static void Unload() => ResetSessionState();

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
        in AcheronCharmsLayout layout,
        Point mouse
    )
    {
        // Show hovered card as transient preview without snapping pinned focus or scroll.
        _isHoverPreview = false;
        if (layout.GridViewport.Contains(mouse))
        {
            for (int i = 0; i < _slotCharms.Count; i++)
            {
                if (layout.GetCardRect(i, _gridScroll).Contains(mouse))
                {
                    _isHoverPreview = !string.Equals(
                        _slotCharms[i].Key,
                        _focusedCharmKey,
                        StringComparison.Ordinal
                    );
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

        AcheronCharmsLayout layout = new(bodyRect);
        PopulateSlotCharms(_selectedSlot);

        if (TryHandleSocketClick(mp, in layout, mouse))
            return;
        if (layout.GridViewport.Contains(mouse))
            TryHandleCardClick(mp, in layout, mouse);
    }

    private static bool TryHandleSocketClick(
        NaughtPlayer mp,
        in AcheronCharmsLayout layout,
        Point mouse
    )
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

    private static void TryHandleCardClick(
        NaughtPlayer mp,
        in AcheronCharmsLayout layout,
        Point mouse
    )
    {
        for (int i = 0; i < _slotCharms.Count; i++)
        {
            if (!layout.GetCardRect(i, _gridScroll).Contains(mouse))
                continue;

            AcheronCharmDef charm = _slotCharms[i];
            _focusedCharmKey = charm.Key;
            _inspectorScroll = 0f;
            ChrysosNotifications.MarkNodeRead(
                NihilityProgression.AcheronHeirKey,
                LedgerTab.Custom,
                charm.Key
            );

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

        AcheronCharmsLayout layout = new(bodyRect);
        float delta = -(wheelDelta / 120f) * 34f;

        if (layout.InspectorPanel.Contains(mouse))
        {
            TryScrollInspector(delta);
            return;
        }

        if (layout.GridPanel.Contains(mouse) && _gridMaxScroll > 0f)
            _gridScroll = MathHelper.Clamp(_gridScroll + delta, 0f, _gridMaxScroll);
    }

    internal static bool TryScrollInspector(float delta)
    {
        if (_isHoverPreview || _inspectorMaxScroll <= 0f)
            return false;

        _inspectorScroll = MathHelper.Clamp(_inspectorScroll + delta, 0f, _inspectorMaxScroll);
        return true;
    }

    internal static void SetInspectorScrollStateForTest(
        float scroll,
        float maxScroll,
        bool isHoverPreview
    )
    {
        _inspectorScroll = scroll;
        _inspectorMaxScroll = maxScroll;
        _isHoverPreview = isHoverPreview;
    }

    internal static float InspectorScrollForTest => _inspectorScroll;
}
