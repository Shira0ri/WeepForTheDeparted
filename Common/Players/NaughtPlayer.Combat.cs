using System;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public bool HasNaughtInInventory() => NaughtCombatMath.FindNaughtItem(Player) != null;

    public Item ResolveNaughtItem() =>
        NaughtCombatMath.ResolveNaughtItem(Player, ref lastKnownNaughtItem, ref fallbackNaughtItem);

    public static float GetSynchronizedCloneScale(int participatingCloneCount) =>
        NaughtCombatMath.GetSynchronizedCloneScale(participatingCloneCount);

    public int GetNaughtDamage(float mult = 1f) =>
        NaughtCombatMath.GetNaughtDamage(Player, ResolveNaughtItem(), mult);

    public float GetMeleeAttackSpeed() => Player.GetTotalAttackSpeed(DamageClass.Melee);

    public (float AnimSpeed, float OvercapDamageMult) GetLmbSwingScaling() =>
        NaughtAttackSpeed.ComputeLmbSwing(GetMeleeAttackSpeed(), WeepBalance.Active);

    public (float ScaledReachPx, float SizeScale, float OvercapDamageMult) GetSizeScaling(
        float baseReachPx
    ) =>
        NaughtAttackSpeed.ComputeSizeScaling(
            GetMeleeAttackSpeed(),
            baseReachPx,
            WeepBalance.Active
        );

    public float GetExternalSizeScale() =>
        NaughtCombatMath.GetExternalSizeScale(Player, ResolveNaughtItem(), OdachiReachMultiplier);

    public float GetAbilityAnimSpeed() =>
        NaughtAttackSpeed.ComputeAbilityAnim(GetMeleeAttackSpeed(), WeepBalance.Active).AnimSpeed;

    public int ScaleAbilityTicks(int baseTicks, int minTicks = 1) =>
        NaughtAttackSpeed.ScaleDurationTicks(baseTicks, GetAbilityAnimSpeed(), minTicks);

    public float GetAbilityAttackSpeedScale() =>
        NaughtAttackSpeed.ComputeAbilityDamageScale(GetMeleeAttackSpeed(), WeepBalance.Active);

    public int GetNaughtAbilityDamage(float mult = 1f) =>
        GetNaughtDamage(mult * GetAbilityAttackSpeedScale());

    public int GetNaughtDashDamage(float mult = 1f, float sizeOvercap = 1f) =>
        NaughtCombatMath.GetNaughtDashDamage(
            Player,
            ResolveNaughtItem(),
            GetMeleeAttackSpeed(),
            mult,
            sizeOvercap
        );

    public int GetNaughtCritChance() => Player.GetWeaponCrit(ResolveNaughtItem());

    public bool RollNaughtCrit(float bonusCritChance = 0f) =>
        NaughtCombatMath.RollNaughtCrit(Player, ResolveNaughtItem(), bonusCritChance);

    public override void ModifyWeaponDamage(Item item, ref StatModifier damage)
    {
        ArgumentNullException.ThrowIfNull(item);
        NaughtCombatMath.ApplyModifyWeaponDamage(item, IsThunderCoreActive, ref damage);
    }

    public override void ModifyWeaponCrit(Item item, ref float crit)
    {
        ArgumentNullException.ThrowIfNull(item);
        NaughtCombatMath.ApplyModifyWeaponCrit(
            item,
            IsStillWaterActive,
            IsEmancipatorCritActive,
            ref crit
        );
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
                baseCritChanceForNative: Player.GetWeaponCrit(item),
                isNaughtHit: WeepProjectileKinds.IsNaughtItemType(item.type)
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
                baseCritChanceForNative: proj.CritChance,
                isNaughtHit: WeepProjectileKinds.IsNaughtProjectileType(proj.type)
            );
        }
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(target);
        MarkE2CombatActivity(target, damageDone);

        if (!strikeState.SuppressNaughtItemOnHit && WeepProjectileKinds.IsNaughtItemType(item.type))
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
            TryApplyDomainShred(target, damageDone, proj);
        }
    }

    public static void GetAbyssGripScaling(out float perDebuff, out int maxDebuffs)
    {
        NaughtBalanceProfile profile = WeepBalance.Active;
        perDebuff = profile.AbyssGripPerDebuff;
        maxDebuffs = profile.AbyssGripMaxDebuffs;
    }
}
