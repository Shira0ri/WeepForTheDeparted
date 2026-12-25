using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Localization;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Items.Accessories;
using WeepForTheDeparted.Content.Items.Weapons;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronLedgerBuilder
{
    private const string LedgerPrefix = "Mods.WeepForTheDeparted.NihilityLedger.";
    private static Item? _previewWeapon;

    internal static void ResetSessionState() => _previewWeapon = null;

    public static void Unload() => ResetSessionState();

    public static ChrysosLedgerDescriptor BuildDescriptor(Func<Texture2D?> getEmblemTexture)
    {
        return new ChrysosLedgerDescriptor
        {
            HeirKey = NihilityProgression.AcheronHeirKey,
            DisplayName = Language.GetTextValue(LedgerPrefix + "Header.DisplayName"),
            Epithet = Language.GetTextValue(LedgerPrefix + "Header.Epithet"),
            RoleTag = Language.GetTextValue(LedgerPrefix + "Header.RoleTag"),
            WeaponItemType = ModContent.ItemType<Naught>(),
            Palette = new ChrysosLedgerPalette(
                NihilityLedgerTheme.AcheronScarlet,
                NihilityLedgerTheme.NihilityViolet,
                NihilityLedgerTheme.DarkShadow
            ),
            WeaponAcquisitionText = Language.GetTextValue(
                LedgerPrefix + "Header.WeaponAcquisition"
            ),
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
            Name = Language.GetTextValue(LedgerPrefix + "LightCone.Name"),
            Subtitle = Language.GetTextValue(LedgerPrefix + "LightCone.Subtitle"),
            AcquisitionText = Language.GetTextValue(LedgerPrefix + "LightCone.Acquisition"),
            GetCardArt = () => cardArt?.Value,
            IsEquipped = static p => p.GetModPlayer<AcheronLightConePlayer>().Equipped,
            GetPassiveDescription = FormatLightConeDescription,
            GetLiveCondition = FormatLightConeLiveCondition,
        };
    }

    private static string FormatLightConeDescription(Player _)
    {
        int tier = WeepLightConeTuning.CurrentTierIndex;
        string meleeDmg = MathF
            .Round(WeepLightConeTuning.PassiveMeleeDamageBonus[tier] * 100f)
            .ToString("0", CultureInfo.InvariantCulture);
        string critChance = WeepLightConeTuning
            .PassiveCritChanceBonus[tier]
            .ToString("0", CultureInfo.InvariantCulture);
        string dur = (WeepLightConeTuning.FizzleDurationTicks / 60f).ToString(
            "0",
            CultureInfo.InvariantCulture
        );
        string maxDmg = MathF
            .Round(WeepLightConeTuning.MaxFizzleFinalDamageBonus[tier] * 100f)
            .ToString("0", CultureInfo.InvariantCulture);
        string falloffMult = WeepLightConeTuning.OuterFalloffMultiplier.ToString(
            "0.##",
            CultureInfo.InvariantCulture
        );

        return Language.GetTextValue(
            LedgerPrefix + "LightCone.Description",
            meleeDmg,
            critChance,
            dur,
            maxDmg,
            WeepLightConeTuning.FizzleDebuffCap,
            falloffMult
        );
    }

    private static (string Text, bool ConditionMet)? FormatLightConeLiveCondition(Player p)
    {
        AcheronLightConePlayer lc = p.GetModPlayer<AcheronLightConePlayer>();
        float scale = AcheronLightConePlayer.ComputeWeaponScale(p);
        float sweetSpot = AcheronLightConePlayer.ComputeSweetSpotRadiusPx(
            WeepLightConeTuning.GetBaseSweetSpotRadiusPx(),
            scale
        );
        float outer = sweetSpot * WeepLightConeTuning.OuterFalloffMultiplier;
        string status = Language.GetTextValue(
            LedgerPrefix + (lc.Equipped ? "LightCone.StatusEquipped" : "LightCone.StatusUnequipped")
        );
        return (
            Language.GetTextValue(
                LedgerPrefix + "LightCone.LiveCondition",
                status,
                MathF.Round(sweetSpot).ToString("0", CultureInfo.InvariantCulture),
                scale.ToString("0.00", CultureInfo.InvariantCulture),
                MathF.Round(outer).ToString("0", CultureInfo.InvariantCulture)
            ),
            lc.Equipped
        );
    }

    private static ChrysosLedgerStatLine[] BuildCustomStats() =>
        [
            Stat(
                "Stats.ScaledBaseDamage",
                static _ => $"{NihilityProgression.GetScaledBaseDamage()}",
                NihilityLedgerTheme.LacquerGold
            ),
            Stat(
                "Stats.LiveNaughtDamage",
                static p => $"{p.GetWeaponDamage(GetDisplayNaughtItem(p))}",
                Color.White
            ),
            Stat(
                "Stats.TrueMeleeCritChance",
                static p =>
                    Language.GetTextValue(
                        LedgerPrefix + "Stats.TrueMeleeCritFormat",
                        p.GetWeaponCrit(GetDisplayNaughtItem(p)),
                        NihilityProgression.GetScaledBonusCrit()
                    ),
                new Color(124, 232, 255)
            ),
            Stat(
                "Stats.SlashedDream",
                static p =>
                    $"{p.GetModPlayer<NaughtPlayer>().SlashedDream} / {NaughtPlayer.MaxSlashedDream}",
                NihilityLedgerTheme.AcheronScarlet
            ),
            Stat(
                "Stats.OverflowDreamCap",
                static p =>
                    $"{p.GetModPlayer<NaughtPlayer>().OverflowDream} / {NaughtPlayer.CurrentMaxOverflowDream}",
                NihilityLedgerTheme.VioletGlow
            ),
            Stat(
                "Stats.BalanceProfile",
                static _ =>
                    Language.GetTextValue(
                        GetBalanceProfileLabelKey(WeepCompatibility.IsCalamityBalanceActive)
                    ),
                new Color(180, 210, 255)
            ),
            Stat(
                "Stats.ActiveInscriptions",
                static p =>
                    AcheronChrysosRegistration.FormatEquippedSummary(
                        p.GetModPlayer<NaughtPlayer>()
                    ),
                new Color(255, 196, 150)
            ),
        ];

    internal static string GetBalanceProfileLabelKey(bool isCalamity) =>
        $"Mods.WeepForTheDeparted.Configs.WeepBalanceMode.{(isCalamity ? "Calamity" : "Vanilla")}.Label";

    private static ChrysosLedgerStatLine Stat(
        string key,
        Func<Player, string> getValue,
        Color accentColor
    ) =>
        new()
        {
            Label = Language.GetTextValue(LedgerPrefix + key),
            GetValue = getValue,
            AccentColor = accentColor,
        };
}
