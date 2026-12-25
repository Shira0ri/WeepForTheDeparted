using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Terraria-native runtime logic for Along the Passing Shore (Steerer).
/// Operates on Melee damage, Crits, weapon scale, hitbox-edge proximity, and standard NPC debuffs,
/// with full effectiveness on direct melee swings, Calamity True Melee projectiles, and Naught Sure-Hits.
/// </summary>
public class AcheronLightConePlayer : ModPlayer
{
    public bool Equipped { get; set; }
    public float LastWeaponScale { get; private set; } = 1f;
    public float LastSweetSpotRadiusPx { get; private set; } =
        WeepBalance.Vanilla.ComboBaseReachPx[^1]
        + WeepLightConeTuning.SweetSpotBonusOverBaseReachPx;

    public override void ResetEffects()
    {
        Equipped = false;
    }

    public override void PostUpdateRunSpeeds()
    {
        if (Player.whoAmI != Main.myPlayer)
            return;

        float scale = ComputeWeaponScale(Player);
        LastWeaponScale = scale;
        LastSweetSpotRadiusPx = ComputeSweetSpotRadiusPx(
            WeepLightConeTuning.GetBaseSweetSpotRadiusPx(),
            scale
        );
    }

    public override void ModifyHitNPCWithItem(Item item, NPC target, ref NPC.HitModifiers modifiers)
    {
        ApplyFizzleDamageBonus(target, ref modifiers, bypassProximity: true);
    }

    public override void ModifyHitNPCWithProj(
        Projectile proj,
        NPC target,
        ref NPC.HitModifiers modifiers
    )
    {
        ApplyFizzleDamageBonus(
            target,
            ref modifiers,
            bypassProximity: ShouldBypassProximityForProjectile(proj)
        );
    }

    public override void OnHitNPCWithItem(Item item, NPC target, NPC.HitInfo hit, int damageDone)
    {
        TryApplyMirageFizzle(target, hit, damageDone, bypassProximity: true);
    }

    public override void OnHitNPCWithProj(
        Projectile proj,
        NPC target,
        NPC.HitInfo hit,
        int damageDone
    )
    {
        TryApplyMirageFizzle(
            target,
            hit,
            damageDone,
            bypassProximity: ShouldBypassProximityForProjectile(proj),
            authoritative: WeepNet.Authority
                && proj?.ModProjectile is NaughtHeldSwing { IsExecutingSureHit: true }
        );
    }

    private void ApplyFizzleDamageBonus(
        NPC target,
        ref NPC.HitModifiers modifiers,
        bool bypassProximity
    )
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!Equipped || TrueDamageHelper.IsDealingTrueDamage)
            return;

        if (modifiers.DamageType == null || !modifiers.DamageType.CountsAsClass(DamageClass.Melee))
            return;

        int tier = WeepLightConeTuning.CurrentTierIndex;

        int fizzleType = ModContent.BuffType<MirageFizzleDebuff>();
        if (!HasDebuffOnTargetOrHead(target, fizzleType))
            return;

        int distinctDebuffs = CountDistinctDebuffs(target);
        float proximity = 1f;
        if (!bypassProximity)
        {
            float sweetSpot = ComputeSweetSpotRadiusPx(
                WeepLightConeTuning.GetBaseSweetSpotRadiusPx(),
                ComputeWeaponScale(Player)
            );
            float edgeDist = ComputeEdgeDistancePx(Player.Center, target.Hitbox);
            proximity = ComputeProximityFactor(edgeDist, sweetSpot);
        }

        float mult = ComputeFizzleDamageMultiplier(tier, distinctDebuffs, proximity);
        if (mult > 1f)
            modifiers.FinalDamage *= mult;
    }

    private void TryApplyMirageFizzle(
        NPC target,
        NPC.HitInfo hit,
        int damageDone,
        bool bypassProximity,
        bool authoritative = false
    )
    {
        ArgumentNullException.ThrowIfNull(target);
        if (
            (!authoritative && Player.whoAmI != Main.myPlayer)
            || !Equipped
            || TrueDamageHelper.IsDealingTrueDamage
            || !hit.Crit
            || damageDone <= 0
        )
            return;

        if (hit.DamageType == null || !hit.DamageType.CountsAsClass(DamageClass.Melee))
            return;

        if (!bypassProximity)
        {
            float sweetSpot = ComputeSweetSpotRadiusPx(
                WeepLightConeTuning.GetBaseSweetSpotRadiusPx(),
                ComputeWeaponScale(Player)
            );
            if (ComputeEdgeDistancePx(Player.Center, target.Hitbox) > sweetSpot)
                return;
        }

        ChrysosCombatHelper.ApplyDebuffToHead(
            target,
            ModContent.BuffType<MirageFizzleDebuff>(),
            WeepLightConeTuning.FizzleDurationTicks
        );
    }

    internal void ApplyAuthoritativeNaughtFizzle(
        NPC target,
        NPC.HitInfo hit,
        int damageDone,
        Projectile? source
    ) =>
        TryApplyMirageFizzle(
            target,
            hit,
            damageDone,
            bypassProximity: source == null || ShouldBypassProximityForProjectile(source),
            authoritative: true
        );

    internal static bool ShouldBypassProjectileProximity(
        bool isSureHit,
        bool isCalamityTrueMeleeProjectile
    ) => isSureHit || isCalamityTrueMeleeProjectile;

    private static bool ShouldBypassProximityForProjectile(Projectile proj)
    {
        if (proj == null)
            return false;

        bool isSureHit = proj.ModProjectile is NaughtHeldSwing { IsExecutingSureHit: true };
        bool isCalamityTrueMelee =
            WeepCompatibility.HasCalamity
            && WeepCompatibility.IsTrueMeleeDamageClass(proj.DamageType);
        return ShouldBypassProjectileProximity(isSureHit, isCalamityTrueMelee);
    }

    internal static float ComputeWeaponScale(Player player)
    {
        Item? held = player.HeldItem;
        if (
            held == null
            || held.IsAir
            || held.DamageType == null
            || !held.DamageType.CountsAsClass(DamageClass.Melee)
        )
            return 1f;

        float rawScale = player.GetAdjustedItemScale(held);
        return float.IsFinite(rawScale)
            ? MathF.Max(WeepLightConeTuning.MinWeaponScale, rawScale)
            : 1f;
    }

    internal static float ComputeSweetSpotRadiusPx(float baseRadiusPx, float rawWeaponScale)
    {
        float safeBase = float.IsFinite(baseRadiusPx) ? MathF.Max(1f, baseRadiusPx) : 1f;
        float safeRawScale = float.IsFinite(rawWeaponScale) ? rawWeaponScale : 1f;
        float effectiveScale = MathF.Max(WeepLightConeTuning.MinWeaponScale, safeRawScale);
        return safeBase * effectiveScale;
    }

    internal static float ComputeEdgeDistancePx(Vector2 playerCenter, Rectangle targetHitbox)
    {
        Vector2 closest = targetHitbox.ClosestPointInRect(playerCenter);
        return Vector2.Distance(playerCenter, closest);
    }

    internal static float ComputeProximityFactor(float edgeDistancePx, float sweetSpotRadiusPx)
    {
        if (
            !float.IsFinite(edgeDistancePx)
            || !float.IsFinite(sweetSpotRadiusPx)
            || sweetSpotRadiusPx <= 0f
        )
            return 0f;
        if (edgeDistancePx <= sweetSpotRadiusPx)
            return 1f;

        float outerRadius = sweetSpotRadiusPx * WeepLightConeTuning.OuterFalloffMultiplier;
        if (edgeDistancePx >= outerRadius)
            return 0f;

        return Math.Clamp(
            1f - ((edgeDistancePx - sweetSpotRadiusPx) / (outerRadius - sweetSpotRadiusPx)),
            0f,
            1f
        );
    }

    internal static float ComputeFizzleDamageMultiplier(
        int tierIndex,
        int distinctDebuffs,
        float proximityFactor
    )
    {
        int clampedTier = WeepLightConeTuning.ClampTierIndex(tierIndex);
        int clampedDebuffs = Math.Clamp(distinctDebuffs, 0, WeepLightConeTuning.FizzleDebuffCap);
        float debuffFraction = clampedDebuffs / (float)WeepLightConeTuning.FizzleDebuffCap;
        float clampedProximity = Math.Clamp(proximityFactor, 0f, 1f);
        float bonus =
            WeepLightConeTuning.MaxFizzleFinalDamageBonus[clampedTier]
            * debuffFraction
            * clampedProximity;
        return 1f + bonus;
    }

    private static bool HasDebuffOnTargetOrHead(NPC target, int buffType)
    {
        if (target.HasBuff(buffType))
            return true;

        if (
            target.realLife >= 0
            && target.realLife < Main.maxNPCs
            && target.realLife != target.whoAmI
        )
        {
            NPC head = Main.npc[target.realLife];
            if (head.active && head.HasBuff(buffType))
                return true;
        }

        return false;
    }

    private static int CountDistinctDebuffs(NPC target)
    {
        Span<int> seen = stackalloc int[NPC.maxBuffs * 2];
        int count = 0;

        CollectDebuffsFromNpc(target, seen, ref count);
        if (
            target.realLife >= 0
            && target.realLife < Main.maxNPCs
            && target.realLife != target.whoAmI
        )
        {
            NPC head = Main.npc[target.realLife];
            if (head.active)
                CollectDebuffsFromNpc(head, seen, ref count);
        }

        return count;
    }

    private static void CollectDebuffsFromNpc(NPC npc, Span<int> seen, ref int count)
    {
        for (int i = 0; i < NPC.maxBuffs; i++)
        {
            int buffType = npc.buffType[i];
            if (
                buffType <= 0
                || buffType >= Main.debuff.Length
                || npc.buffTime[i] <= 0
                || !Main.debuff[buffType]
            )
                continue;

            bool alreadySeen = false;
            for (int j = 0; j < count; j++)
            {
                if (seen[j] == buffType)
                {
                    alreadySeen = true;
                    break;
                }
            }

            if (!alreadySeen && count < seen.Length)
                seen[count++] = buffType;
        }
    }
}
