using System;
using ChrysosLib;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Pure per-channel melee attack speed scaling and overcap-to-damage conversion math.
/// External size modifiers (reforges, size accessories, Eidolon reach) are applied separately and remain uncapped.
/// </summary>
public static class NaughtAttackSpeed
{
    public static (float AnimSpeed, float OvercapDamageMult) ComputeLmbSwing(
        float meleeSpeed,
        NaughtBalanceProfile profile
    )
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ChrysosAnimSpeed.ComputeCappedSpeed(
            meleeSpeed,
            profile.LmbSwingSpeedFloor,
            profile.LmbSwingSpeedCap
        );
    }

    public static (
        float ScaledReachPx,
        float SizeScale,
        float OvercapDamageMult
    ) ComputeSizeScaling(float meleeSpeed, float baseReachPx, NaughtBalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        float safeSpeed = ChrysosAnimSpeed.SanitizeSpeed(meleeSpeed);
        float safeBase = float.IsFinite(baseReachPx) ? MathF.Max(1f, baseReachPx) : 1f;
        float rawScale = 1f + MathF.Max(0f, safeSpeed - 1f) * profile.AttackSpeedSizeFactor;
        float desiredReach = safeBase * rawScale;
        float capPx = MathF.Max(safeBase, profile.MaxScaledReachPx);
        float clampedReach = MathF.Min(desiredReach, capPx);
        float effectiveScale = clampedReach / safeBase;
        float overcap = desiredReach > capPx ? desiredReach / capPx : 1f;
        return (clampedReach, effectiveScale, overcap);
    }

    public static (
        float RechargeSpeed,
        int CooldownTicks,
        int RecastCooldownTicks,
        float OvercapDamageMult
    ) ComputeFlashStep(float meleeSpeed, float charmCooldownMult, NaughtBalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var (rechargeSpeed, overcap) = ChrysosAnimSpeed.ComputeCappedSpeed(
            meleeSpeed,
            1f,
            profile.FlashStepSpeedCap
        );
        float safeCharmMult =
            float.IsFinite(charmCooldownMult) && charmCooldownMult > 0f ? charmCooldownMult : 1f;
        // Attack speed caps at FlashStepSpeedCap (2.0x -> 9s from 18s base); charm multipliers stack separately below 9s.
        int cooldownTicks = Math.Max(
            1,
            (int)MathF.Round((profile.DashCooldownTicks / rechargeSpeed) * safeCharmMult)
        );
        int recastTicks = ChrysosAnimSpeed.ScaleDurationTicks(
            profile.DashRecastCooldownTicks,
            rechargeSpeed,
            minTicks: 1
        );
        return (rechargeSpeed, cooldownTicks, recastTicks, overcap);
    }

    public static (float AnimSpeed, float OvercapDamageMult) ComputeAbilityAnim(
        float meleeSpeed,
        NaughtBalanceProfile profile
    )
    {
        ArgumentNullException.ThrowIfNull(profile);
        return ChrysosAnimSpeed.ComputeCappedSpeed(meleeSpeed, 1f, profile.AbilityAnimSpeedCap);
    }

    public static float ComputeAbilityDamageScale(float meleeSpeed, NaughtBalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var anim = ComputeAbilityAnim(meleeSpeed, profile);
        float baseScale =
            1f + MathF.Max(0f, anim.AnimSpeed - 1f) * profile.AbilityAttackSpeedFactor;
        return baseScale * anim.OvercapDamageMult;
    }

    public static int ScaleDurationTicks(int baseTicks, float speed, int minTicks = 1) =>
        ChrysosAnimSpeed.ScaleDurationTicks(baseTicks, speed, minTicks);
}
