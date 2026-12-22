using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Tests;

internal static class KnotVisualPolicyTests
{
    internal static void Run()
    {
        VerifyStackIndependentPalette();
        VerifyBrightnessPulseDoesNotChangeScale();
        VerifySpawnResetClearsVisualFeedback();
    }

    private static void VerifyStackIndependentPalette()
    {
        if (KnotVisualPolicy.ResolveMode(false, false) != KnotVisualMode.Purple)
            throw new InvalidOperationException(
                "Unslashed knots must stay purple at every stack count."
            );
        if (KnotVisualPolicy.ResolveMode(true, false) != KnotVisualMode.Red)
            throw new InvalidOperationException("Presented ult knots must use the red state.");
        if (KnotVisualPolicy.ResolveMode(true, true) != KnotVisualMode.PrimarySlash)
            throw new InvalidOperationException(
                "Only the presented ult primary may use the slash state."
            );
        if (KnotVisualPolicy.ResolveMode(false, true) != KnotVisualMode.Purple)
            throw new InvalidOperationException(
                "A non-presented ult cannot slash or recolor a knot."
            );
        if (
            !KnotVisualPolicy.ShouldFlashPrimaryTransition(
                KnotVisualMode.Red,
                KnotVisualMode.PrimarySlash,
                presentedUltimate: true
            )
            || KnotVisualPolicy.ShouldFlashPrimaryTransition(
                KnotVisualMode.PrimarySlash,
                KnotVisualMode.Purple,
                presentedUltimate: false
            )
        )
            throw new InvalidOperationException(
                "Primary transition flash must be scoped to a presented active ult."
            );
        if (
            KnotVisualPolicy.AdvancePrimaryFlash(8, 1, presentedUltimate: false) != 0
            || KnotVisualPolicy.AdvancePrimaryFlash(8, 1, presentedUltimate: true) != 7
        )
            throw new InvalidOperationException("A cancelled ult retained its knot flash timer.");

        Color redGlow = KnotVisualPolicy.GlowColor(KnotVisualMode.Red);
        Color purpleGlow = KnotVisualPolicy.GlowColor(KnotVisualMode.Purple);
        if (redGlow.R <= redGlow.G || purpleGlow.B <= purpleGlow.R)
            throw new InvalidOperationException("Knot glow colors lost their state tint.");
        const string expectedPrimaryPath =
            "WeepForTheDeparted/Content/Projectiles/CrimsonKnotPrimarySlash";
        string selectedPrimaryPath = KnotVisualPolicy.GetTexturePath(KnotVisualMode.PrimarySlash);
        if (
            !string.Equals(selectedPrimaryPath, expectedPrimaryPath, StringComparison.Ordinal)
            || string.Equals(
                selectedPrimaryPath,
                KnotVisualPolicy.GetTexturePath(KnotVisualMode.Red),
                StringComparison.Ordinal
            )
        )
            throw new InvalidOperationException(
                "Primary slash mode must select its distinct cut-blade texture."
            );
    }

    private static void VerifyBrightnessPulseDoesNotChangeScale()
    {
        float scale = CrimsonKnotVisualTuning.DisplaySize / 62f;
        float peakPulse = KnotVisualPolicy.Pulse(
            CrimsonKnotVisualTuning.StackPulseTicks,
            CrimsonKnotVisualTuning.StackPulseTicks
        );
        float settledPulse = KnotVisualPolicy.Pulse(0, CrimsonKnotVisualTuning.StackPulseTicks);
        if (
            !float.IsFinite(peakPulse)
            || !float.IsFinite(settledPulse)
            || !float.IsFinite(scale)
            || peakPulse <= settledPulse
            || scale < 0.999f
            || scale > 1.001f
        )
            throw new InvalidOperationException(
                "Stack feedback must pulse brightness without scaling."
            );
    }

    private static void VerifySpawnResetClearsVisualFeedback()
    {
        var knot = new CrimsonKnotGlobalNpc
        {
            KnotVisualInitialized = true,
            KnotVisualLastTick = 15,
            KnotVisualStacks = 6,
            KnotPrimaryFlashTimer = 9,
            KnotStackPulseTimer = 8,
            KnotVisualState = KnotVisualMode.PrimarySlash,
        };
        knot.ResetKnotVisualState();
        if (
            knot.KnotVisualInitialized
            || knot.KnotVisualLastTick != 0
            || knot.KnotVisualStacks != 0
            || knot.KnotPrimaryFlashTimer != 0
            || knot.KnotStackPulseTimer != 0
            || knot.KnotVisualState != KnotVisualMode.Purple
        )
            throw new InvalidOperationException("NPC slot reuse retained knot visual state.");
    }
}
