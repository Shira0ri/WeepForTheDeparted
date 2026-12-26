using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ReLogic.Content;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Content.Items.Weapons;

public class Naught : ModItem
{
    private static Asset<Texture2D>? cachedSheathAsset;

    public override void Unload() => cachedSheathAsset = null;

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
        cachedSheathAsset ??= ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Content/Items/Weapons/NaughtSheath"
        );
        if (cachedSheathAsset is { IsLoaded: true, Value: { IsDisposed: false } sheathTex })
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
        ChrysosLedgerSystem.ApplyScaledBaseDamage(Item, targetBaseDamage, ref damage);
    }

    public override void ModifyWeaponCrit(Player player, ref float crit)
    {
        crit += NihilityProgression.GetScaledBonusCrit();
    }

    public override void ModifyTooltips(List<TooltipLine> tooltips)
    {
        ArgumentNullException.ThrowIfNull(tooltips);
        const string prefix = "Mods.WeepForTheDeparted.Items.Naught.";
        NaughtBalanceProfile b = WeepBalance.Active;
        bool shiftHeld =
            Main.keyState.IsKeyDown(Keys.LeftShift) || Main.keyState.IsKeyDown(Keys.RightShift);

        int effectiveBase = NihilityProgression.GetScaledBaseDamage();
        int bonusDmg = Math.Max(0, effectiveBase - b.BaseSwordDamage);
        string domainKey = AcheronChrysosRegistration.ResolveKey(
            ChrysosKeybindSystem.SkillKeybind,
            "C"
        );
        string ultKey = AcheronChrysosRegistration.ResolveKey(ChrysosKeybindSystem.UltKeybind, "V");

        tooltips.Add(new TooltipLine(Mod, "AcheronLore", Language.GetTextValue(prefix + "Flavor")));
        tooltips.Add(
            new TooltipLine(Mod, "ComboDescription", FormatMechanicsTooltip(prefix, b, shiftHeld))
        );
        tooltips.Add(
            new TooltipLine(
                Mod,
                "NihilityLedgerHint",
                Language.GetTextValue(
                    prefix + "Controls",
                    domainKey,
                    AcheronCharmsCatalog.FormatSeconds(b.DomainHoldDurationTicks),
                    AcheronCharmsCatalog.ToPercent(b.DomainDrShredFraction),
                    AcheronCharmsCatalog.ToPercent(b.DomainDefenseShredFraction),
                    AcheronCharmsCatalog.FormatSeconds(b.DomainCooldownTicks),
                    ultKey,
                    NaughtPlayer.MaxSlashedDream
                )
            )
        );
        tooltips.Add(
            new TooltipLine(
                Mod,
                "ProgressionScaling",
                Language.GetTextValue(
                    prefix + "Scaling",
                    WeepCompatibility.IsCalamityBalanceActive ? "Calamity" : "Vanilla",
                    NihilityProgression.ProgressionStageName,
                    effectiveBase,
                    bonusDmg,
                    NihilityProgression.GetScaledBonusCrit()
                )
            )
        );

        if (!shiftHeld)
            tooltips.Add(
                new TooltipLine(Mod, "ShiftHint", Language.GetTextValue(prefix + "ShiftHint"))
            );
    }

    private static string FormatMechanicsTooltip(
        string prefix,
        NaughtBalanceProfile b,
        bool shiftHeld
    )
    {
        if (!shiftHeld)
            return Language.GetTextValue(prefix + "CompactMechanics", b.DashMaxCharges);

        float tier3BaseTotal = 4f * b.CycleSlashDamageMult;
        int baseCutPct = AcheronCharmsCatalog.ToPercent((0.30f * tier3BaseTotal) / 3f);
        int primaryPct = AcheronCharmsCatalog.ToPercent(
            0.70f * tier3BaseTotal * b.OctoboltRiftBurstMult
        );
        return Language.GetTextValue(
            prefix + "ExpandedMechanics",
            b.DashMaxCharges,
            AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[0]),
            AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[1]),
            AcheronCharmsCatalog.ToPercent(b.DashSlashDamageMults[2]),
            AcheronCharmsCatalog.ToPercent(
                b.DashSlashDamageMults[b.DashSlashDamageMults.Length - 1]
            ),
            AcheronCharmsCatalog.FormatSeconds(b.CloneExpiryDelayTicks),
            AcheronCharmsCatalog.FormatSeconds(b.DashRecastWindowTicks),
            baseCutPct,
            primaryPct,
            AcheronCharmsCatalog.ToPercent(b.OctoboltRiftSplashRatio)
        );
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
