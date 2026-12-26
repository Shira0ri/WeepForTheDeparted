using System;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Tests;

internal static class NaughtAttackSpeedTests
{
    internal static void Run()
    {
        RunForProfile(WeepBalance.Vanilla, "Vanilla");
        RunForProfile(WeepBalance.Calamity, "Calamity");
    }

    private static void RunForProfile(NaughtBalanceProfile profile, string profileName)
    {
        TestLmbSwing(profile, profileName);
        TestSizeScaling(profile, profileName);
        TestFlashStep(profile, profileName);
        TestAbilityAnim(profile, profileName);
        TestNonFiniteBaseReach(profile, profileName);
    }

    private static void TestNonFiniteBaseReach(NaughtBalanceProfile profile, string profileName)
    {
        var nanSize = NaughtAttackSpeed.ComputeSizeScaling(1.50f, float.NaN, profile);
        if (
            !float.IsFinite(nanSize.ScaledReachPx)
            || !float.IsFinite(nanSize.SizeScale)
            || !float.IsFinite(nanSize.OvercapDamageMult)
        )
            throw new InvalidOperationException(
                $"[{profileName}] ComputeSizeScaling propagated NaN from non-finite baseReachPx."
            );
    }

    private static void TestLmbSwing(NaughtBalanceProfile profile, string profileName)
    {
        float belowFloor = profile.LmbSwingSpeedFloor * 0.5f;
        var slowSwing = NaughtAttackSpeed.ComputeLmbSwing(belowFloor, profile);
        AssertNear(slowSwing.AnimSpeed, profile.LmbSwingSpeedFloor, $"{profileName} LMB floor");
        AssertNear(slowSwing.OvercapDamageMult, 1.00f, $"{profileName} LMB slow overcap");

        float midSpeed = (profile.LmbSwingSpeedFloor + profile.LmbSwingSpeedCap) * 0.5f;
        var fastSwing = NaughtAttackSpeed.ComputeLmbSwing(midSpeed, profile);
        AssertNear(fastSwing.AnimSpeed, midSpeed, $"{profileName} LMB mid speed");
        AssertNear(fastSwing.OvercapDamageMult, 1.00f, $"{profileName} LMB mid overcap");

        var overcapSwing = NaughtAttackSpeed.ComputeLmbSwing(
            2f * profile.LmbSwingSpeedCap,
            profile
        );
        AssertNear(overcapSwing.AnimSpeed, profile.LmbSwingSpeedCap, $"{profileName} LMB cap");
        AssertNear(overcapSwing.OvercapDamageMult, 2.00f, $"{profileName} LMB 1:1 overcap");
    }

    private static void TestSizeScaling(NaughtBalanceProfile profile, string profileName)
    {
        const float baseReach = 150f;
        var slowSize = NaughtAttackSpeed.ComputeSizeScaling(0.70f, baseReach, profile);
        AssertNear(slowSize.SizeScale, 1.00f, $"{profileName} Size never shrinks below 1x");
        AssertNear(slowSize.ScaledReachPx, baseReach, $"{profileName} Size slow reach");
        AssertNear(slowSize.OvercapDamageMult, 1.00f, $"{profileName} Size slow overcap");

        float midScale = 1f + profile.AttackSpeedSizeFactor;
        var midSize = NaughtAttackSpeed.ComputeSizeScaling(2.00f, baseReach, profile);
        if (baseReach * midScale <= profile.MaxScaledReachPx)
        {
            AssertNear(midSize.SizeScale, midScale, $"{profileName} Size slope at 2x speed");
            AssertNear(
                midSize.ScaledReachPx,
                baseReach * midScale,
                $"{profileName} Size mid reach"
            );
            AssertNear(midSize.OvercapDamageMult, 1.00f, $"{profileName} Size mid overcap");
        }

        const float highSpeed = 5.00f;
        float capBaseReach = profile.MaxScaledReachPx * 0.5f;
        float desiredScale = 1f + (highSpeed - 1f) * profile.AttackSpeedSizeFactor;
        float desiredReach = capBaseReach * desiredScale;
        float expectedOvercap =
            desiredReach > profile.MaxScaledReachPx ? desiredReach / profile.MaxScaledReachPx : 1f;
        float expectedEffectiveScale =
            MathF.Min(desiredReach, profile.MaxScaledReachPx) / capBaseReach;
        var cappedSize = NaughtAttackSpeed.ComputeSizeScaling(highSpeed, capBaseReach, profile);
        AssertNear(
            cappedSize.ScaledReachPx,
            MathF.Min(desiredReach, profile.MaxScaledReachPx),
            $"{profileName} Size reach cap"
        );
        AssertNear(
            cappedSize.SizeScale,
            expectedEffectiveScale,
            $"{profileName} Size effective scale at cap"
        );
        AssertNear(
            cappedSize.OvercapDamageMult,
            expectedOvercap,
            $"{profileName} Size 1:1 overcap damage"
        );
    }

    private static void TestFlashStep(NaughtBalanceProfile profile, string profileName)
    {
        var baseDash = NaughtAttackSpeed.ComputeFlashStep(1.00f, 1.00f, profile);
        AssertEqual(
            baseDash.CooldownTicks,
            profile.DashCooldownTicks,
            $"{profileName} Dash base cooldown"
        );
        AssertEqual(
            baseDash.RecastCooldownTicks,
            profile.DashRecastCooldownTicks,
            $"{profileName} Dash base recast"
        );
        AssertNear(baseDash.OvercapDamageMult, 1.00f, $"{profileName} Dash base overcap");

        var capDash = NaughtAttackSpeed.ComputeFlashStep(profile.FlashStepSpeedCap, 1.00f, profile);
        AssertEqual(
            capDash.CooldownTicks,
            Math.Max(1, (int)MathF.Round(profile.DashCooldownTicks / profile.FlashStepSpeedCap)),
            $"{profileName} Dash attack-speed floor"
        );
        AssertEqual(
            capDash.RecastCooldownTicks,
            NaughtAttackSpeed.ScaleDurationTicks(
                profile.DashRecastCooldownTicks,
                profile.FlashStepSpeedCap,
                minTicks: 1
            ),
            $"{profileName} Dash cap recast"
        );
        AssertNear(capDash.OvercapDamageMult, 1.00f, $"{profileName} Dash cap overcap");

        float overcapSpeed = profile.FlashStepSpeedCap * 1.5f;
        var fleetingOvercapDash = NaughtAttackSpeed.ComputeFlashStep(
            overcapSpeed,
            profile.FleetingStepDashCdMult,
            profile
        );
        int expectedFleetingCd = Math.Max(
            1,
            (int)
                MathF.Round(
                    (profile.DashCooldownTicks / profile.FlashStepSpeedCap)
                        * profile.FleetingStepDashCdMult
                )
        );
        AssertEqual(
            fleetingOvercapDash.CooldownTicks,
            expectedFleetingCd,
            $"{profileName} Fleeting Step reduces below cap separately"
        );
        AssertNear(
            fleetingOvercapDash.OvercapDamageMult,
            1.50f,
            $"{profileName} Dash 1:1 overcap damage"
        );
    }

    private static void TestAbilityAnim(NaughtBalanceProfile profile, string profileName)
    {
        float midSpeed = (1f + profile.AbilityAnimSpeedCap) * 0.5f;
        var midAbility = NaughtAttackSpeed.ComputeAbilityAnim(midSpeed, profile);
        AssertNear(midAbility.AnimSpeed, midSpeed, $"{profileName} Ability anim mid speed");
        AssertNear(midAbility.OvercapDamageMult, 1.00f, $"{profileName} Ability anim mid overcap");

        float overcapSpeed = 2f * profile.AbilityAnimSpeedCap;
        var overcapAbility = NaughtAttackSpeed.ComputeAbilityAnim(overcapSpeed, profile);
        AssertNear(
            overcapAbility.AnimSpeed,
            profile.AbilityAnimSpeedCap,
            $"{profileName} Ability anim cap"
        );
        AssertNear(overcapAbility.OvercapDamageMult, 2.00f, $"{profileName} Ability anim overcap");

        float expectedOvercapDmg =
            (
                1f
                + MathF.Max(0f, profile.AbilityAnimSpeedCap - 1f) * profile.AbilityAttackSpeedFactor
            ) * 2.00f;
        AssertNear(
            NaughtAttackSpeed.ComputeAbilityDamageScale(overcapSpeed, profile),
            expectedOvercapDmg,
            $"{profileName} Ability damage scale with overcap"
        );

        int expectedScaled = Math.Max(12, (int)MathF.Round(34f / profile.AbilityAnimSpeedCap));
        AssertEqual(
            NaughtAttackSpeed.ScaleDurationTicks(34, profile.AbilityAnimSpeedCap, minTicks: 12),
            expectedScaled,
            $"{profileName} Scaled duration"
        );
        AssertEqual(
            NaughtAttackSpeed.ScaleDurationTicks(14, profile.AbilityAnimSpeedCap, minTicks: 12),
            12,
            $"{profileName} Scaled duration min clamp"
        );
    }

    private static void AssertNear(float actual, float expected, string label)
    {
        if (!float.IsFinite(actual) || MathF.Abs(actual - expected) > 0.001f)
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }

    private static void AssertEqual(int actual, int expected, string label)
    {
        if (actual != expected)
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }
}
