using System;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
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
    private static Asset<Texture2D>? _lightConeCardArt;

    internal static void ResetSessionState() => _previewWeapon = null;

    public static void Unload()
    {
        ResetSessionState();
        _lightConeCardArt = null;
    }

    public static ChrysosLedgerDescriptor BuildDescriptor()
    {
        return new ChrysosLedgerDescriptor
        {
            HeirKey = NihilityProgression.AcheronHeirKey,
            GetDisplayName = static () =>
                Language.GetTextValue(LedgerPrefix + "Header.DisplayName"),
            GetEpithet = static () => Language.GetTextValue(LedgerPrefix + "Header.Epithet"),
            GetRoleTag = static () => Language.GetTextValue(LedgerPrefix + "Header.RoleTag"),
            GetPathName = static () => Language.GetTextValue(LedgerPrefix + "Header.PathName"),
            GetCombatType = static () => Language.GetTextValue(LedgerPrefix + "Header.CombatType"),
            GetIntroduction = static () =>
                Language.GetTextValue(LedgerPrefix + "Header.Introduction"),
            WeaponItemType = ModContent.ItemType<Naught>(),
            Palette = new ChrysosLedgerPalette(
                NihilityLedgerTheme.AcheronScarlet,
                NihilityLedgerTheme.NihilityViolet,
                NihilityLedgerTheme.DarkShadow
            ),
            GetWeaponAcquisitionText = static () =>
                Language.GetTextValue(LedgerPrefix + "Header.WeaponAcquisition"),
            GetEmblemTexture = null,
            CustomStats = BuildCustomStats(),
            LightCone = BuildLightConeInfo(),
            Traces = BuildTraces(),
            MiniStatTraces = BuildMiniStatTraces(),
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
        _lightConeCardArt = Main.dedServ
            ? null
            : ModContent.Request<Texture2D>(AlongThePassingShore.CardArtPath);
        return new ChrysosLedgerLightConeInfo
        {
            AccessoryItemType = ModContent.ItemType<AlongThePassingShore>(),
            GetName = static () => Language.GetTextValue(LedgerPrefix + "LightCone.Name"),
            GetSubtitle = static () => Language.GetTextValue(LedgerPrefix + "LightCone.Subtitle"),
            GetAcquisitionText = static () =>
                Language.GetTextValue(LedgerPrefix + "LightCone.Acquisition"),
            GetCardArt = static () => _lightConeCardArt?.Value,
            IsEquipped = static p => p.GetModPlayer<AcheronLightConePlayer>().Equipped,
            GetPassiveDescription = FormatLightConeDescription,
            GetLiveCondition = FormatLightConeLiveCondition,
        };
    }

    private static string FormatLightConeDescription(Player _)
    {
        int maxTier = Math.Min(
            Math.Min(
                WeepLightConeTuning.PassiveMeleeDamageBonus.Length,
                WeepLightConeTuning.PassiveCritChanceBonus.Length
            ),
            WeepLightConeTuning.MaxFizzleFinalDamageBonus.Length
        );
        int tier =
            maxTier > 0 ? Math.Clamp(WeepLightConeTuning.CurrentTierIndex, 0, maxTier - 1) : 0;
        string meleeDmg = MathF
            .Round(
                WeepTextFormatting.SafeArrayAt(
                    WeepLightConeTuning.PassiveMeleeDamageBonus,
                    tier,
                    0f
                ) * 100f
            )
            .ToString("0", CultureInfo.InvariantCulture);
        string critChance = WeepTextFormatting
            .SafeArrayAt(WeepLightConeTuning.PassiveCritChanceBonus, tier, 0f)
            .ToString("0", CultureInfo.InvariantCulture);
        string dur = (WeepLightConeTuning.FizzleDurationTicks / 60f).ToString(
            "0",
            CultureInfo.InvariantCulture
        );
        string maxDmg = MathF
            .Round(
                WeepTextFormatting.SafeArrayAt(
                    WeepLightConeTuning.MaxFizzleFinalDamageBonus,
                    tier,
                    0f
                ) * 100f
            )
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
                "Stats.MinorTraces",
                static _ =>
                {
                    NihilityProgression.MinorTraceTotals totals =
                        NihilityProgression.GetActiveMinorTraceTotals();
                    return Language.GetTextValue(
                        LedgerPrefix + "Stats.MinorTracesFormat",
                        (int)MathF.Round(totals.DamageBonus * 100f),
                        (int)MathF.Round(totals.CritDamageBonus * 100f),
                        (int)MathF.Round(totals.DefPenBonus * 100f)
                    );
                },
                new Color(245, 208, 120)
            ),
            Stat(
                "Stats.ActiveInscriptions",
                static p => AcheronHudQueries.FormatEquippedSummary(p.GetModPlayer<NaughtPlayer>()),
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
            GetLabel = () => Language.GetTextValue(LedgerPrefix + key),
            GetValue = getValue,
            AccentColor = accentColor,
        };
}
