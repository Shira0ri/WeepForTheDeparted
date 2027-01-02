using System;
using System.Collections.Immutable;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Pure 0-cycle combat math, item lookup, hit-modifier, and domain-eligibility helpers for NaughtPlayer.
/// Zero combat-peer SCC references.
/// </summary>
internal static class NaughtCombatMath
{
    internal static Item? FindNaughtItem(Player player)
    {
        int naughtType = WeepProjectileKinds.NaughtItemType;
        if (naughtType <= 0)
            return null;

        if (player.HeldItem != null && !player.HeldItem.IsAir && player.HeldItem.type == naughtType)
            return player.HeldItem;

        if (
            !Main.dedServ
            && player.whoAmI == Main.myPlayer
            && Main.mouseItem != null
            && !Main.mouseItem.IsAir
            && Main.mouseItem.type == naughtType
        )
            return Main.mouseItem;

        if (player.inventory != null)
        {
            for (int i = 0; i < player.inventory.Length; i++)
            {
                Item inv = player.inventory[i];
                if (inv != null && !inv.IsAir && inv.type == naughtType)
                    return inv;
            }
        }

        return null;
    }

    internal static Item ResolveNaughtItem(
        Player player,
        ref Item? lastKnownNaughtItem,
        ref Item? fallbackNaughtItem
    )
    {
        int naughtType = WeepProjectileKinds.NaughtItemType;
        Item? found = FindNaughtItem(player);
        if (found != null)
        {
            if (
                lastKnownNaughtItem == null
                || lastKnownNaughtItem.prefix != found.prefix
                || lastKnownNaughtItem.damage != found.damage
            )
                lastKnownNaughtItem = found.Clone();
            return found;
        }

        if (
            lastKnownNaughtItem != null
            && !lastKnownNaughtItem.IsAir
            && lastKnownNaughtItem.type == naughtType
        )
            return lastKnownNaughtItem;

        if (fallbackNaughtItem == null || fallbackNaughtItem.type != naughtType)
        {
            fallbackNaughtItem = new Item();
            fallbackNaughtItem.SetDefaults(naughtType);
        }
        else if (fallbackNaughtItem.damage != WeepBalance.Active.BaseSwordDamage)
        {
            fallbackNaughtItem.SetDefaults(naughtType);
        }

        return fallbackNaughtItem;
    }

    internal static int TrySelectNaughtHotbarSlot(Player player)
    {
        int naughtType = WeepProjectileKinds.NaughtItemType;
        if (naughtType > 0 && player.inventory != null)
        {
            for (int i = 0; i < 10 && i < player.inventory.Length; i++)
            {
                Item item = player.inventory[i];
                if (item != null && !item.IsAir && item.type == naughtType)
                {
                    player.selectedItem = i;
                    return i;
                }
            }
        }

        return player.selectedItem;
    }

    internal static float GetSynchronizedCloneScale(int participatingCloneCount)
    {
        if (participatingCloneCount <= 3)
            return 1f;

        float extraCap = WeepBalance.Active.SyncSoftCapClones - 3f;
        float effectiveClones =
            3f + extraCap * (1f - MathF.Exp(-(participatingCloneCount - 3f) / 4f));
        return effectiveClones / participatingCloneCount;
    }

    internal static int GetNaughtDamage(Player player, Item naughtItem, float mult = 1f)
    {
        int baseScaled = player.GetWeaponDamage(naughtItem);
        return Math.Max(1, (int)MathF.Round(baseScaled * mult));
    }

    internal static float GetExternalSizeScale(
        Player player,
        Item naughtItem,
        float odachiReachMultiplier
    )
    {
        float itemScale = player.GetAdjustedItemScale(naughtItem);
        if (!float.IsFinite(itemScale) || itemScale <= 0f)
            itemScale = 1f;
        return odachiReachMultiplier * itemScale;
    }

    internal static int GetNaughtDashDamage(
        Player player,
        Item naughtItem,
        float meleeAttackSpeed,
        float mult,
        float sizeOvercap
    )
    {
        var dashScaling = NaughtAttackSpeed.ComputeFlashStep(
            meleeAttackSpeed,
            1f,
            WeepBalance.Active
        );
        return GetNaughtDamage(
            player,
            naughtItem,
            mult * dashScaling.OvercapDamageMult * MathF.Max(1f, sizeOvercap)
        );
    }

    internal static bool RollNaughtCrit(Player player, Item naughtItem, float bonusCritChance = 0f)
    {
        DamageClass damageType = naughtItem?.DamageType ?? WeepCompatibility.TrueMelee;
        if (!damageType.UseStandardCritCalcs)
            return false;

        float totalCrit = player.GetWeaponCrit(naughtItem) + bonusCritChance;
        return Main.rand.Next(100) < totalCrit;
    }

    internal static int GetEffectiveDashCooldownTicks(
        float meleeAttackSpeed,
        bool hasFleetingStep,
        bool hasMirageWeft
    )
    {
        NaughtBalanceProfile profile = WeepBalance.Active;
        float charmMult = 1f;
        if (hasFleetingStep)
            charmMult = MathF.Min(charmMult, profile.FleetingStepDashCdMult);
        if (hasMirageWeft)
            charmMult = MathF.Min(charmMult, profile.MirageWeftDashCdMult);
        return NaughtAttackSpeed
            .ComputeFlashStep(meleeAttackSpeed, charmMult, profile)
            .CooldownTicks;
    }

    internal static int GetEffectiveDashRecastCooldownTicks(float meleeAttackSpeed) =>
        NaughtAttackSpeed
            .ComputeFlashStep(meleeAttackSpeed, 1f, WeepBalance.Active)
            .RecastCooldownTicks;

    internal static void ApplyModifyWeaponDamage(
        Item item,
        bool isThunderCoreActive,
        ref StatModifier damage
    )
    {
        if (!WeepProjectileKinds.IsNaughtItemType(item.type))
            return;

        if (isThunderCoreActive)
            damage += WeepBalance.Active.ThunderCoreBuffDamage;
        float minorTraceDamageBonus = NihilityProgression.GetActiveMinorTraceTotals().DamageBonus;
        if (minorTraceDamageBonus > 0f)
            damage += minorTraceDamageBonus;
    }

    internal static void ApplyStaticHitModifiers(
        ref NPC.HitModifiers modifiers,
        bool isStillWaterActive
    )
    {
        if (isStillWaterActive)
            modifiers.CritDamage += WeepBalance.Active.StillWaterCritDamage;
        NihilityProgression.MinorTraceTotals totals =
            NihilityProgression.GetActiveMinorTraceTotals();
        if (totals.CritDamageBonus > 0f)
            modifiers.CritDamage += totals.CritDamageBonus;
        if (totals.DefPenBonus > 0f)
            modifiers.ScalingArmorPenetration += totals.DefPenBonus;
    }

    internal static void ApplyModifyWeaponCrit(
        Item item,
        bool isStillWaterActive,
        bool isEmancipatorCritActive,
        ref float crit
    )
    {
        if (!WeepProjectileKinds.IsNaughtItemType(item.type))
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        if (isStillWaterActive)
            crit += profile.StillWaterCritChance;
        if (isEmancipatorCritActive)
            crit += profile.EmancipatorCritBonus;
    }

    internal static bool IsTrueUltimateStrike(
        Projectile? sourceProj,
        bool activeStrikeIsUltimate,
        bool hasEidolon6
    )
    {
        if (sourceProj != null)
        {
            int type = sourceProj.type;
            if (WeepProjectileKinds.HasFlag(type, WeepBalance.ProjectileKind.TrueUltimateStrike))
                return true;

            if (IsE6InheritedUltimateStrike(sourceProj, hasEidolon6))
                return false;

            if (
                activeStrikeIsUltimate
                && WeepProjectileKinds.HasFlag(type, WeepBalance.ProjectileKind.NaughtClone)
            )
                return true;

            return false;
        }

        return activeStrikeIsUltimate;
    }

    internal static bool IsE6InheritedUltimateStrike(Projectile? sourceProj, bool hasEidolon6) =>
        hasEidolon6
        && sourceProj != null
        && WeepProjectileKinds.HasFlag(
            sourceProj.type,
            WeepBalance.ProjectileKind.E6InheritedUltimateStrike
        );

    internal static bool IsCurrentE6InheritedUltimateStrike(
        Projectile? sourceProj,
        bool hasEidolon6,
        bool activeStrikeIsE6InheritedUlt
    ) =>
        IsE6InheritedUltimateStrike(sourceProj, hasEidolon6)
        || (hasEidolon6 && sourceProj == null && activeStrikeIsE6InheritedUlt);

    internal static float GetKarmaSeverEffectiveness(
        Projectile? sourceProj,
        bool activeStrikeIsUltimate,
        bool activeStrikeIsE6InheritedUlt,
        bool hasEidolon6
    )
    {
        if (IsTrueUltimateStrike(sourceProj, activeStrikeIsUltimate, hasEidolon6))
            return 1.0f;

        if (
            IsCurrentE6InheritedUltimateStrike(
                sourceProj,
                hasEidolon6,
                activeStrikeIsE6InheritedUlt
            )
        )
            return WeepBalance.Active.KarmaSeverE6Scale;

        return 0f;
    }

    private static bool CanEvaluateE1Crit(DamageClass damageType, bool hasEidolon1) =>
        hasEidolon1
        && damageType.UseStandardCritCalcs
        && WeepCompatibility.IsTrueMeleeDamageClass(damageType);

    internal static bool CanApplyE1CritToStrike(
        DamageClass damageType,
        bool? crit,
        bool applyHitModifiers,
        bool hasEidolon1
    ) => applyHitModifiers && crit == null && CanEvaluateE1Crit(damageType, hasEidolon1);

    internal static bool CanApplyE1NativeCritBonus(
        DamageClass damageType,
        bool isInsideStrikeNpc,
        bool hasEidolon1,
        int baseCritChanceForNative
    ) =>
        !isInsideStrikeNpc
        && baseCritChanceForNative < 100
        && CanEvaluateE1Crit(damageType, hasEidolon1);

    internal static void ApplyUltimateAndDomainModifiers(
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        float allyAdditive,
        float allyUltimate,
        bool isInsideStrikeNpc,
        bool isTrueUlt,
        bool isE6InheritedUlt,
        bool hasEidolon4,
        bool allowDomainE4
    )
    {
        if (isInsideStrikeNpc)
            modifiers.SourceDamage += allyAdditive;

        if (Main.netMode != NetmodeID.SinglePlayer && isTrueUlt)
            modifiers.FinalDamage *=
                profile.MultiplayerLiveUltMult + allyUltimate * profile.MultiplayerBladeUltWeight;
        else if (isTrueUlt)
            modifiers.FinalDamage *= 1f + allyUltimate;
        else if (isE6InheritedUlt)
            modifiers.FinalDamage *= 1f + allyUltimate * profile.BladeE6UltScale;

        if (hasEidolon4 && (isTrueUlt || isE6InheritedUlt) && allowDomainE4)
            modifiers.FinalDamage *= WeepBalance.E4UltimateDamageMult;
    }

    internal readonly record struct DrBypassRequest(
        NaughtBalanceProfile Profile,
        bool IsNaughtHit,
        bool HasWitheredRiver,
        bool HasKarmaSever,
        bool IsTrueUlt,
        bool IsBossTarget,
        float KarmaEffectiveness,
        float ExternalPeel
    );

    internal static void ApplyDrBypassModifiers(
        Player player,
        NPC target,
        ref NPC.HitModifiers modifiers,
        in DrBypassRequest request
    )
    {
        float witheredPeel = ApplyWitheredRiverDrBypass(
            player,
            target,
            ref modifiers,
            request.Profile,
            request.IsNaughtHit,
            request.HasWitheredRiver,
            request.ExternalPeel
        );
        ApplyKarmaSeverModifiers(
            player,
            target,
            ref modifiers,
            request.Profile,
            request.HasKarmaSever,
            request.IsTrueUlt,
            request.IsBossTarget,
            request.KarmaEffectiveness,
            request.ExternalPeel + witheredPeel
        );
    }

    internal static float ApplyWitheredRiverDrBypass(
        Player player,
        NPC target,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        bool isNaughtHit,
        bool hasWitheredRiver,
        float priorExtraBypass = 0f
    )
    {
        if (!isNaughtHit || !hasWitheredRiver)
            return 0f;

        float peel = profile.WitheredRiverDrPeel;
        WeepCompatibility.ApplyProportionalDrBypass(
            player,
            target,
            ref modifiers,
            peel,
            priorExtraBypass
        );
        return peel;
    }

    internal static void ApplyKarmaSeverModifiers(
        Player player,
        NPC target,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        bool hasKarmaSever,
        bool isTrueUlt,
        bool isBossTarget,
        float karmaEffectiveness,
        float priorPeel
    )
    {
        if (!hasKarmaSever)
            return;

        if (isTrueUlt)
            modifiers.ScalingArmorPenetration += profile.KarmaSeverUltDefPen;

        if (karmaEffectiveness <= 0f || !isBossTarget)
            return;

        WeepCompatibility.ApplyProportionalDrBypass(
            player,
            target,
            ref modifiers,
            profile.KarmaSeverBossDrPeel * karmaEffectiveness,
            priorPeel
        );
    }

    internal static bool ShouldSkipNaughtHitModifiers(
        bool suppressNaughtHitModifiers,
        bool isDealingTrueDamage,
        NPC? target,
        DamageClass damageType
    ) =>
        suppressNaughtHitModifiers
        || isDealingTrueDamage
        || target == null
        || !target.active
        || !WeepCompatibility.IsNaughtDamageClass(damageType);

    internal static float ComputeAbyssFinalDamageBonus(
        int distinctDebuffs,
        ImmutableArray<float> curve
    )
    {
        if (distinctDebuffs <= 0 || curve.IsDefaultOrEmpty)
            return 0f;

        return curve[Math.Min(distinctDebuffs, curve.Length) - 1];
    }

    internal static void ApplyDebuffScaledHitModifiers(
        int distinctDebuffs,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        bool applyAbyss,
        bool applyE1Crit,
        int baseCritChanceForNative
    )
    {
        if (applyAbyss)
        {
            float abyssBonus = ComputeAbyssFinalDamageBonus(
                distinctDebuffs,
                profile.AbyssDamageBonusByDebuffCount
            );
            if (abyssBonus > 0f)
                modifiers.FinalDamage *= 1f + abyssBonus;
        }

        if (applyE1Crit)
            ApplyE1NativeCritBonus(
                distinctDebuffs,
                ref modifiers,
                profile,
                baseCritChanceForNative
            );
    }

    internal static void ApplyE1NativeCritBonus(
        int uniqueDebuffCount,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        int baseCritChanceForNative
    )
    {
        if (uniqueDebuffCount <= 0 || baseCritChanceForNative >= 100)
            return;

        float baseCritProb = Math.Clamp(baseCritChanceForNative / 100f, 0f, 0.99f);
        float extraRollChance = Math.Min(1f, (profile.E1CritBonus / 100f) / (1f - baseCritProb));
        if (Main.rand.NextFloat() < extraRollChance)
            modifiers.SetCrit();
    }

    internal static bool AllowsDomainE4(DomainEligibilityParams eligibility, bool inside) =>
        eligibility != DomainEligibilityParams.None || inside;

    internal static DomainEligibilityParams GetModProjectileDomainEligibility(
        ModProjectile? source
    ) =>
        source is WeepBalance.IDomainEligibleProjectile eligible
            ? eligible.DomainEligibilityParams
            : DomainEligibilityParams.None;
}
