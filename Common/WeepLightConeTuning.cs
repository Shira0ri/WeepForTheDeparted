using System;
using System.Collections.Immutable;
using ChrysosLib;

namespace WeepForTheDeparted.Common;

/// <summary>
/// Single source of truth for the Along the Passing Shore Light Cone tuning.
/// Scales across Pre-Hardmode (0), Hardmode (1), and Post-Moon Lord (2).
/// </summary>
internal static class WeepLightConeTuning
{
    internal static readonly float[] PassiveMeleeDamageBonus = [0.08f, 0.12f, 0.16f];

    internal static readonly float[] PassiveCritChanceBonus = [3f, 4f, 5f];

    internal static readonly float[] MaxFizzleFinalDamageBonus = [0.11f, 0.12f, 0.13f];

    internal const int FizzleDebuffCap = 4;
    internal const int FizzleDurationTicks = 9 * 60;
    internal const float SweetSpotBonusOverBaseReachPx = 25f;
    internal const float MinWeaponScale = 0.85f;
    internal const float OuterFalloffMultiplier = 2f;

    internal const int RecipeSilk = 10;
    internal const int RecipeFallenStars = 5;
    internal const int RecipeIronBars = 8;
    internal const int RecipeRubies = 1;

    internal static int ClampTierIndex(int tierIndex) =>
        Math.Clamp(tierIndex, 0, MaxFizzleFinalDamageBonus.Length - 1);

    internal static int CurrentTierIndex => ClampTierIndex(ChrysosLedgerSystem.LightConeTierIndex);

    internal static float GetBaseSweetSpotRadiusPx()
    {
        ImmutableArray<float> reaches = WeepBalance.Active.ComboBaseReachPx;
        float maxBaseReach = reaches.Length > 0 ? reaches[^1] : 129f;
        return maxBaseReach + SweetSpotBonusOverBaseReachPx;
    }
}
