using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public void TryApplyTideHitDebuffs(NPC target)
    {
        if (!WeepNet.Authority)
            return;
        TryApplyAbyssGripDebuff(target);
        TryApplyWitheredRiverDebuff(target);
    }

    public void TryApplyAbyssGripDebuff(NPC target)
    {
        if (target == null)
            return;
        if (!WeepNet.Authority || !HasAbyssGrip || !CrimsonKnotTargeting.IsDebuffTarget(target))
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        AttributedNpcDebuffSystem.Apply(
            Player,
            anchor,
            ModContent.BuffType<AbyssGripDebuff>(),
            AbyssGripDebuffDuration
        );
    }

    public void TryApplyWitheredRiverDebuff(NPC target)
    {
        if (target == null)
            return;
        if (!WeepNet.Authority || !HasWitheredRiver || !CrimsonKnotTargeting.IsDebuffTarget(target))
            return;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(target) ?? target;
        if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var anchorData))
            return;

        int debuffType = ModContent.BuffType<WitheredRiverDebuff>();
        int nativeBefore = AttributedNpcDebuffSystem.ReadRemaining(anchor, debuffType);
        int before = Math.Max(nativeBefore, anchorData.WitheredRiverFallbackTimer);
        int after = AttributedNpcDebuffSystem.Apply(
            Player,
            anchor,
            debuffType,
            WitheredRiverDebuffDuration
        );

        if (Main.netMode != NetmodeID.MultiplayerClient)
        {
            if (after > 0)
            {
                if (after >= anchorData.WitheredRiverFallbackTimer)
                    anchorData.WitheredRiverFallbackTimer = 0;
                else
                    after = anchorData.WitheredRiverFallbackTimer;
            }
            else
            {
                int duration = WitheredRiverDebuffDuration;
                if (before == 0 && CrimsonKnotTargeting.IsBossTarget(anchor))
                    duration = (int)
                        MathF.Round(duration * WeepBalance.Active.WitheredRiverBossDurationMult);

                after = Math.Max(before, duration);
                anchorData.WitheredRiverFallbackTimer = after;
                AttributedNpcDebuffSystem.NotifyEffectiveApplication(
                    Player,
                    anchor,
                    debuffType,
                    before,
                    after
                );
            }
        }

        if (after > before)
        {
            if (Main.netMode == NetmodeID.Server)
                WeepCueRouter.EmitTargeted(
                    this,
                    WeepCueId.WitheredRiverApply,
                    target.Center,
                    WeepCueTarget.FromNpc(anchor),
                    variant: before == 0 ? (byte)1 : (byte)0
                );
            if (!Main.dedServ)
            {
                anchorData.WitheredRiverApplyFlash = 1f;
                NaughtClientSync.SpawnWitheredRiverApplyBurst(
                    Player.whoAmI,
                    target.Center,
                    before == 0
                );
            }
        }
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
        NaughtCombatMath.IsTrueUltimateStrike(sourceProj, activeStrikeIsUltimate, HasEidolon6);

    public static bool IsE6InheritedUltimateStrike(Projectile? sourceProj) =>
        NaughtCombatMath.IsE6InheritedUltimateStrike(sourceProj, HasEidolon6);

    internal bool IsCurrentE6InheritedUltimateStrike(Projectile? sourceProj) =>
        NaughtCombatMath.IsCurrentE6InheritedUltimateStrike(
            sourceProj,
            HasEidolon6,
            activeStrikeIsE6InheritedUlt
        );

    public float GetKarmaSeverEffectiveness(Projectile? sourceProj) =>
        NaughtCombatMath.GetKarmaSeverEffectiveness(
            sourceProj,
            activeStrikeIsUltimate,
            activeStrikeIsE6InheritedUlt,
            HasEidolon6
        );

    public bool IsUltimateProjectile(Projectile? proj) =>
        IsTrueUltimateStrike(proj) || IsE6InheritedUltimateStrike(proj);

    public bool IsCurrentStrikeUltimate(Projectile? proj = null) =>
        IsTrueUltimateStrike(proj) || IsCurrentE6InheritedUltimateStrike(proj);

    public void ApplyNaughtHitModifiers(
        NPC target,
        ref NPC.HitModifiers modifiers,
        DamageClass damageType,
        Projectile? sourceProj = null,
        int baseCritChanceForNative = 0
    )
    {
        ArgumentNullException.ThrowIfNull(damageType);
        if (
            suppressNaughtHitModifiers
            || target == null
            || !target.active
            || !WeepCompatibility.IsNaughtDamageClass(damageType)
        )
            return;

        NaughtBalanceProfile profile = WeepBalance.Active;
        if (IsStillWaterActive)
            modifiers.CritDamage += profile.StillWaterCritDamage;

        bool isTrueUlt = IsTrueUltimateStrike(sourceProj);
        bool isE6InheritedUlt = IsCurrentE6InheritedUltimateStrike(sourceProj);
        var allyBonuses = LegacyBladeCompatBridge.GetDomainBonuses(Player);
        bool allowDomainE4 =
            HasEidolon4
            && (isTrueUlt || isE6InheritedUlt)
            && AllowsDomainE4(
                GetAttackDomainEligibility(sourceProj),
                IsTargetInAnyDomainForE4(target.Center)
            );
        NaughtCombatMath.ApplyUltimateAndDomainModifiers(
            ref modifiers,
            profile,
            allyBonuses.Additive,
            allyBonuses.Ultimate,
            isInsideStrikeNPC,
            isTrueUlt,
            isE6InheritedUlt,
            HasEidolon4,
            allowDomainE4
        );

        float karmaEffectiveness = HasKarmaSever ? GetKarmaSeverEffectiveness(sourceProj) : 0f;
        bool isBossTarget =
            HasKarmaSever && karmaEffectiveness > 0f && CrimsonKnotTargeting.IsBossTarget(target);
        float priorPeel = 0f;
        if (isBossTarget)
        {
            float witheredPeel = CrimsonKnotGlobalNpc.HasWitheredRiverDebuff(target)
                ? profile.WitheredRiverDrPeel
                : 0f;
            priorPeel = LegacyBladeCompatBridge.ConsumeIncomingPeel(target) ?? witheredPeel;
        }
        NaughtCombatMath.ApplyKarmaSeverModifiers(
            Player,
            target,
            ref modifiers,
            profile,
            HasKarmaSever,
            isTrueUlt,
            isBossTarget,
            karmaEffectiveness,
            priorPeel
        );

        int e1Debuffs =
            !isInsideStrikeNPC
            && HasEidolon1
            && WeepCompatibility.IsTrueMeleeDamageClass(damageType)
            && damageType.UseStandardCritCalcs
            && baseCritChanceForNative < 100
                ? CrimsonKnotTargeting.CountUniqueDebuffs(target)
                : 0;
        NaughtCombatMath.TryApplyE1NativeCritBonus(
            e1Debuffs,
            ref modifiers,
            damageType,
            profile,
            isInsideStrikeNPC,
            HasEidolon1,
            baseCritChanceForNative
        );
    }
}
