using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Items.Accessories;
using WeepForTheDeparted.Content.Items.Weapons;
using RT = ChrysosLib.UI.ChrysosLedgerRichText;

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
            LightCone = BuildLightConeInfo(),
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

    private static ChrysosLedgerLightConeInfo BuildLightConeInfo()
    {
        var cardArt = Main.dedServ
            ? null
            : ModContent.Request<Texture2D>(AlongThePassingShore.CardArtPath);
        return new ChrysosLedgerLightConeInfo
        {
            AccessoryItemType = ModContent.ItemType<AlongThePassingShore>(),
            Name = "Along the Passing Shore",
            Subtitle = "Signature Light Cone · Accessory (Pre-HM / Hardmode / Post-ML)",
            AcquisitionText = "10 Silk + 5 Fallen Star + 8 Iron/Lead Bar + 1 Ruby @ Anvil",
            GetCardArt = () => cardArt?.Value,
            IsEquipped = static p => p.GetModPlayer<AcheronLightConePlayer>().Equipped,
            GetPassiveDescription = static _ =>
            {
                int tier = WeepLightConeTuning.CurrentTierIndex;
                string critDmg = RT.Num(
                    $"+{MathF.Round(WeepLightConeTuning.PassiveCritDamageBonus[tier] * 100f).ToString("0", CultureInfo.InvariantCulture)}%"
                );
                string critChance = RT.Num(
                    $"+{WeepLightConeTuning.PassiveCritChanceBonus[tier].ToString("0", CultureInfo.InvariantCulture)}%"
                );
                string maxDmg = RT.Num(
                    $"+{MathF.Round(WeepLightConeTuning.MaxFizzleFinalDamageBonus[tier] * 100f).ToString("0", CultureInfo.InvariantCulture)}%"
                );
                string dur = RT.Num(
                    $"{(WeepLightConeTuning.FizzleDurationTicks / 60f).ToString("0", CultureInfo.InvariantCulture)}s"
                );
                string cap = RT.Num(
                    WeepLightConeTuning.FizzleDebuffCap.ToString(CultureInfo.InvariantCulture)
                );

                return $"{RT.Keyword("Passive Stats:")} Grants {critDmg} Melee Crit DMG and {critChance} Melee Crit Chance.\n\n"
                    + $"{RT.Keyword("Mirage Fizzle:")} Close-range Melee Critical Hits inside your weapon-size sweet spot inflict {RT.Keyword("Mirage Fizzle")} for {dur}.\n\n"
                    + $"{RT.Keyword("Steerer:")} Deal up to {maxDmg} Final Melee DMG to targets afflicted with {RT.Keyword("Mirage Fizzle")}, scaling multiplicatively with distinct debuffs on the target (up to {cap}) and edge-to-edge proximity (100% inside sweet spot, decaying linearly to 0% at 2x sweet spot).";
            },
            GetLiveCondition = static p =>
            {
                AcheronLightConePlayer lc = p.GetModPlayer<AcheronLightConePlayer>();
                float scale = AcheronLightConePlayer.ComputeWeaponScale(p);
                float sweetSpot = AcheronLightConePlayer.ComputeSweetSpotRadiusPx(
                    WeepLightConeTuning.GetBaseSweetSpotRadiusPx(),
                    scale
                );
                float outer = sweetSpot * WeepLightConeTuning.OuterFalloffMultiplier;
                string status = lc.Equipped ? "Steerer Active" : "Not Equipped";
                return (
                    $"{status} · Sweet Spot {MathF.Round(sweetSpot).ToString("0", CultureInfo.InvariantCulture)}px ({scale.ToString("0.00", CultureInfo.InvariantCulture)}x size, falloff {MathF.Round(outer).ToString("0", CultureInfo.InvariantCulture)}px)",
                    lc.Equipped
                );
            },
        };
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
