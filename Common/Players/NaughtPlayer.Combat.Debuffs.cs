using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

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
        if (!WeepNet.Authority || !HasAbyssGrip || !CrimsonKnotGlobalNpc.IsDebuffTarget(target))
            return;

        NPC anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target;
        AttributedNpcDebuffSystem.Apply(
            Player,
            anchor,
            ModContent.BuffType<AbyssGripDebuff>(),
            AbyssGripDebuffDuration
        );
    }

    public void TryApplyWitheredRiverDebuff(NPC target)
    {
        if (!WeepNet.Authority || !HasWitheredRiver || !CrimsonKnotGlobalNpc.IsDebuffTarget(target))
            return;

        NPC anchor = CrimsonKnotGlobalNpc.ResolveKnotAnchor(target) ?? target;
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
                // The native slot takes over when it can represent the full remaining duration.
                if (after >= anchorData.WitheredRiverFallbackTimer)
                    anchorData.WitheredRiverFallbackTimer = 0;
                else
                    after = anchorData.WitheredRiverFallbackTimer;
            }
            else
            {
                int duration = WitheredRiverDebuffDuration;
                if (before == 0 && CrimsonKnotGlobalNpc.IsBossTarget(anchor))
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
                WeepCueRouter.Emit(
                    this,
                    WeepCueId.WitheredRiverApply,
                    target.Center,
                    variant: before == 0 ? (byte)1 : (byte)0,
                    target: (ushort)anchor.whoAmI,
                    targetGeneration: anchorData.SpawnGeneration
                );
            if (!Main.dedServ)
            {
                anchorData.WitheredRiverApplyFlash = 1f;
                SpawnWitheredRiverApplyBurst(Player.whoAmI, target.Center, before == 0);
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
        {
            anchorData.WitheredRiverApplyFlash = 1f;
        }

        int owner = (uint)casterSlot < Main.maxPlayers ? casterSlot : Main.myPlayer;
        SpawnWitheredRiverApplyBurst(owner, pos, isFirstApply);
    }

    private static void SpawnWitheredRiverApplyBurst(int owner, Vector2 center, bool isFirstApply)
    {
        int sparkCount = isFirstApply ? 9 : 5;
        for (int i = 0; i < sparkCount; i++)
        {
            Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f) + new Vector2(0f, 0.8f);
            Color col = i % 3 == 0 ? new Color(215, 195, 200) : new Color(215, 32, 60);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                owner,
                center,
                vel,
                col,
                isFirstApply ? 0.85f : 0.70f
            );
        }

        int petalCount = isFirstApply ? 3 : 1;
        for (int p = 0; p < petalCount; p++)
        {
            Vector2 pVel = Main.rand.NextVector2Circular(2.6f, 2.2f) + Vector2.UnitY * 0.9f;
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                owner,
                center,
                pVel,
                new Color(185, 32, 54, 215),
                0.78f
            );
        }
    }

    public bool IsTrueUltimateStrike(Projectile? sourceProj)
    {
        if (sourceProj != null)
        {
            int type = sourceProj.type;
            if (
                type == ModContent.ProjectileType<SlashedDreamUltimate>()
                || type == ModContent.ProjectileType<ThunderCoreBolt>()
                || type == ModContent.ProjectileType<BloodBlossomNeedle>()
                || type == ModContent.ProjectileType<VoidFissure>()
                || type == ModContent.ProjectileType<NaughtExWave>()
            )
            {
                return true;
            }

            if (IsE6InheritedUltimateStrike(sourceProj))
                return false;

            if (activeStrikeIsUltimate && type == ModContent.ProjectileType<NaughtClone>())
                return true;

            return false;
        }

        return activeStrikeIsUltimate;
    }

    public static bool IsE6InheritedUltimateStrike(Projectile? sourceProj)
    {
        if (!HasEidolon6 || sourceProj == null)
            return false;

        int type = sourceProj.type;
        return type == ModContent.ProjectileType<NaughtHeldSwing>()
            || type == ModContent.ProjectileType<NaughtSlashVisual>()
            || type == ModContent.ProjectileType<NaughtCycleSlash>()
            || type == ModContent.ProjectileType<OctoboltCrossRift>();
    }

    internal bool IsCurrentE6InheritedUltimateStrike(Projectile? sourceProj) =>
        IsE6InheritedUltimateStrike(sourceProj)
        || (HasEidolon6 && sourceProj == null && activeStrikeIsE6InheritedUlt);

    public float GetKarmaSeverEffectiveness(Projectile? sourceProj)
    {
        if (IsTrueUltimateStrike(sourceProj))
            return 1.0f;

        if (IsCurrentE6InheritedUltimateStrike(sourceProj))
            return WeepBalance.Active.KarmaSeverE6Scale;

        return 0f;
    }

    public bool IsUltimateProjectile(Projectile? proj) =>
        IsTrueUltimateStrike(proj) || IsE6InheritedUltimateStrike(proj);

    public bool IsCurrentStrikeUltimate(Projectile? proj = null) =>
        IsTrueUltimateStrike(proj) || IsCurrentE6InheritedUltimateStrike(proj);

    /// <summary>
    /// Central hit-time modifier choke point for Naught attacks (StillWater, E1, E4, and KarmaSever DR bypass / def pen).
    /// Invoked once by standard item/projectile ModifyHit hooks and once by StrikeNPC.
    /// </summary>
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
        ApplyUltimateAndDomainModifiers(
            target,
            ref modifiers,
            profile,
            isTrueUlt,
            isE6InheritedUlt,
            sourceProj
        );
        ApplyKarmaSeverModifiers(target, ref modifiers, profile, sourceProj, isTrueUlt);
        TryApplyE1NativeCritBonus(
            target,
            ref modifiers,
            damageType,
            profile,
            baseCritChanceForNative
        );
    }

    private void ApplyUltimateAndDomainModifiers(
        NPC target,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        bool isTrueUlt,
        bool isE6InheritedUlt,
        Projectile? sourceProj
    )
    {
        var allyBonuses = LegacyBladeCompatBridge.GetDomainBonuses(Player);
        if (isInsideStrikeNPC)
            modifiers.SourceDamage += allyBonuses.Additive;

        if (Main.netMode != NetmodeID.SinglePlayer && isTrueUlt)
            modifiers.FinalDamage *=
                profile.MultiplayerLiveUltMult
                + allyBonuses.Ultimate * profile.MultiplayerBladeUltWeight;
        else if (isTrueUlt)
            modifiers.FinalDamage *= 1f + allyBonuses.Ultimate;
        else if (isE6InheritedUlt)
            modifiers.FinalDamage *= 1f + allyBonuses.Ultimate * profile.BladeE6UltScale;

        if (
            HasEidolon4
            && (isTrueUlt || isE6InheritedUlt)
            && AllowsDomainE4(
                GetAttackDomainEligibility(sourceProj),
                IsTargetInAnyDomainForE4(target.Center)
            )
        )
            modifiers.FinalDamage *= WeepBalance.E4UltimateDamageMult;
    }

    private void ApplyKarmaSeverModifiers(
        NPC target,
        ref NPC.HitModifiers modifiers,
        NaughtBalanceProfile profile,
        Projectile? sourceProj,
        bool isTrueUlt
    )
    {
        if (!HasKarmaSever)
            return;

        if (isTrueUlt)
            modifiers.ScalingArmorPenetration += profile.KarmaSeverUltDefPen;

        float karmaEffectiveness = GetKarmaSeverEffectiveness(sourceProj);
        if (karmaEffectiveness <= 0f || !CrimsonKnotGlobalNpc.IsBossTarget(target))
            return;

        float witheredPeel = CrimsonKnotGlobalNpc.HasWitheredRiverDebuff(target)
            ? profile.WitheredRiverDrPeel
            : 0f;
        float priorPeel = LegacyBladeCompatBridge.ConsumeIncomingPeel(target) ?? witheredPeel;
        WeepCompatibility.ApplyProportionalDrBypass(
            Player,
            target,
            ref modifiers,
            profile.KarmaSeverBossDrPeel * karmaEffectiveness,
            priorPeel
        );
    }

    private void TryApplyE1NativeCritBonus(
        NPC target,
        ref NPC.HitModifiers modifiers,
        DamageClass damageType,
        NaughtBalanceProfile profile,
        int baseCritChanceForNative
    )
    {
        if (
            isInsideStrikeNPC
            || !HasEidolon1
            || !WeepCompatibility.IsTrueMeleeDamageClass(damageType)
            || CrimsonKnotGlobalNpc.CountUniqueDebuffs(target) <= 0
            || !damageType.UseStandardCritCalcs
            || baseCritChanceForNative >= 100
        )
            return;

        float baseCritProb = Math.Clamp(baseCritChanceForNative / 100f, 0f, 0.99f);
        float extraRollChance = Math.Min(1f, (profile.E1CritBonus / 100f) / (1f - baseCritProb));
        if (Main.rand.NextFloat() < extraRollChance)
            modifiers.SetCrit();
    }
}
