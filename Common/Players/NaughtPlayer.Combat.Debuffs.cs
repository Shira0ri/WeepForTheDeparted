using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public void TryApplyTideHitDebuffs(NPC target)
    {
        if (!WeepNet.Authority)
            return;
        TryApplyWitheredRiverDebuff(target);
    }

    public void TryApplyWitheredRiverDebuff(NPC target)
    {
        if (
            target == null
            || !WeepNet.Authority
            || !HasWitheredRiver
            || !CrimsonKnotTargeting.IsDebuffTarget(target)
        )
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            return;

        var hooks = new NaughtDebuffApplier.DebuffHooks(
            static (p, a, d, dur) => AttributedNpcDebuffSystem.Apply(p, a, d, dur),
            AttributedNpcDebuffSystem.ReadRemaining,
            static (p, a, d, b, f) =>
                _ = AttributedNpcDebuffSystem.NotifyEffectiveApplication(p, a, d, b, f)
        );
        if (
            !NaughtDebuffApplier.TryApplyWitheredRiver(
                Player,
                target,
                anchor,
                ref anchorData.WitheredRiverFallbackTimer,
                WitheredRiverDebuffDuration,
                in hooks,
                out bool isFirstApply
            )
        )
            return;

        if (!Main.dedServ)
            anchorData.WitheredRiverApplyFlash = 1f;
        if (Main.netMode == NetmodeID.Server)
            WeepCueRouter.EmitTargeted(
                this,
                WeepCueId.WitheredRiverApply,
                target.Center,
                WeepCueTarget.FromNpc(anchor),
                variant: isFirstApply ? (byte)1 : (byte)0
            );
    }

    internal static void PresentWitheredRiverApplyClient(
        int casterSlot,
        Vector2 pos,
        bool isFirstApply,
        ushort targetSlot,
        uint targetGeneration
    )
    {
        if (Main.dedServ)
            return;

        if (
            targetSlot < Main.maxNPCs
            && Main.npc[targetSlot] is { active: true } npc
            && npc.TryGetGlobalNPC(out CrimsonKnotGlobalNpc anchorData)
            && (targetGeneration == 0 || anchorData.SpawnGeneration == targetGeneration)
        )
            anchorData.WitheredRiverApplyFlash = 1f;

        int owner = (uint)casterSlot < Main.maxPlayers ? casterSlot : Main.myPlayer;
        NaughtClientSync.SpawnWitheredRiverApplyBurst(owner, pos, isFirstApply);
    }

    public bool IsTrueUltimateStrike(Projectile? sourceProj) =>
        NaughtCombatMath.IsTrueUltimateStrike(
            sourceProj,
            strikeState.ActiveStrikeIsUltimate,
            HasEidolon6
        );

    public static bool IsE6InheritedUltimateStrike(Projectile? sourceProj) =>
        NaughtCombatMath.IsE6InheritedUltimateStrike(sourceProj, HasEidolon6);

    internal bool IsCurrentE6InheritedUltimateStrike(Projectile? sourceProj) =>
        NaughtCombatMath.IsCurrentE6InheritedUltimateStrike(
            sourceProj,
            HasEidolon6,
            strikeState.ActiveStrikeIsE6InheritedUlt
        );

    public float GetKarmaSeverEffectiveness(Projectile? sourceProj) =>
        NaughtCombatMath.GetKarmaSeverEffectiveness(
            sourceProj,
            strikeState.ActiveStrikeIsUltimate,
            strikeState.ActiveStrikeIsE6InheritedUlt,
            HasEidolon6
        );

    public bool IsUltimateProjectile(Projectile? proj) =>
        IsTrueUltimateStrike(proj) || IsE6InheritedUltimateStrike(proj);

    internal void SetSuppressNaughtHitModifiersForTests(bool suppress) =>
        strikeState.SuppressNaughtHitModifiers = suppress;

    public void ApplyNaughtHitModifiers(
        NPC target,
        ref NPC.HitModifiers modifiers,
        DamageClass damageType,
        Projectile? sourceProj = null,
        int baseCritChanceForNative = 0,
        bool isNaughtHit = false
    )
    {
        ArgumentNullException.ThrowIfNull(damageType);
        if (
            target == null
            || !target.active
            || NaughtCombatMath.ShouldSkipNaughtHitModifiers(
                strikeState.SuppressNaughtHitModifiers,
                TrueDamageHelper.IsDealingTrueDamage,
                target,
                damageType
            )
        )
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        NaughtCombatMath.ApplyStaticHitModifiers(ref modifiers, IsStillWaterActive);

        bool isTrueUlt = IsTrueUltimateStrike(sourceProj);
        bool isE6InheritedUlt = IsCurrentE6InheritedUltimateStrike(sourceProj);
        var allyBonuses = LegacyBladeCompatBridge.GetDomainBonuses(Player);
        bool allowDomainE4 =
            HasEidolon4
            && (isTrueUlt || isE6InheritedUlt)
            && NaughtCombatMath.AllowsDomainE4(
                GetAttackDomainEligibility(sourceProj),
                IsTargetInAnyDomainForE4(target.Center)
            );
        NaughtCombatMath.ApplyUltimateAndDomainModifiers(
            ref modifiers,
            profile,
            allyBonuses.Additive,
            allyBonuses.Ultimate,
            strikeState.IsInsideStrikeNPC,
            isTrueUlt,
            isE6InheritedUlt,
            HasEidolon4,
            allowDomainE4
        );

        bool hasWitheredRiver = isNaughtHit && CrimsonKnotGlobalNpc.HasWitheredRiverDebuff(target);
        float karmaEffectiveness = HasKarmaSever ? GetKarmaSeverEffectiveness(sourceProj) : 0f;
        bool isBossTarget =
            HasKarmaSever && karmaEffectiveness > 0f && CrimsonKnotTargeting.IsBossTarget(target);
        float externalPeel =
            hasWitheredRiver || isBossTarget
                ? Math.Max(0f, LegacyBladeCompatBridge.ConsumeIncomingPeel(target) ?? 0f)
                : 0f;
        var bypassRequest = new NaughtCombatMath.DrBypassRequest(
            profile,
            isNaughtHit,
            hasWitheredRiver,
            HasKarmaSever,
            isTrueUlt,
            isBossTarget,
            karmaEffectiveness,
            externalPeel
        );
        NaughtCombatMath.ApplyDrBypassModifiers(Player, target, ref modifiers, in bypassRequest);

        bool canApplyAbyss = isNaughtHit && HasAbyssGrip;
        bool canApplyE1Crit = NaughtCombatMath.CanApplyE1NativeCritBonus(
            damageType,
            strikeState.IsInsideStrikeNPC,
            HasEidolon1,
            baseCritChanceForNative
        );
        if (canApplyAbyss || canApplyE1Crit)
        {
            NaughtCombatMath.ApplyDebuffScaledHitModifiers(
                CrimsonKnotTargeting.CountUniqueDebuffs(target),
                ref modifiers,
                profile,
                canApplyAbyss,
                canApplyE1Crit,
                baseCritChanceForNative
            );
        }
    }
}
