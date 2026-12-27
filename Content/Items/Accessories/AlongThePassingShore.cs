using System;
using System.Collections.Generic;
using System.Globalization;
using ChrysosLib;
using ChrysosLib.UI;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.UI;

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
        const string prefix = "Mods.WeepForTheDeparted.Items.AlongThePassingShore.";
        string? ledgerKey = AcheronChrysosRegistration.ResolveOptionalKey(
            ChrysosKeybindSystem.LedgerKeybind
        );
        string ledgerHint =
            ledgerKey != null
                ? Language.GetTextValue(prefix + "LedgerHintBound", ledgerKey)
                : Language.GetTextValue(prefix + "LedgerHintUnbound");
        string meleeDmg = FormatMeleeDamageTriple(tier);
        string critChance = FormatCritChanceTriple(tier);

        return
        [
            new(Mod, "LcFlavor", Language.GetTextValue(prefix + "Flavor")),
            new(Mod, "LcLedgerHint", ledgerHint),
            new(
                Mod,
                "LcTierScaling",
                Language.GetTextValue(prefix + "TierScaling", meleeDmg, critChance)
            ),
        ];
    }

    private static string FormatMeleeDamageTriple(int tier) =>
        ChrysosLedgerRichText.FormatTierTriple(
            tier,
            WeepLightConeTuning.PassiveMeleeDamageBonus,
            static v => $"{MathF.Round(v * 100f).ToString("0", CultureInfo.InvariantCulture)}%"
        );

    private static string FormatCritChanceTriple(int tier) =>
        ChrysosLedgerRichText.FormatTierTriple(
            tier,
            WeepLightConeTuning.PassiveCritChanceBonus,
            static v => $"{v.ToString("0", CultureInfo.InvariantCulture)}%"
        );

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
