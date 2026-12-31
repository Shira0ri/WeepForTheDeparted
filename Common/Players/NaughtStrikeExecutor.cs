using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Players;

internal static class NaughtStrikeExecutor
{
    internal delegate void HitModifierCallback(ref NPC.HitModifiers modifiers);

    internal struct State
    {
        public bool SuppressNaughtHitModifiers;
        public bool SuppressNaughtItemOnHit;
        public bool ActiveStrikeIsUltimate;
        public bool ActiveStrikeIsE6InheritedUlt;
        public bool IsInsideStrikeNPC;
        public bool IsPropagatingMarionette;
        public DomainEligibilityParams StrikeDomainEligibility;
        public Projectile? StrikeDomainSource;

        public DomainEligibilityParams GetAttackDomainEligibility(Projectile? source) =>
            IsInsideStrikeNPC && ReferenceEquals(source, StrikeDomainSource)
                ? StrikeDomainEligibility
                : NaughtCombatMath.GetModProjectileDomainEligibility(source?.ModProjectile);
    }

    internal readonly record struct ContextSnapshot(
        bool Ultimate,
        bool E6Inherited,
        bool Inside,
        DomainEligibilityParams Eligibility,
        Projectile? Source
    );

    internal readonly record struct StrikeRequest(
        Player Player,
        NPC Target,
        int Damage,
        int HitDirection,
        bool? Crit,
        float KnockBack,
        DamageClass DamageType,
        bool DamageVariation,
        bool ApplyHitModifiers,
        bool AllowDamageShare,
        Projectile? SourceProj,
        HitModifierCallback? ModifyHit,
        bool NoPlayerInteraction,
        bool IsUltimate,
        bool NativeProjectileHit,
        DomainEligibilityParams DomainEligibility,
        bool IsE6InheritedUlt,
        bool HasEidolon1,
        bool HasShadowMarionette
    );

    internal readonly record struct StrikeCallbacks(
        Func<Item> ResolveNaughtItem,
        Func<int> GetNaughtCritChance,
        Action<NPC, int> MarkE2CombatActivity,
        Action<NPC> TryApplyTideHitDebuffs,
        Action<NPC, int, Projectile?> TryApplyDomainShred,
        Action<NPC, int, bool> RunMarionetteDamageShare,
        Func<Projectile?, bool> IsUltimateProjectile,
        Func<Projectile?, bool> IsTrueUltimateStrike,
        Action<Projectile, Player, NPC> ApplyNativeContactEffects,
        Func<ModProjectile?, bool> IsWeepProjectile,
        Action<NPC, Player, Projectile?> TryTriggerExFollowUp
    );

    internal static ContextSnapshot EnterDomainContext(
        ref State state,
        Projectile? source,
        bool isUltimate,
        bool isE6InheritedUlt,
        DomainEligibilityParams eligibility,
        Func<Projectile?, bool> isUltimateProjectile
    )
    {
        var previous = new ContextSnapshot(
            state.ActiveStrikeIsUltimate,
            state.ActiveStrikeIsE6InheritedUlt,
            state.IsInsideStrikeNPC,
            state.StrikeDomainEligibility,
            state.StrikeDomainSource
        );
        state.StrikeDomainEligibility =
            eligibility != DomainEligibilityParams.None
                ? eligibility
                : NaughtCombatMath.GetModProjectileDomainEligibility(source?.ModProjectile);
        state.StrikeDomainSource = source;
        state.ActiveStrikeIsUltimate = isUltimate || isUltimateProjectile(source);
        state.ActiveStrikeIsE6InheritedUlt = isE6InheritedUlt;
        state.IsInsideStrikeNPC = true;
        return previous;
    }

    internal static void RestoreDomainContext(ref State state, in ContextSnapshot previous)
    {
        state.ActiveStrikeIsUltimate = previous.Ultimate;
        state.ActiveStrikeIsE6InheritedUlt = previous.E6Inherited;
        state.IsInsideStrikeNPC = previous.Inside;
        state.StrikeDomainEligibility = previous.Eligibility;
        state.StrikeDomainSource = previous.Source;
    }

    internal static int Execute(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks
    )
    {
        ContextSnapshot previous = EnterDomainContext(
            ref state,
            request.SourceProj,
            request.IsUltimate,
            request.IsE6InheritedUlt,
            request.DomainEligibility,
            callbacks.IsUltimateProjectile
        );
        bool isTrueUltForShare = callbacks.IsTrueUltimateStrike(request.SourceProj);

        int damageDone = 0;
        try
        {
            damageDone = ExecuteStrikeCore(ref state, in request, in callbacks);
        }
        finally
        {
            RestoreDomainContext(ref state, in previous);
        }

        if (
            !request.NativeProjectileHit
            && request.AllowDamageShare
            && !state.IsPropagatingMarionette
            && damageDone > 0
            && request.HasShadowMarionette
            && WeepCompatibility.IsNaughtDamageClass(request.DamageType)
        )
            callbacks.RunMarionetteDamageShare(request.Target, damageDone, isTrueUltForShare);

        return damageDone;
    }

    private static int ExecuteStrikeCore(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks
    )
    {
        NPC.HitModifiers modifiers = request.Target.GetIncomingStrikeModifiers(
            request.DamageType,
            request.HitDirection
        );
        modifiers.ArmorPenetration += request.Player.GetTotalArmorPenetration(request.DamageType);

        int critChance = ResolveStrikeModifiersAndCrit(
            ref state,
            in request,
            in callbacks,
            ref modifiers
        );
        bool resolvedCrit = request.Crit
            ?? (request.DamageType.UseStandardCritCalcs && Main.rand.Next(100) < critChance);
        if (request.Crit == true)
            modifiers.SetCrit();

        request.ModifyHit?.Invoke(ref modifiers);
        var hit = modifiers.ToHitInfo(
            request.Damage,
            resolvedCrit,
            request.KnockBack,
            request.DamageVariation,
            request.Player.luck
        );
        if (Main.netMode == NetmodeID.Server && !request.NoPlayerInteraction)
            request.Target.PlayerInteraction(request.Player.whoAmI);
        if (request.NativeProjectileHit && request.SourceProj != null)
            callbacks.ApplyNativeContactEffects(request.SourceProj, request.Player, request.Target);
        int damageDone = request.Target.StrikeNPC(
            hit,
            fromNet: false,
            noPlayerInteraction: request.NoPlayerInteraction
        );
        if (Main.netMode == NetmodeID.Server)
            NetMessage.SendStrikeNPC(request.Target, in hit);

        if (damageDone > 0)
            DispatchStrikeOnHit(ref state, in request, in callbacks, hit, damageDone);

        return damageDone;
    }

    private static int ResolveStrikeModifiersAndCrit(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks,
        ref NPC.HitModifiers modifiers
    )
    {
        bool e1Applies =
            NaughtCombatMath.CanApplyE1CritToStrike(
                request.DamageType,
                request.Crit,
                request.ApplyHitModifiers,
                request.HasEidolon1
            )
            && CrimsonKnotTargeting.CountUniqueDebuffs(request.Target) > 0;
        int e1Bonus = (int)MathF.Round(WeepBalance.Active.E1CritBonus);

        if (request.SourceProj != null)
            return ResolveProjectileStrikeCrit(
                ref state,
                in request,
                in callbacks,
                e1Applies,
                e1Bonus,
                ref modifiers
            );

        bool prevSuppress = state.SuppressNaughtHitModifiers;
        if (!request.ApplyHitModifiers)
            state.SuppressNaughtHitModifiers = true;
        try
        {
            Item naughtItem = callbacks.ResolveNaughtItem();
            ItemLoader.ModifyHitNPC(naughtItem, request.Player, request.Target, ref modifiers);
            NPCLoader.ModifyHitByItem(request.Target, request.Player, naughtItem, ref modifiers);
            PlayerLoader.ModifyHitNPCWithItem(
                request.Player,
                naughtItem,
                request.Target,
                ref modifiers
            );
        }
        finally
        {
            state.SuppressNaughtHitModifiers = prevSuppress;
        }

        return callbacks.GetNaughtCritChance() + (e1Applies ? e1Bonus : 0);
    }

    private static int ResolveProjectileStrikeCrit(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks,
        bool e1Applies,
        int e1Bonus,
        ref NPC.HitModifiers modifiers
    )
    {
        Projectile sourceProj = request.SourceProj!;
        modifiers.ArmorPenetration += sourceProj.ArmorPenetration;
        int savedCrit = sourceProj.CritChance;
        if (sourceProj.CritChance <= 0)
            sourceProj.CritChance = callbacks.GetNaughtCritChance();
        if (e1Applies)
            sourceProj.CritChance += e1Bonus;

        bool prevSuppress = state.SuppressNaughtHitModifiers;
        if (!request.ApplyHitModifiers)
            state.SuppressNaughtHitModifiers = true;
        try
        {
            ModifyProjectileStrike(
                request.Player,
                sourceProj,
                request.Target,
                callbacks.IsWeepProjectile,
                ref modifiers
            );
            return sourceProj.CritChance;
        }
        finally
        {
            state.SuppressNaughtHitModifiers = prevSuppress;
            sourceProj.CritChance = savedCrit;
        }
    }

    private static void DispatchStrikeOnHit(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        callbacks.MarkE2CombatActivity(request.Target, damageDone);

        if (
            !request.NativeProjectileHit
            && request.ApplyHitModifiers
            && WeepCompatibility.IsNaughtDamageClass(request.DamageType)
        )
            callbacks.TryApplyTideHitDebuffs(request.Target);
        if (
            !request.NativeProjectileHit
            && WeepCompatibility.IsNaughtDamageClass(request.DamageType)
        )
            callbacks.TryApplyDomainShred(request.Target, damageDone, request.SourceProj);

        if (
            WeepCompatibility.IsNaughtDamageClass(request.DamageType)
            && (
                !request.NativeProjectileHit
                || (
                    Main.netMode == NetmodeID.Server
                    && request.SourceProj?.ModProjectile
                        is not WeepBalance.ISureHitProjectile { IsExecutingSureHit: true }
                )
            )
        )
            request
                .Player.GetModPlayer<AcheronLightConePlayer>()
                .ApplyAuthoritativeNaughtFizzle(
                    request.Target,
                    hit,
                    damageDone,
                    request.SourceProj
                );

        if (request.NativeProjectileHit)
        {
            ProjectileLoader.OnHitNPC(request.SourceProj, request.Target, hit, damageDone);
            NPCLoader.OnHitByProjectile(request.Target, request.SourceProj, hit, damageDone);
            PlayerLoader.OnHitNPCWithProj(
                request.Player,
                request.SourceProj,
                request.Target,
                in hit,
                damageDone
            );
        }
        else if (request.SourceProj == null)
        {
            DispatchNullSourceItemOnHit(ref state, in request, in callbacks, hit, damageDone);
        }
        else
        {
            PlayerLoader.OnHitNPC(request.Player, request.Target, in hit, damageDone);
        }

        if (
            !request.NativeProjectileHit
            && !WeepProjectileKinds.IsNaughtExWave(request.SourceProj?.type ?? 0)
        )
            callbacks.TryTriggerExFollowUp(request.Target, request.Player, request.SourceProj);
    }

    private static void DispatchNullSourceItemOnHit(
        ref State state,
        in StrikeRequest request,
        in StrikeCallbacks callbacks,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        Item naughtItem = callbacks.ResolveNaughtItem();
        ItemLoader.OnHitNPC(naughtItem, request.Player, request.Target, hit, damageDone);
        NPCLoader.OnHitByItem(request.Target, request.Player, naughtItem, hit, damageDone);
        bool prevSuppress = state.SuppressNaughtItemOnHit;
        state.SuppressNaughtItemOnHit = true;
        try
        {
            PlayerLoader.OnHitNPCWithItem(
                request.Player,
                naughtItem,
                request.Target,
                hit,
                damageDone
            );
        }
        finally
        {
            state.SuppressNaughtItemOnHit = prevSuppress;
        }
        PlayerLoader.OnHitNPC(request.Player, request.Target, in hit, damageDone);
    }

    private static void ModifyProjectileStrike(
        Player player,
        Projectile projectile,
        NPC target,
        Func<ModProjectile?, bool> isWeepProjectile,
        ref NPC.HitModifiers modifiers
    )
    {
        if (Main.netMode != NetmodeID.Server || !isWeepProjectile(projectile.ModProjectile))
        {
            CombinedHooks.ModifyHitNPCWithProj(projectile, target, ref modifiers);
            return;
        }

        ProjectileLoader.ModifyHitNPC(projectile, target, ref modifiers);
        NPCLoader.ModifyHitByProjectile(target, projectile, ref modifiers);
        PlayerLoader.ModifyHitNPCWithProj(player, projectile, target, ref modifiers);
    }
}
