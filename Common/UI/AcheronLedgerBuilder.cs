using System;
using System.Collections.Generic;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Items.Weapons;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private static Item? _previewWeapon;

    public static void Unload() => _previewWeapon = null;

    public static ChrysosLedgerDescriptor BuildDescriptor(Func<Texture2D?> getEmblemTexture)
    {
        return new ChrysosLedgerDescriptor
        {
            HeirKey = NihilityProgression.AcheronHeirKey,
            DisplayName = "Acheron",
            Epithet = "Self-Annihilator · Emanator of Nihility",
            RoleTag = "Nihility · True Melee",
            WeaponItemType = ModContent.ItemType<Naught>(),
            Palette = new ChrysosLedgerPalette(
                NihilityLedgerTheme.AcheronScarlet,
                NihilityLedgerTheme.NihilityViolet,
                NihilityLedgerTheme.DarkShadow
            ),
            WeaponAcquisitionText = "10 Iron/Lead Bar + 5 Fallen Star + 15 Wood @ Anvil",
            GetEmblemTexture = getEmblemTexture,
            CustomStats = BuildCustomStats(),
            LightCone = null,
            Traces = BuildTraces(),
            Eidolons = BuildEidolons(),
            CustomTab = AcheronCharmsTab.CreateTab(),
        };
    }

    private static Item GetDisplayNaughtItem(Player player)
    {
        int naughtType = ModContent.ItemType<Naught>();
        if (player != null && player.active)
        {
            if (player.HeldItem != null && player.HeldItem.type == naughtType)
                return player.HeldItem;

            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item item = player.inventory[i];
                if (item != null && !item.IsAir && item.type == naughtType)
                    return item;
            }
        }

        if (_previewWeapon == null || _previewWeapon.type != naughtType)
        {
            _previewWeapon = new Item();
            _previewWeapon.SetDefaults(naughtType);
        }

        return _previewWeapon;
    }

    private static ChrysosLedgerStatLine[] BuildCustomStats()
    {
        return new ChrysosLedgerStatLine[]
        {
            new()
            {
                Label = "Scaled Base Damage",
                GetValue = static _ => $"{NihilityProgression.GetScaledBaseDamage()}",
                AccentColor = NihilityLedgerTheme.LacquerGold,
            },
            new()
            {
                Label = "Live Naught Damage",
                GetValue = static p => $"{p.GetWeaponDamage(GetDisplayNaughtItem(p))}",
                AccentColor = Color.White,
            },
            new()
            {
                Label = "True Melee Crit Chance",
                GetValue = static p =>
                    $"{p.GetWeaponCrit(GetDisplayNaughtItem(p))}% (+{NihilityProgression.GetScaledBonusCrit()}% Stage)",
                AccentColor = new Color(124, 232, 255),
            },
            new()
            {
                Label = "Slashed Dream",
                GetValue = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    return $"{mp.SlashedDream} / {NaughtPlayer.MaxSlashedDream}";
                },
                AccentColor = NihilityLedgerTheme.AcheronScarlet,
            },
            new()
            {
                Label = "Overflow Dream Cap",
                GetValue = static p =>
                {
                    NaughtPlayer mp = p.GetModPlayer<NaughtPlayer>();
                    return $"{mp.OverflowDream} / {NaughtPlayer.CurrentMaxOverflowDream}";
                },
                AccentColor = NihilityLedgerTheme.VioletGlow,
            },
            new()
            {
                Label = "Balance Profile",
                GetValue = static _ =>
                    WeepCompatibility.IsCalamityBalanceActive ? "Calamity" : "Vanilla",
                AccentColor = new Color(180, 210, 255),
            },
            new()
            {
                Label = "Active Inscriptions",
                GetValue = static p =>
                    AcheronChrysosRegistration.FormatEquippedSummary(
                        p.GetModPlayer<NaughtPlayer>()
                    ),
                AccentColor = new Color(255, 196, 150),
            },
        };
    }
}
