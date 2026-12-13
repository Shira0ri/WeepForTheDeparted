using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Items.Accessories;

public class AlongThePassingShore : ModItem
{
    internal const string CardArtPath =
        "WeepForTheDeparted/Assets/Textures/AlongThePassingShoreCard";

    public override void SetDefaults()
    {
        Item.width = 32;
        Item.height = 32;
        Item.accessory = true;
        Item.value = Item.buyPrice(gold: 2);
        Item.rare = ModContent.RarityType<ChrysosRarity>();
    }

    public override void UpdateAccessory(Player player, bool hideVisual)
    {
        ArgumentNullException.ThrowIfNull(player);
        int tier = WeepLightConeTuning.CurrentTierIndex;
        player.GetDamage(DamageClass.Melee) += WeepLightConeTuning.PassiveMeleeDamageBonus[tier];
        player.GetCritChance(DamageClass.Melee) += WeepLightConeTuning.PassiveCritChanceBonus[tier];
        player.GetModPlayer<AcheronLightConePlayer>().Equipped = true;
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        ArgumentNullException.ThrowIfNull(tooltips);
        int tier = WeepLightConeTuning.CurrentTierIndex;
        int insertIndex = FindTooltipInsertIndex(tooltips);
        tooltips.RemoveAll(l =>
            string.Equals(l.Mod, "Terraria", StringComparison.Ordinal)
            && l.Name.StartsWith("Tooltip", StringComparison.Ordinal)
        );
        tooltips.InsertRange(
            Math.Clamp(insertIndex, 0, tooltips.Count),
            BuildLightConeTooltipLines(tier)
        );
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddIngredient(ItemID.Silk, WeepLightConeTuning.RecipeSilk)
            .AddIngredient(ItemID.FallenStar, WeepLightConeTuning.RecipeFallenStars)
            .AddRecipeGroup(RecipeGroupID.IronBar, WeepLightConeTuning.RecipeIronBars)
            .AddIngredient(ItemID.Ruby, WeepLightConeTuning.RecipeRubies)
            .AddTile(TileID.Anvils)
            .Register();
    }

    private List<TooltipLine> BuildLightConeTooltipLines(int tier)
    {
        AcheronLightConePlayer lcPlayer = Main.LocalPlayer.GetModPlayer<AcheronLightConePlayer>();
        float sweetSpot = lcPlayer.LastSweetSpotRadiusPx;
        float weaponScale = lcPlayer.LastWeaponScale;
        float durationSec = WeepLightConeTuning.FizzleDurationTicks / 60f;

        return
        [
            new(Mod, "LcTierHeader", "[c/C8B6FF:Scales across Pre-HM / Hardmode / Post-ML:]"),
            new(Mod, "LcPassive", FormatPassiveTooltip(tier)),
            new(
                Mod,
                "LcMirageFizzle",
                $"Mirage Fizzle: Close-range Melee Crits inflict Mirage Fizzle ({durationSec.ToString("0", CultureInfo.InvariantCulture)}s)"
            ),
            new(Mod, "LcSteerer", FormatSteererTooltip(tier)),
            new(
                Mod,
                "LcSweetSpotReadout",
                $"[c/7CE8FF:Current Sweet Spot: {MathF.Round(sweetSpot).ToString("0", CultureInfo.InvariantCulture)}px ({weaponScale.ToString("0.00", CultureInfo.InvariantCulture)}x weapon size, falls off to {MathF.Round(sweetSpot * WeepLightConeTuning.OuterFalloffMultiplier).ToString("0", CultureInfo.InvariantCulture)}px)]"
            ),
        ];
    }

    private static string FormatPassiveTooltip(int tier)
    {
        string meleeDmg = ChrysosLedgerRichText.FormatTierTriple(
            tier,
            WeepLightConeTuning.PassiveMeleeDamageBonus,
            static v => $"{MathF.Round(v * 100f).ToString("0", CultureInfo.InvariantCulture)}%"
        );
        string critChance = ChrysosLedgerRichText.FormatTierTriple(
            tier,
            WeepLightConeTuning.PassiveCritChanceBonus,
            static v => $"{v.ToString("0", CultureInfo.InvariantCulture)}%"
        );
        return $"+{meleeDmg} Melee DMG, +{critChance} Melee Crit Chance";
    }

    private static string FormatSteererTooltip(int tier)
    {
        string maxDmg = ChrysosLedgerRichText.FormatTierTriple(
            tier,
            WeepLightConeTuning.MaxFizzleFinalDamageBonus,
            static v => $"{MathF.Round(v * 100f).ToString("0", CultureInfo.InvariantCulture)}%"
        );
        return $"Steerer: Up to +{maxDmg} Final Melee DMG vs Mirage Fizzle, scaling by distinct debuffs (up to {WeepLightConeTuning.FizzleDebuffCap}) x close-range proximity (scales with weapon size)";
    }

    private static int FindTooltipInsertIndex(List<TooltipLine> tooltips)
    {
        int equipIdx = tooltips.FindIndex(l =>
            string.Equals(l.Mod, "Terraria", StringComparison.Ordinal)
            && string.Equals(l.Name, "Equipable", StringComparison.Ordinal)
        );
        if (equipIdx >= 0)
            return equipIdx + 1;

        int tooltipIdx = tooltips.FindIndex(l =>
            string.Equals(l.Mod, "Terraria", StringComparison.Ordinal)
            && l.Name.StartsWith("Tooltip", StringComparison.Ordinal)
        );
        return tooltipIdx >= 0 ? tooltipIdx : tooltips.Count;
    }
}
