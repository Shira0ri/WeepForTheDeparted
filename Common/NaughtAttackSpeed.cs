using System;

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
        float safeSpeed = SanitizeSpeed(meleeSpeed);
        float floor = MathF.Max(0.1f, profile.LmbSwingSpeedFloor);
        float cap = MathF.Max(floor, profile.LmbSwingSpeedCap);
        float animSpeed = Math.Clamp(safeSpeed, floor, cap);
        float overcap = safeSpeed > cap ? safeSpeed / cap : 1f;
        return (animSpeed, overcap);
    }

    public static (
        float ScaledReachPx,
        float SizeScale,
        float OvercapDamageMult
    ) ComputeSizeScaling(float meleeSpeed, float baseReachPx, NaughtBalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        float safeSpeed = SanitizeSpeed(meleeSpeed);
        float safeBase = MathF.Max(1f, baseReachPx);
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
        float safeSpeed = SanitizeSpeed(meleeSpeed);
        float cap = MathF.Max(1f, profile.FlashStepSpeedCap);
        float rechargeSpeed = Math.Clamp(safeSpeed, 1f, cap);
        float safeCharmMult =
            float.IsFinite(charmCooldownMult) && charmCooldownMult > 0f ? charmCooldownMult : 1f;
        // Attack speed caps at FlashStepSpeedCap (2.0x -> 9s from 18s base); charm multipliers stack separately below 9s.
        int cooldownTicks = Math.Max(
            1,
            (int)MathF.Round((profile.DashCooldownTicks / rechargeSpeed) * safeCharmMult)
        );
        int recastTicks = Math.Max(
            1,
            (int)MathF.Round(profile.DashRecastCooldownTicks / rechargeSpeed)
        );
        float overcap = safeSpeed > cap ? safeSpeed / cap : 1f;
        return (rechargeSpeed, cooldownTicks, recastTicks, overcap);
    }

    public static (float AnimSpeed, float OvercapDamageMult) ComputeAbilityAnim(
        float meleeSpeed,
        NaughtBalanceProfile profile
    )
    {
        ArgumentNullException.ThrowIfNull(profile);
        float safeSpeed = SanitizeSpeed(meleeSpeed);
        float cap = MathF.Max(1f, profile.AbilityAnimSpeedCap);
        float animSpeed = Math.Clamp(safeSpeed, 1f, cap);
        float overcap = safeSpeed > cap ? safeSpeed / cap : 1f;
        return (animSpeed, overcap);
    }

    public static float ComputeAbilityDamageScale(float meleeSpeed, NaughtBalanceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var anim = ComputeAbilityAnim(meleeSpeed, profile);
        float baseScale =
            1f + MathF.Max(0f, anim.AnimSpeed - 1f) * profile.AbilityAttackSpeedFactor;
        return baseScale * anim.OvercapDamageMult;
    }

    public static int ScaleDurationTicks(int baseTicks, float speed, int minTicks = 1)
    {
        if (baseTicks <= 0)
            return 0;
        float safeSpeed = float.IsFinite(speed) && speed > 1f ? speed : 1f;
        return Math.Max(minTicks, (int)MathF.Round(baseTicks / safeSpeed));
    }

    private static float SanitizeSpeed(float meleeSpeed) =>
        float.IsFinite(meleeSpeed) && meleeSpeed > 0f ? meleeSpeed : 1f;
}
