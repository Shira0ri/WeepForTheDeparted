using System;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Items.Weapons;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    private (float additive, float ultimate, float peel, bool synergy) GetBladeDomainBonuses()
    {
        if (!ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade))
            return default;
        try
        {
            if (
                blade.Call("GetAllyDomainBonusesV1", Player)
                    is ValueTuple<float, float, float, bool> value
                && float.IsFinite(value.Item1)
                && float.IsFinite(value.Item2)
                && float.IsFinite(value.Item3)
                && value.Item1 >= 0f
                && value.Item2 >= 0f
                && value.Item3 >= 0f
            )
                return value;
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional cross-mod call; ignore incompatible Blade mod versions.
        }
        return default;
    }

    private static float ConsumeBladeIncomingPeel(NPC target)
    {
        if (!ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade))
            return -1f;
        try
        {
            if (
                blade.Call("ConsumeIncomingPeelV2", target) is float value
                && float.IsFinite(value)
                && value >= 0f
            )
                return value;
        }
        catch (Exception ex)
            when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            // Optional cross-mod call; ignore incompatible Blade mod versions.
        }
        return -1f;
    }

    /// <summary>
    /// Returns true if the player currently carries Naught in hand, on the cursor, or in their inventory.
    /// Used by passive combat triggers (e.g. Red Oni boss spawn opener) that should fire even while holding a boss summon item.
    /// </summary>
    public bool HasNaughtInInventory()
    {
        int naughtType = ModContent.ItemType<Naught>();

        if (Player.HeldItem != null && !Player.HeldItem.IsAir && Player.HeldItem.type == naughtType)
            return true;

        if (
            !Main.dedServ
            && Player.whoAmI == Main.myPlayer
            && Main.mouseItem != null
            && !Main.mouseItem.IsAir
            && Main.mouseItem.type == naughtType
        )
            return true;

        if (Player.inventory != null)
        {
            for (int i = 0; i < Player.inventory.Length; i++)
            {
                Item inv = Player.inventory[i];
                if (inv != null && !inv.IsAir && inv.type == naughtType)
                    return true;
            }
        }

        return false;
    }

    private void RememberNaught(Item item)
    {
        if (
            lastKnownNaughtItem == null
            || lastKnownNaughtItem.prefix != item.prefix
            || lastKnownNaughtItem.damage != item.damage
        )
            lastKnownNaughtItem = item.Clone();
    }

    /// <summary>
    /// Resolves the player's Naught item instance (HeldItem -> cursor/inventory -> cached -> default fallback)
    /// so lingering clones and projectiles preserve prefix and progression-scaling stats even during brief weapon swaps.
    /// </summary>
    public Item ResolveNaughtItem()
    {
        int naughtType = ModContent.ItemType<Naught>();

        if (Player.HeldItem != null && !Player.HeldItem.IsAir && Player.HeldItem.type == naughtType)
        {
            RememberNaught(Player.HeldItem);
            return Player.HeldItem;
        }

        if (
            !Main.dedServ
            && Player.whoAmI == Main.myPlayer
            && Main.mouseItem != null
            && !Main.mouseItem.IsAir
            && Main.mouseItem.type == naughtType
        )
        {
            RememberNaught(Main.mouseItem);
            return Main.mouseItem;
        }

        if (Player.inventory != null)
        {
            for (int i = 0; i < Player.inventory.Length; i++)
            {
                Item inv = Player.inventory[i];
                if (inv != null && !inv.IsAir && inv.type == naughtType)
                {
                    RememberNaught(inv);
                    return inv;
                }
            }
        }

        if (
            lastKnownNaughtItem != null
            && !lastKnownNaughtItem.IsAir
            && lastKnownNaughtItem.type == naughtType
        )
        {
            return lastKnownNaughtItem;
        }

        if (fallbackNaughtItem == null || fallbackNaughtItem.type != naughtType)
        {
            fallbackNaughtItem = new Item();
            fallbackNaughtItem.SetDefaults(naughtType);
        }
        else
        {
            int expectedBase = WeepBalance.Active.BaseSwordDamage;
            if (fallbackNaughtItem.damage != expectedBase)
            {
                fallbackNaughtItem.SetDefaults(naughtType);
            }
        }

        return fallbackNaughtItem;
    }

    /// <summary>
    /// Diminishing-returns per-clone scale for Synchronized Execution:
    /// 1-3 clones deal 100% per clone; 4+ clones smoothly approach SyncSoftCapClones.
    /// </summary>
    public static float GetSynchronizedCloneScale(int participatingCloneCount)
    {
        if (participatingCloneCount <= 3)
            return 1f;

        float extraCap = WeepBalance.Active.SyncSoftCapClones - 3f;
        float effectiveClones =
            3f + extraCap * (1f - MathF.Exp(-(participatingCloneCount - 3f) / 4f));
        return effectiveClones / participatingCloneCount;
    }

    public int GetNaughtDamage(float mult = 1f)
    {
        Item naughtItem = ResolveNaughtItem();
        int baseScaled = Player.GetWeaponDamage(naughtItem);
        return Math.Max(1, (int)MathF.Round(baseScaled * mult));
    }

    /// <summary>
    /// Scales fixed-cadence abilities (Clone Cycle, Ultimate, and Charm projectiles)
    /// with melee attack speed bonuses so Naught's mechanics ratio stays build-invariant.
    /// </summary>
    public float GetAbilityAttackSpeedScale()
    {
        float meleeSpeed = Player.GetTotalAttackSpeed(DamageClass.Melee);
        return 1f + Math.Max(0f, meleeSpeed - 1f) * WeepBalance.Active.AbilityAttackSpeedFactor;
    }

    public int GetNaughtAbilityDamage(float mult = 1f)
    {
        return GetNaughtDamage(mult * GetAbilityAttackSpeedScale());
    }

    public int GetNaughtCritChance()
    {
        Item naughtItem = ResolveNaughtItem();
        return Player.GetWeaponCrit(naughtItem);
    }

    public bool RollNaughtCrit(float bonusCritChance = 0f)
    {
        Item naughtItem = ResolveNaughtItem();
        DamageClass damageType = naughtItem?.DamageType ?? WeepCompatibility.TrueMelee;
        if (!damageType.UseStandardCritCalcs)
            return false;

        float totalCrit = GetNaughtCritChance() + bonusCritChance;
        return Main.rand.Next(100) < totalCrit;
    }

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.type == ModContent.ItemType<Naught>() && IsThunderCoreActive)
            damage += WeepBalance.Active.ThunderCoreBuffDamage;
    }

    public override void ModifyWeaponCrit(Item item, ref float crit)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.type == ModContent.ItemType<Naught>())
        {
            NaughtBalanceProfile profile = WeepBalance.Active;
            if (IsStillWaterActive)
            {
                crit += profile.StillWaterCritChance;
            }
            if (IsEmancipatorCritActive)
            {
                crit += profile.EmancipatorCritBonus;
            }
        }
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (WeepCompatibility.IsNaughtDamageClass(item.DamageType))
        {
            ApplyNaughtHitModifiers(
                target,
                ref modifiers,
                item.DamageType,
                sourceProj: null,
                baseCritChanceForNative: Player.GetWeaponCrit(item)
            );
        }
    }

    public override void ModifyHitNPCWithProj(
        Projectile proj,
        NPC target,
        ref NPC.HitModifiers modifiers
    )
    {
        ArgumentNullException.ThrowIfNull(proj);
        if (WeepCompatibility.IsNaughtDamageClass(proj.DamageType))
        {
            ApplyNaughtHitModifiers(
                target,
                ref modifiers,
                proj.DamageType,
                sourceProj: proj,
                baseCritChanceForNative: proj.CritChance
            );
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(target);
        MarkE2CombatActivity(target, damageDone);

        if (item.type == ModContent.ItemType<Naught>())
        {
            TryApplyTideHitDebuffs(target);
            TryApplyDomainShred(target, damageDone);
        }
    }

    public override void OnHitNPCWithProj(
        Projectile proj,
        NPC target,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        ArgumentNullException.ThrowIfNull(proj);
        ArgumentNullException.ThrowIfNull(target);
        MarkE2CombatActivity(target, damageDone);

        if (
            proj.ModProjectile?.Mod == Mod
            && WeepCompatibility.IsNaughtDamageClass(proj.DamageType)
        )
        {
            TryApplyTideHitDebuffs(target);
            TryApplyDomainShred(target, damageDone);
        }
    }

    public static void GetAbyssGripScaling(out float perDebuff, out int maxDebuffs)
    {
        NaughtBalanceProfile profile = WeepBalance.Active;
        perDebuff = profile.AbyssGripPerDebuff;
        maxDebuffs = profile.AbyssGripMaxDebuffs;
    }

    public static int CountUniqueDebuffsAcrossTarget(NPC target, int excludeBuffType = -1) =>
        CrimsonKnotGlobalNpc.CountUniqueDebuffs(target, excludeBuffType);
}
