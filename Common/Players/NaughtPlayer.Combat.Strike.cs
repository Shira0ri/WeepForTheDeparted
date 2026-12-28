using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    /// <summary>
    /// Unified strike helper replacing raw SimpleStrikeNPC calls for Naught abilities and charms.
    /// Defaults to WeepCompatibility.TrueMelee, runs standard tModLoader hit-modifier hooks and standard crit rolls,
    /// and prevents double-scaling or damage-share recursion.
    /// </summary>
    internal int StrikeNPC(
        NPC target,
        int damage,
        int hitDirection = 0,
        bool? crit = null,
        float knockBack = 0f,
        DamageClass? damageType = null,
        bool damageVariation = false,
        bool applyHitModifiers = true,
        bool allowDamageShare = true,
        Projectile? sourceProj = null,
        HitModifierCallback? modifyHit = null,
        bool noPlayerInteraction = false,
        bool isUltimate = false,
        bool nativeProjectileHit = false,
        DomainEligibilityParams domainEligibility = DomainEligibilityParams.None,
        bool isE6InheritedUlt = false
    )
    {
        if (target == null || !target.active || target.friendly || damage <= 0)
            return 0;

        if (target.dontTakeDamage && target.type != NPCID.TargetDummy)
            return 0;

        if (!WeepNet.Authority)
            return 0;

        damageType ??= sourceProj?.DamageType ?? WeepCompatibility.TrueMelee;

        using var debuffSource = AttributedNpcDebuffSystem.EnterSource(Player);
        var previous = EnterStrikeDomainContext(
            sourceProj,
            isUltimate,
            isE6InheritedUlt,
            domainEligibility
        );
        bool isTrueUltForShare = IsTrueUltimateStrike(sourceProj);

        int damageDone = 0;
        try
        {
            damageDone = ExecuteStrikeCore(
                target,
                damage,
                hitDirection,
                crit,
                knockBack,
                damageType,
                damageVariation,
                applyHitModifiers,
                sourceProj,
                modifyHit,
                noPlayerInteraction,
                nativeProjectileHit
            );
        }
        finally
        {
            RestoreStrikeDomainContext(previous);
        }

        if (
            !nativeProjectileHit
            && allowDamageShare
            && !isPropagatingMarionette
            && damageDone > 0
            && HasShadowMarionette
            && WeepCompatibility.IsNaughtDamageClass(damageType)
        )
            RunMarionetteDamageShare(target, damageDone, isTrueUltForShare);

        return damageDone;
    }

    private int ExecuteStrikeCore(
        NPC target,
        int damage,
        int hitDirection,
        bool? crit,
        float knockBack,
        DamageClass damageType,
        bool damageVariation,
        bool applyHitModifiers,
        Projectile? sourceProj,
        HitModifierCallback? modifyHit,
        bool noPlayerInteraction,
        bool nativeProjectileHit
    )
    {
        NPC.HitModifiers modifiers = target.GetIncomingStrikeModifiers(damageType, hitDirection);
        modifiers.ArmorPenetration += Player.GetTotalArmorPenetration(damageType);

        int critChance = ResolveStrikeModifiersAndCrit(
            target,
            damageType,
            crit,
            applyHitModifiers,
            sourceProj,
            ref modifiers
        );
        bool resolvedCrit = crit
            ?? (damageType.UseStandardCritCalcs && Main.rand.Next(100) < critChance);
        if (crit == true)
            modifiers.SetCrit();

        modifyHit?.Invoke(ref modifiers);
        var hit = modifiers.ToHitInfo(
            damage,
            resolvedCrit,
            knockBack,
            damageVariation,
            Player.luck
        );
        if (Main.netMode == NetmodeID.Server && !noPlayerInteraction)
            target.PlayerInteraction(Player.whoAmI);
        if (nativeProjectileHit && sourceProj != null)
            CasterProjectile.ApplyNativeContactEffects(sourceProj, Player, target);
        int damageDone = target.StrikeNPC(
            hit,
            fromNet: false,
            noPlayerInteraction: noPlayerInteraction
        );
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(target, in hit);

        if (damageDone > 0)
            DispatchStrikeOnHit(
                target,
                damageType,
                applyHitModifiers,
                sourceProj,
                nativeProjectileHit,
                hit,
                damageDone
            );

        return damageDone;
    }

    private int ResolveStrikeModifiersAndCrit(
        NPC target,
        DamageClass damageType,
        bool? crit,
        bool applyHitModifiers,
        Projectile? sourceProj,
        ref NPC.HitModifiers modifiers
    )
    {
        bool e1Applies = NaughtCombatMath.DoesE1CritApplyToStrike(
            applyHitModifiers
            && crit == null
            && damageType.UseStandardCritCalcs
            && HasEidolon1
            && WeepCompatibility.IsTrueMeleeDamageClass(damageType)
                ? CrimsonKnotTargeting.CountUniqueDebuffs(target)
                : 0,
            damageType,
            crit,
            applyHitModifiers,
            HasEidolon1
        );
        int e1Bonus = (int)MathF.Round(WeepBalance.Active.E1CritBonus);

        if (sourceProj != null)
            return ResolveProjectileStrikeCrit(
                sourceProj,
                target,
                applyHitModifiers,
                e1Applies,
                e1Bonus,
                ref modifiers
            );

        RunWithOptionalModifierSuppression(
            applyHitModifiers,
            ref modifiers,
            (ref NPC.HitModifiers mods) =>
            {
                Item naughtItem = ResolveNaughtItem();
                ItemLoader.ModifyHitNPC(naughtItem, Player, target, ref mods);
                NPCLoader.ModifyHitByItem(target, Player, naughtItem, ref mods);
                PlayerLoader.ModifyHitNPCWithItem(Player, naughtItem, target, ref mods);
            }
        );
        return GetNaughtCritChance() + (e1Applies ? e1Bonus : 0);
    }

    private int ResolveProjectileStrikeCrit(
        Projectile sourceProj,
        NPC target,
        bool applyHitModifiers,
        bool e1Applies,
        int e1Bonus,
        ref NPC.HitModifiers modifiers
    )
    {
        modifiers.ArmorPenetration += sourceProj.ArmorPenetration;
        int savedCrit = sourceProj.CritChance;
        if (sourceProj.CritChance <= 0)
            sourceProj.CritChance = GetNaughtCritChance();
        if (e1Applies)
            sourceProj.CritChance += e1Bonus;

        try
        {
            RunWithOptionalModifierSuppression(
                applyHitModifiers,
                ref modifiers,
                (ref NPC.HitModifiers mods) => ModifyProjectileStrike(sourceProj, target, ref mods)
            );
            return sourceProj.CritChance;
        }
        finally
        {
            sourceProj.CritChance = savedCrit;
        }
    }

    private void RunWithOptionalModifierSuppression(
        bool applyHitModifiers,
        ref NPC.HitModifiers modifiers,
        HitModifierCallback callback
    )
    {
        if (applyHitModifiers)
        {
            callback(ref modifiers);
            return;
        }

        suppressNaughtHitModifiers = true;
        try
        {
            callback(ref modifiers);
        }
        finally
        {
            suppressNaughtHitModifiers = false;
        }
    }

    private void DispatchStrikeOnHit(
        NPC target,
        DamageClass damageType,
        bool applyHitModifiers,
        Projectile? sourceProj,
        bool nativeProjectileHit,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        MarkE2CombatActivity(target, damageDone);

        if (
            !nativeProjectileHit
            && applyHitModifiers
            && WeepCompatibility.IsNaughtDamageClass(damageType)
        )
            TryApplyTideHitDebuffs(target);
        if (!nativeProjectileHit && WeepCompatibility.IsNaughtDamageClass(damageType))
            TryApplyDomainShred(target, damageDone, sourceProj);

        if (
            WeepCompatibility.IsNaughtDamageClass(damageType)
            && (
                !nativeProjectileHit
                || (
                    Main.netMode == NetmodeID.Server
                    && sourceProj?.ModProjectile
                        is not WeepBalance.ISureHitProjectile { IsExecutingSureHit: true }
                )
            )
        )
            Player
                .GetModPlayer<AcheronLightConePlayer>()
                .ApplyAuthoritativeNaughtFizzle(target, hit, damageDone, sourceProj);

        if (nativeProjectileHit)
        {
            ProjectileLoader.OnHitNPC(sourceProj, target, hit, damageDone);
            NPCLoader.OnHitByProjectile(target, sourceProj, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(Player, sourceProj, target, in hit, damageDone);
        }
        else if (sourceProj == null)
        {
            DispatchNullSourceItemOnHit(target, hit, damageDone);
        }
        else
        {
            PlayerLoader.OnHitNPC(Player, target, in hit, damageDone);
        }

        if (!nativeProjectileHit && !WeepProjectileKinds.IsNaughtExWave(sourceProj?.type ?? 0))
            CrimsonKnotGlobalNpc.TryTriggerExFollowUpFromHit(
                target,
                Player,
                sourceProj,
                item: null
            );
    }

    private void DispatchNullSourceItemOnHit(NPC target, NPC.HitInfo hit, int damageDone)
    {
        Item naughtItem = ResolveNaughtItem();
        ItemLoader.OnHitNPC(naughtItem, Player, target, hit, damageDone);
        NPCLoader.OnHitByItem(target, Player, naughtItem, hit, damageDone);
        bool prevSuppress = suppressNaughtItemOnHit;
        suppressNaughtItemOnHit = true;
        try
        {
            PlayerLoader.OnHitNPCWithItem(Player, naughtItem, target, hit, damageDone);
        }
        finally
        {
            suppressNaughtItemOnHit = prevSuppress;
        }
        PlayerLoader.OnHitNPC(Player, target, in hit, damageDone);
    }

    private void ModifyProjectileStrike(
        Projectile projectile,
        NPC target,
        ref NPC.HitModifiers modifiers
    )
    {
        if (Main.netMode != NetmodeID.Server || !CasterProjectile.IsWeep(projectile.ModProjectile))
        {
            CombinedHooks.ModifyHitNPCWithProj(projectile, target, ref modifiers);
            return;
        }

        ProjectileLoader.ModifyHitNPC(projectile, target, ref modifiers);
        NPCLoader.ModifyHitByProjectile(target, projectile, ref modifiers);
        PlayerLoader.ModifyHitNPCWithProj(Player, projectile, target, ref modifiers);
    }

    public void RunMarionetteDamageShare(
        NPC sourceNpc,
        int damageDone,
        bool isTrueUltimateStrike = false
    )
    {
        if (
            isPropagatingMarionette
            || damageDone <= 0
            || !HasShadowMarionette
            || sourceNpc == null
            || !sourceNpc.active
        )
            return;

        isPropagatingMarionette = true;
        try
        {
            CrimsonKnotGlobalNpc.PropagateMarionetteDamage(
                this,
                sourceNpc,
                damageDone,
                isTrueUltimateStrike
            );
        }
        finally
        {
            isPropagatingMarionette = false;
        }
    }
}
