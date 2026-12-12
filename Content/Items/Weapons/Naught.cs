using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Content.Items.Weapons;

public class Naught : ModItem
{
    public override void SetDefaults()
    {
        Item.width = 64;
        Item.height = 64;
        Item.damage = WeepBalance.Active.BaseSwordDamage;
        Item.DamageType = WeepCompatibility.TrueMelee;
        Item.useTime = 16;
        Item.useAnimation = 16;
        Item.useStyle = ItemUseStyleID.Shoot;
        Item.knockBack = 5.5f;
        Item.value = Item.buyPrice(gold: 5);
        Item.rare = ItemRarityID.Red;
        Item.UseSound = null; // Handled dynamically in projectiles
        Item.autoReuse = true;
        Item.channel = true;
        Item.noMelee = true;
        Item.noUseGraphic = true;
        Item.shoot = ModContent.ProjectileType<NaughtHeldSwing>();
        Item.shootSpeed = 1f;
        Item.scale = 1.0f;
    }

    public override bool AltFunctionUse(Player player) => true;

    public override bool CanUseItem(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        if (!ChrysosDebug.BypassActiveLocks && player.GetModPlayer<NaughtPlayer>().IsInUltimate)
            return false;

        if (player.altFunctionUse == 2)
        {
            var naughtPlayer = player.GetModPlayer<NaughtPlayer>();
            return naughtPlayer.CanCastFlashStep();
        }

        return ChrysosDebug.BypassActiveLocks
            || (
                CasterProjectile.Find<NaughtHeldSwing>(player.whoAmI) == null
                && CasterProjectile.Find<NaughtDash>(player.whoAmI) == null
            );
    }

    public override bool Shoot(
        Player player,
        EntitySource_ItemUse_WithAmmo source,
        Vector2 position,
        Vector2 velocity,
        int type,
        int damage,
        float knockback
    )
    {
        ArgumentNullException.ThrowIfNull(player);
        if (Main.netMode != NetmodeID.SinglePlayer)
        {
            player.GetModPlayer<NaughtPlayer>().SendWeaponInput(player.altFunctionUse == 2);
            return false;
        }

        if (player.altFunctionUse == 2)
        {
            // Right-Click: Flash Step Dash (leaves a 9-second decoy clone at start)
            Projectile.NewProjectile(
                source,
                player.MountedCenter,
                velocity,
                ModContent.ProjectileType<NaughtDash>(),
                0,
                0f,
                player.whoAmI
            );
            return false;
        }

        // Left-Click: 4-Beat Odachi combo
        return true;
    }

    public override void ModifyShootStats(
        Player player,
        ref Vector2 position,
        ref Vector2 velocity,
        ref int type,
        ref int damage,
        ref float knockback
    )
    {
        ArgumentNullException.ThrowIfNull(player);
        if (Main.dedServ || player.whoAmI != Main.myPlayer)
            return;

        Vector2 toMouse = Main.MouseWorld - player.MountedCenter;
        if (toMouse == Vector2.Zero)
            toMouse = Vector2.UnitX * player.direction;
        velocity = Vector2.Normalize(toMouse);
    }

    public override bool PreDrawInWorld(
        SpriteBatch spriteBatch,
        Color lightColor,
        Color alphaColor,
        ref float rotation,
        ref float scale,
        int whoAmI
    )
    {
        ArgumentNullException.ThrowIfNull(spriteBatch);
        Texture2D sheathTex = ModContent
            .Request<Texture2D>(
                "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath",
                ReLogic.Content.AssetRequestMode.ImmediateLoad
            )
            .Value;
        if (sheathTex != null)
        {
            var origin = new Vector2(172f, 18f);
            Vector2 groundPos = Item.Bottom - Main.screenPosition;
            float groundRotation =
                Item.direction < 0 ? MathHelper.ToRadians(112f) : MathHelper.ToRadians(152f);
            float drawScale = scale * 0.42f;

            Color auraColor = new Color(175, 45, 240, 0) * 0.35f;
            spriteBatch.Draw(
                sheathTex,
                groundPos,
                null,
                auraColor,
                groundRotation,
                origin,
                drawScale * 1.04f,
                SpriteEffects.None,
                0f
            );
            spriteBatch.Draw(
                sheathTex,
                groundPos,
                null,
                lightColor,
                groundRotation,
                origin,
                drawScale,
                SpriteEffects.None,
                0f
            );
            return false;
        }
        return true;
    }

    public override void ModifyWeaponDamage(Player player, ref StatModifier damage)
    {
        int targetBaseDamage = NihilityProgression.GetScaledBaseDamage();
        ChrysosLedgerSystem.ApplyScaledBaseDamage(
            Item,
            targetBaseDamage,
            WeepBalance.Active.BaseSwordDamage,
            ref damage
        );
    }

    public override void ModifyWeaponCrit(Player player, ref float crit)
    {
        crit += NihilityProgression.GetScaledBonusCrit();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        ArgumentNullException.ThrowIfNull(tooltips);
        int effectiveBase = NihilityProgression.GetScaledBaseDamage();
        int startingBase = WeepBalance.Active.BaseSwordDamage;
        int bonusDmg = Math.Max(0, effectiveBase - startingBase);
        int bonusCrit = NihilityProgression.GetScaledBonusCrit();
        string stage = NihilityProgression.ProgressionStageName;
        string modeLabel = WeepCompatibility.IsCalamityBalanceActive ? "Calamity" : "Vanilla";

        var loreLine = new TooltipLine(
            Mod,
            "AcheronLore",
            "\"I weep for the departed, like rain to water, tears fall to earth...\"\n"
                + "Acheron's blade, cleaving through the boundary between reality and the boundless void."
        )
        {
            OverrideColor = new Color(200, 180, 210),
        };
        tooltips.Add(loreLine);

        var comboLine = new TooltipLine(
            Mod,
            "ComboDescription",
            "[Left-Click]: 4-Beat Flowing Odachi Sequence\n"
                + "  1. Horizontal Draw Cut\n"
                + "  2. Downward Cross-Slash\n"
                + "  3. Rising Reverse Sweep\n"
                + "  4. Overhead Helm Splitter (Finisher Cleave)\n"
                + "[Right-Click]: Flash Step Dash (3 Charges)\n"
                + "  Slices enemies along your path (0.75x/1.00x/1.35x) and leaves Shadow Clones.\n"
                + "  2s after spending all 3 charges or the 5.25s recast window, clones chain 1/2/3 converging cuts (30%)\n"
                + "  into an Octobolt Cross-Rift detonation (70% primary, 50% Blast AoE)."
        )
        {
            OverrideColor = new Color(185, 125, 255),
        };
        tooltips.Add(comboLine);

        var scalingLine = new TooltipLine(
            Mod,
            "ProgressionScaling",
            $"[Balance Profile: {modeLabel} | Stage: {stage}]\n"
                + $"[Effective Base Damage: {effectiveBase} (+{bonusDmg}) | Bonus Crit: +{bonusCrit}%]"
        )
        {
            OverrideColor = new Color(245, 75, 145),
        };
        tooltips.Add(scalingLine);

        var ledgerLine = new TooltipLine(
            Mod,
            "NihilityLedgerHint",
            "[Special Controls]:\n"
                + "  [C]: Unleash Nihility Domain (9s field · 12% Void Echo on close · 18s CD)\n"
                + "  [V]: Unleash Slashed Dream Cries in Red (When 9/9; Partial Domain outside [C])"
        )
        {
            OverrideColor = new Color(255, 140, 160),
        };
        tooltips.Add(ledgerLine);
    }

    public override void AddRecipes()
    {
        CreateRecipe()
            .AddRecipeGroup(RecipeGroupID.IronBar, 10)
            .AddIngredient(ItemID.FallenStar, 5)
            .AddRecipeGroup(RecipeGroupID.Wood, 15)
            .AddTile(TileID.Anvils)
            .Register();
    }
}
