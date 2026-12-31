using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Tests;

internal static class AcheronLightConeTests
{
    public static void Run()
    {
        VerifySweetSpotMinimumAndUncappedScale();
        VerifyEdgeDistanceUsesClosestHitboxPoint();
        VerifyProximityFactorCurve();
        VerifyProximityBypassRules();
        VerifyFizzleDamageMultiplierAcrossTiersAndCaps();
    }

    private static void VerifySweetSpotMinimumAndUncappedScale()
    {
        float baseRadius = 154f;
        float floored = AcheronLightConePlayer.ComputeSweetSpotRadiusPx(baseRadius, 0.4f);
        AssertNear(
            baseRadius * WeepLightConeTuning.MinWeaponScale,
            floored,
            "Weapon scale below minimum should clamp to MinWeaponScale."
        );

        float uncapped = AcheronLightConePlayer.ComputeSweetSpotRadiusPx(baseRadius, 4.25f);
        AssertNear(
            baseRadius * 4.25f,
            uncapped,
            "Weapon scale above 1x must scale upward without an upper cap."
        );
    }

    private static void VerifyEdgeDistanceUsesClosestHitboxPoint()
    {
        var largeBoss = new Rectangle(100, 100, 200, 200);
        float inside = AcheronLightConePlayer.ComputeEdgeDistancePx(
            new Vector2(150f, 150f),
            largeBoss
        );
        AssertNear(0f, inside, "Player overlapping boss hitbox should have 0 edge distance.");

        float nearEdge = AcheronLightConePlayer.ComputeEdgeDistancePx(
            new Vector2(320f, 200f),
            largeBoss
        );
        AssertNear(20f, nearEdge, "Distance must measure to closest hitbox edge, not boss center.");
    }

    private static void VerifyProximityFactorCurve()
    {
        float sweetSpot = 160f;
        AssertNear(
            1f,
            AcheronLightConePlayer.ComputeProximityFactor(0f, sweetSpot),
            "Inside sweet spot should be 100% proximity."
        );
        AssertNear(
            1f,
            AcheronLightConePlayer.ComputeProximityFactor(sweetSpot, sweetSpot),
            "Sweet spot boundary should remain 100% proximity."
        );
        AssertNear(
            0.5f,
            AcheronLightConePlayer.ComputeProximityFactor(sweetSpot * 1.5f, sweetSpot),
            "Midpoint between sweet spot and 2x cutoff should be 50% proximity."
        );
        AssertNear(
            0f,
            AcheronLightConePlayer.ComputeProximityFactor(sweetSpot * 2f, sweetSpot),
            "At 2x sweet spot cutoff proximity should reach 0%."
        );
        AssertNear(
            0f,
            AcheronLightConePlayer.ComputeProximityFactor(sweetSpot * 3f, sweetSpot),
            "Beyond 2x sweet spot cutoff proximity should remain 0%."
        );
    }

    private static void VerifyProximityBypassRules()
    {
        if (
            !AcheronLightConePlayer.ShouldBypassProjectileProximity(
                isSureHit: true,
                isCalamityTrueMeleeProjectile: false
            )
        )
            throw new InvalidOperationException("Naught Sure-Hits must always bypass proximity.");

        if (
            !AcheronLightConePlayer.ShouldBypassProjectileProximity(
                isSureHit: false,
                isCalamityTrueMeleeProjectile: true
            )
        )
            throw new InvalidOperationException(
                "Calamity True Melee projectiles must always bypass proximity."
            );

        if (
            AcheronLightConePlayer.ShouldBypassProjectileProximity(
                isSureHit: false,
                isCalamityTrueMeleeProjectile: false
            )
        )
            throw new InvalidOperationException(
                "Non-true-melee projectiles must keep proximity falloff."
            );
    }

    private static void VerifyFizzleDamageMultiplierAcrossTiersAndCaps()
    {
        // Pre-HM (tier 0): 2/4 debuffs at 100% proximity -> half tier bonus
        AssertNear(
            1f + WeepLightConeTuning.MaxFizzleFinalDamageBonus[0] * 0.5f,
            AcheronLightConePlayer.ComputeFizzleDamageMultiplier(0, 2, 1f),
            "Half debuff stacks at full proximity should yield half tier bonus."
        );

        // Hardmode (tier 1): 4/4 debuffs at 50% proximity -> half tier bonus
        AssertNear(
            1f + WeepLightConeTuning.MaxFizzleFinalDamageBonus[1] * 0.5f,
            AcheronLightConePlayer.ComputeFizzleDamageMultiplier(1, 4, 0.5f),
            "Full debuffs at half proximity should yield half tier bonus."
        );

        // Post-ML (tier 2): >4 debuffs must cap at 4
        AssertNear(
            1f + WeepLightConeTuning.MaxFizzleFinalDamageBonus[2],
            AcheronLightConePlayer.ComputeFizzleDamageMultiplier(2, 12, 1f),
            "Debuff count above cap must clamp to FizzleDebuffCap."
        );

        // Zero debuffs or zero proximity -> 1.0x
        AssertNear(
            1f,
            AcheronLightConePlayer.ComputeFizzleDamageMultiplier(2, 0, 1f),
            "Zero debuffs must produce 1.0x multiplier."
        );
        AssertNear(
            1f,
            AcheronLightConePlayer.ComputeFizzleDamageMultiplier(2, 4, 0f),
            "Zero proximity must produce 1.0x multiplier."
        );
    }

    private static void AssertNear(float expected, float actual, string message)
    {
        if (!float.IsFinite(actual) || MathF.Abs(expected - actual) > 1e-4f)
            throw new InvalidOperationException($"{message} Expected {expected}, got {actual}.");
    }
}
