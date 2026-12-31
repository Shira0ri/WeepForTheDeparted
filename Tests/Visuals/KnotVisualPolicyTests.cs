using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class KnotVisualPolicyTests
{
    internal static void Run()
    {
        VerifyStackIndependentPalette();
        VerifyUltParticlePalette();
        VerifyBrightnessPulseDoesNotChangeScale();
        VerifySpawnResetClearsVisualFeedback();
        VerifyFlowerAnchorAndHaloMath();
        VerifyWitheredRiverApplyFlashPolicy();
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

    private static void VerifyUltParticlePalette()
    {
        Color normalDust = KnotVisualPolicy.ResolveAmbientDustColor(presentedUltimate: false);
        Color ultDust = KnotVisualPolicy.ResolveAmbientDustColor(presentedUltimate: true);
        if (normalDust != default || ultDust.R <= ultDust.B || ultDust.R <= ultDust.G)
            throw new InvalidOperationException(
                "Ambient knot dust must stay default outside ult and switch to crimson during ult."
            );

        Color normalVioletSpark = KnotVisualPolicy.ResolveGainSparkColor(
            presentedUltimate: false,
            usePrimaryTone: true
        );
        Color normalAccentSpark = KnotVisualPolicy.ResolveGainSparkColor(
            presentedUltimate: false,
            usePrimaryTone: false
        );
        Color ultPrimarySpark = KnotVisualPolicy.ResolveGainSparkColor(
            presentedUltimate: true,
            usePrimaryTone: true
        );
        Color ultAccentSpark = KnotVisualPolicy.ResolveGainSparkColor(
            presentedUltimate: true,
            usePrimaryTone: false
        );
        if (
            normalVioletSpark.B <= normalVioletSpark.R
            || normalAccentSpark.B <= normalAccentSpark.R
            || ultPrimarySpark.R <= ultPrimarySpark.B
            || ultAccentSpark.R <= ultAccentSpark.B
        )
            throw new InvalidOperationException(
                "Knot gain sparks must stay violet outside ult and crimson during presented ult."
            );

        Color normalPetal = KnotVisualPolicy.ResolveGainPetalColor(presentedUltimate: false);
        Color ultPetal = KnotVisualPolicy.ResolveGainPetalColor(presentedUltimate: true);
        if (normalPetal.B <= normalPetal.R || ultPetal.R <= ultPetal.B)
            throw new InvalidOperationException(
                "Knot gain petals must stay violet outside ult and crimson during presented ult."
            );

        Color normalBeamOuter = KnotVisualPolicy.ResolveTransferBeamOuterGlowColor(
            presentedUltimate: false
        );
        Color ultBeamOuter = KnotVisualPolicy.ResolveTransferBeamOuterGlowColor(
            presentedUltimate: true
        );
        Color normalBeamInner = KnotVisualPolicy.ResolveTransferBeamInnerColor(
            presentedUltimate: false
        );
        Color ultBeamInner = KnotVisualPolicy.ResolveTransferBeamInnerColor(
            presentedUltimate: true
        );
        if (
            normalBeamOuter.B <= normalBeamOuter.R
            || ultBeamOuter.R <= ultBeamOuter.B
            || normalBeamInner.B <= normalBeamInner.R
            || ultBeamInner.R <= ultBeamInner.B
        )
            throw new InvalidOperationException(
                "Transfer beam glow and inner line must stay violet outside ult and crimson during presented ult."
            );
    }

    private static void VerifyBrightnessPulseDoesNotChangeScale()
    {
        float radius = KnotVisualPolicy.ComputeVisualRadius(isBoss: false);
        float peakPulse = KnotVisualPolicy.Pulse(
            CrimsonKnotVisualTuning.StackPulseTicks,
            CrimsonKnotVisualTuning.StackPulseTicks
        );
        float settledPulse = KnotVisualPolicy.Pulse(0, CrimsonKnotVisualTuning.StackPulseTicks);
        if (
            !float.IsFinite(peakPulse)
            || !float.IsFinite(settledPulse)
            || !float.IsFinite(CrimsonKnotVisualTuning.DisplaySize)
            || CrimsonKnotVisualTuning.DisplaySize <= 0f
            || !float.IsFinite(radius)
            || radius <= 0f
            || peakPulse <= settledPulse
        )
            throw new InvalidOperationException(
                "Stack feedback must pulse brightness with finite positive display size."
            );
    }

    private static void VerifySpawnResetClearsVisualFeedback()
    {
        var knot = new CrimsonKnotGlobalNpc();
        knot.KnotVisual.Initialized = true;
        knot.KnotVisual.LastTick = 15;
        knot.KnotVisual.Stacks = 6;
        knot.KnotVisual.PrimaryFlashTimer = 9;
        knot.KnotVisual.StackPulseTimer = 8;
        knot.KnotVisual.State = KnotVisualMode.PrimarySlash;
        knot.KnotVisual.Reset();
        if (
            knot.KnotVisual.Initialized
            || knot.KnotVisual.LastTick != 0
            || knot.KnotVisual.Stacks != 0
            || knot.KnotVisual.PrimaryFlashTimer != 0
            || knot.KnotVisual.StackPulseTimer != 0
            || knot.KnotVisual.State != KnotVisualMode.Purple
        )
            throw new InvalidOperationException("NPC slot reuse retained knot visual state.");
    }

    private static void VerifyFlowerAnchorAndHaloMath()
    {
        float expectedSmallY = 300f - (40 * 0.5f + CrimsonKnotVisualTuning.VerticalClearance);
        Vector2 smallNpcPos = KnotVisualPolicy.ComputeUnclampedWorldPosition(
            new Vector2(200f, 300f),
            40
        );
        if (
            MathF.Abs(smallNpcPos.X - 200f) > 0.001f
            || MathF.Abs(smallNpcPos.Y - expectedSmallY) > 0.001f
        )
            throw new InvalidOperationException("Small NPC knot position offset mismatch.");

        Vector2 tallNpcPos = KnotVisualPolicy.ComputeUnclampedWorldPosition(
            new Vector2(200f, 300f),
            400
        );
        float expectedTallY =
            300f
            - (
                CrimsonKnotVisualTuning.MaxHalfHeightOffset
                + CrimsonKnotVisualTuning.VerticalClearance
            );
        if (
            MathF.Abs(tallNpcPos.X - 200f) > 0.001f
            || MathF.Abs(tallNpcPos.Y - expectedTallY) > 0.001f
        )
            throw new InvalidOperationException("Tall NPC knot offset must cap half-height.");

        Vector2 clamped = KnotVisualPolicy.ClampBossDrawPosition(
            new Vector2(-50f, 9999f),
            1920,
            1080
        );
        if (
            MathF.Abs(clamped.X - CrimsonKnotVisualTuning.BossScreenMarginX) > 0.001f
            || MathF.Abs(clamped.Y - (1080f - CrimsonKnotVisualTuning.BossScreenMarginY)) > 0.001f
        )
            throw new InvalidOperationException("Boss knot draw position clamp mismatch.");

        int narrowW = (int)(CrimsonKnotVisualTuning.BossScreenMarginX * 2f);
        int narrowH = (int)(CrimsonKnotVisualTuning.BossScreenMarginY * 2f) - 4;
        Vector2 narrowClamped = KnotVisualPolicy.ClampBossDrawPosition(
            new Vector2(-10f, 999f),
            narrowW,
            narrowH
        );
        if (
            MathF.Abs(narrowClamped.X - narrowW * 0.5f) > 0.001f
            || MathF.Abs(narrowClamped.Y - narrowH * 0.5f) > 0.001f
        )
            throw new InvalidOperationException(
                "Boss knot clamp must center when viewport is narrower than margins."
            );

        float normalRadius = KnotVisualPolicy.ComputeVisualRadius(isBoss: false);
        float bossRadius = KnotVisualPolicy.ComputeVisualRadius(isBoss: true);
        if (
            MathF.Abs(normalRadius - CrimsonKnotVisualTuning.DisplaySize * 0.5f) > 0.001f
            || MathF.Abs(bossRadius - normalRadius * CrimsonKnotVisualTuning.BossScale) > 0.001f
        )
            throw new InvalidOperationException("Knot visual radius scaling mismatch.");

        Vector2 innerOffset = KnotVisualPolicy.ComputeHaloOffset(
            0f,
            normalRadius,
            CrimsonKnotVisualTuning.AmbientDustMinRadiusScale,
            CrimsonKnotVisualTuning.AmbientDustMaxRadiusScale,
            -0.5f,
            out Vector2 innerRadial
        );
        Vector2 outerOffset = KnotVisualPolicy.ComputeHaloOffset(
            MathHelper.PiOver2,
            normalRadius,
            CrimsonKnotVisualTuning.AmbientDustMinRadiusScale,
            CrimsonKnotVisualTuning.AmbientDustMaxRadiusScale,
            2.0f,
            out Vector2 outerRadial
        );
        if (
            MathF.Abs(
                innerOffset.X - normalRadius * CrimsonKnotVisualTuning.AmbientDustMinRadiusScale
            ) > 0.001f
            || MathF.Abs(innerOffset.Y) > 0.001f
            || MathF.Abs(innerRadial.X - 1f) > 0.001f
            || MathF.Abs(innerRadial.Y) > 0.001f
            || MathF.Abs(outerOffset.X) > 0.001f
            || MathF.Abs(
                outerOffset.Y - normalRadius * CrimsonKnotVisualTuning.AmbientDustMaxRadiusScale
            ) > 0.001f
            || MathF.Abs(outerRadial.X) > 0.001f
            || MathF.Abs(outerRadial.Y - 1f) > 0.001f
        )
            throw new InvalidOperationException(
                "Knot halo offset must clamp sample01 into [minScale, maxScale]."
            );
    }

    private static void VerifyWitheredRiverApplyFlashPolicy()
    {
        float clampedZero = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(-0.4f);
        float atThreshold = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(0.02f);
        float belowThreshold = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(0.015f);
        float aboveThreshold = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(0.025f);
        float clampedFull = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(1.8f);
        float mid = CrimsonKnotIndicatorRenderer.ComputeWitheredRiverFlashAlpha(0.35f);
        if (
            MathF.Abs(clampedZero) > 0.001f
            || MathF.Abs(atThreshold) > 0.001f
            || MathF.Abs(belowThreshold) > 0.001f
            || MathF.Abs(aboveThreshold - 0.025f) > 0.001f
            || MathF.Abs(clampedFull - 1f) > 0.001f
            || MathF.Abs(mid - 0.35f) > 0.001f
        )
            throw new InvalidOperationException(
                "Withered River apply-confirm flash alpha must zero <= 0.02f and clamp > 0.02f to [0, 1]."
            );
    }
}
