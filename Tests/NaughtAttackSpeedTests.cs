using System;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Tests;

internal static class NaughtAttackSpeedTests
{
    internal static void Run()
    {
        NaughtBalanceProfile profile = WeepBalance.Vanilla;
        TestLmbSwing(profile);
        TestSizeScaling(profile);
        TestFlashStep(profile);
        TestAbilityAnim(profile);
        TestNonFiniteBaseReach(profile);
    }

    private static void TestNonFiniteBaseReach(NaughtBalanceProfile profile)
    {
        var nanSize = NaughtAttackSpeed.ComputeSizeScaling(1.50f, float.NaN, profile);
        if (
            !float.IsFinite(nanSize.ScaledReachPx)
            || !float.IsFinite(nanSize.SizeScale)
            || !float.IsFinite(nanSize.OvercapDamageMult)
        )
            throw new InvalidOperationException(
                "ComputeSizeScaling propagated NaN from non-finite baseReachPx."
            );
    }

    private static void TestLmbSwing(NaughtBalanceProfile profile)
    {
        var slowSwing = NaughtAttackSpeed.ComputeLmbSwing(0.40f, profile);
        AssertNear(slowSwing.AnimSpeed, 0.70f, "LMB slow floor");
        AssertNear(slowSwing.OvercapDamageMult, 1.00f, "LMB slow overcap");

        var fastSwing = NaughtAttackSpeed.ComputeLmbSwing(1.80f, profile);
        AssertNear(fastSwing.AnimSpeed, 1.80f, "LMB mid speed");
        AssertNear(fastSwing.OvercapDamageMult, 1.00f, "LMB mid overcap");

        var overcapSwing = NaughtAttackSpeed.ComputeLmbSwing(4.50f, profile);
        AssertNear(overcapSwing.AnimSpeed, 2.25f, "LMB speed cap");
        AssertNear(overcapSwing.OvercapDamageMult, 2.00f, "LMB 1:1 overcap damage");
    }

    private static void TestSizeScaling(NaughtBalanceProfile profile)
    {
        var slowSize = NaughtAttackSpeed.ComputeSizeScaling(0.70f, 150f, profile);
        AssertNear(slowSize.SizeScale, 1.00f, "Size never shrinks below 1x");
        AssertNear(slowSize.ScaledReachPx, 150f, "Size slow reach");
        AssertNear(slowSize.OvercapDamageMult, 1.00f, "Size slow overcap");

        var midSize = NaughtAttackSpeed.ComputeSizeScaling(2.00f, 150f, profile);
        AssertNear(midSize.SizeScale, 1.50f, "Size +50% slope at 2x speed");
        AssertNear(midSize.ScaledReachPx, 225f, "Size mid reach");
        AssertNear(midSize.OvercapDamageMult, 1.00f, "Size mid overcap");

        var cappedSize = NaughtAttackSpeed.ComputeSizeScaling(5.00f, 480f, profile);
        AssertNear(cappedSize.ScaledReachPx, 960f, "Size 960px cap");
        AssertNear(cappedSize.SizeScale, 2.00f, "Size effective scale at cap");
        AssertNear(cappedSize.OvercapDamageMult, 1.50f, "Size 1:1 overcap damage");
    }

    private static void TestFlashStep(NaughtBalanceProfile profile)
    {
        var baseDash = NaughtAttackSpeed.ComputeFlashStep(1.00f, 1.00f, profile);
        AssertEqual(baseDash.CooldownTicks, 1080, "Dash base cooldown");
        AssertEqual(baseDash.RecastCooldownTicks, 15, "Dash base recast");
        AssertNear(baseDash.OvercapDamageMult, 1.00f, "Dash base overcap");

        var capDash = NaughtAttackSpeed.ComputeFlashStep(2.00f, 1.00f, profile);
        AssertEqual(capDash.CooldownTicks, 540, "Dash 9s attack-speed floor");
        AssertEqual(capDash.RecastCooldownTicks, 8, "Dash 2x recast");
        AssertNear(capDash.OvercapDamageMult, 1.00f, "Dash cap overcap");

        var fleetingOvercapDash = NaughtAttackSpeed.ComputeFlashStep(
            3.00f,
            profile.FleetingStepDashCdMult,
            profile
        );
        AssertEqual(
            fleetingOvercapDash.CooldownTicks,
            (int)MathF.Round(540f * profile.FleetingStepDashCdMult),
            "Fleeting Step reduces below 9s separately"
        );
        AssertNear(fleetingOvercapDash.OvercapDamageMult, 1.50f, "Dash 1:1 overcap damage");
    }

    private static void TestAbilityAnim(NaughtBalanceProfile profile)
    {
        var midAbility = NaughtAttackSpeed.ComputeAbilityAnim(1.50f, profile);
        AssertNear(midAbility.AnimSpeed, 1.50f, "Ability anim mid speed");
        AssertNear(midAbility.OvercapDamageMult, 1.00f, "Ability anim mid overcap");

        var overcapAbility = NaughtAttackSpeed.ComputeAbilityAnim(3.50f, profile);
        AssertNear(overcapAbility.AnimSpeed, 1.75f, "Ability anim cap");
        AssertNear(overcapAbility.OvercapDamageMult, 2.00f, "Ability anim 1:1 overcap");

        float expectedOvercapDmg = (1f + 0.75f * profile.AbilityAttackSpeedFactor) * 2.00f;
        AssertNear(
            NaughtAttackSpeed.ComputeAbilityDamageScale(3.50f, profile),
            expectedOvercapDmg,
            "Ability damage scale with overcap"
        );

        AssertEqual(
            NaughtAttackSpeed.ScaleDurationTicks(34, 1.75f, minTicks: 12),
            19,
            "Scaled duration"
        );
        AssertEqual(
            NaughtAttackSpeed.ScaleDurationTicks(14, 1.75f, minTicks: 12),
            12,
            "Scaled duration min clamp"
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
