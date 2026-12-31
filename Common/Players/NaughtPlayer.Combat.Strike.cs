using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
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
        if (
            target == null
            || !target.active
            || target.friendly
            || damage <= 0
            || (target.dontTakeDamage && target.type != NPCID.TargetDummy)
            || !WeepNet.Authority
        )
            return 0;

        using var debuffSource = AttributedNpcDebuffSystem.EnterSource(Player);
        NaughtStrikeExecutor.HitModifierCallback? wrappedModifyHit =
            modifyHit == null ? null : (ref NPC.HitModifiers mods) => modifyHit(ref mods);
        var request = new NaughtStrikeExecutor.StrikeRequest(
            Player,
            target,
            damage,
            hitDirection,
            crit,
            knockBack,
            damageType ?? sourceProj?.DamageType ?? WeepCompatibility.TrueMelee,
            damageVariation,
            applyHitModifiers,
            allowDamageShare,
            sourceProj,
            wrappedModifyHit,
            noPlayerInteraction,
            isUltimate,
            nativeProjectileHit,
            domainEligibility,
            isE6InheritedUlt,
            HasEidolon1,
            HasShadowMarionette
        );
        var callbacks = new NaughtStrikeExecutor.StrikeCallbacks(
            ResolveNaughtItem,
            GetNaughtCritChance,
            MarkE2CombatActivity,
            TryApplyTideHitDebuffs,
            TryApplyDomainShred,
            RunMarionetteDamageShare,
            IsUltimateProjectile,
            IsTrueUltimateStrike,
            CasterProjectile.ApplyNativeContactEffects,
            static mp => mp != null && CasterProjectile.IsWeep(mp),
            static (t, p, s) => CrimsonKnotGlobalNpc.TryTriggerExFollowUpFromHit(t, p, s, null)
        );
        return NaughtStrikeExecutor.Execute(ref strikeState, in request, in callbacks);
    }

    public void RunMarionetteDamageShare(
        NPC sourceNpc,
        int damageDone,
        bool isTrueUltimateStrike = false
    )
    {
        if (
            strikeState.IsPropagatingMarionette
            || damageDone <= 0
            || !HasShadowMarionette
            || sourceNpc == null
            || !sourceNpc.active
        )
            return;

        strikeState.IsPropagatingMarionette = true;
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
            strikeState.IsPropagatingMarionette = false;
        }
    }
}
