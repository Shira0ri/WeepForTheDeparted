using System;
using System.IO;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Tests;

internal static class RainbladeFlowerTests
{
    internal static void Run()
    {
        CheckDiameterClampAndSpan();
        CheckVariantTuning();
        CheckSymmetryAndUniformScale();
        CheckImpactAdmission();
        CheckTimelineMilestones();
        CheckAnimationSpeedScaling();
        CheckCoreReplacementFootprint();
        CheckImpactTargetPayload();
        CheckAuraPhases();
        CheckRandomization();
    }

    private static void CheckDiameterClampAndSpan()
    {
        CheckNear(RainbladeFlowerSystem.ClampDiameter(new Vector2(1f, 1f)), 48f);
        CheckNear(RainbladeFlowerSystem.ClampDiameter(new Vector2(40f, 80f)), 100f);
        CheckNear(RainbladeFlowerSystem.ClampDiameter(new Vector2(200f, 180f)), 160f);
        float diameter = 100f;
        float radius = RainbladeFlowerSystem.PetalRadius(diameter);
        CheckNear(RainbladeFlowerSystem.MaximumTipSpan(radius * 2f), diameter);
    }

    private static void CheckVariantTuning()
    {
        for (byte variant = 1; variant <= 3; variant++)
        {
            CheckNear(RainbladeFlowerTuning.DiameterScale(variant), 1f);
            CheckNear(RainbladeFlowerTuning.HoldScale(variant), 1f);
        }
    }

    private static void CheckSymmetryAndUniformScale()
    {
        for (int i = 0; i < RainbladeFlowerTuning.PetalAngles.Length; i++)
        {
            int next = (i + 1) % RainbladeFlowerTuning.PetalAngles.Length;
            float spacing = MathHelper.WrapAngle(
                RainbladeFlowerTuning.PetalAngles[next] - RainbladeFlowerTuning.PetalAngles[i]
            );
            CheckNear(spacing, MathHelper.TwoPi / RainbladeFlowerTuning.PetalAngles.Length);
            if (
                RainbladeFlowerTuning.PetalVariants[i] != RainbladeFlowerTuning.PetalVariants[0]
                || RainbladeFlowerTuning.PetalFlip[i] != RainbladeFlowerTuning.PetalFlip[0]
            )
                throw new InvalidOperationException("Petal silhouettes differ across spokes.");
        }
        bool[] seen = new bool[RainbladeFlowerTuning.PetalAngles.Length];
        foreach (int index in RainbladeFlowerTuning.PetalOrder)
        {
            if (index < 0 || index >= seen.Length || seen[index])
                throw new InvalidOperationException("Petal depth order is not a permutation.");
            seen[index] = true;
        }
        if (RainbladeFlowerTuning.PetalOrder.Length != seen.Length)
            throw new InvalidOperationException("Expected five petals in draw order.");
    }

    private static void CheckImpactAdmission()
    {
        if (
            RainbladeFlowerSystem.ShouldCreate(9, ushort.MaxValue)
            || RainbladeFlowerSystem.ShouldCreate(8, 1)
            || RainbladeFlowerSystem.ShouldCreate(10, 1)
            || RainbladeFlowerSystem.ShouldCreate(9, 1, false)
            || !RainbladeFlowerSystem.ShouldCreate(9, 1, true)
            || !RainbladeFlowerSystem.ShouldCreate(9, 1)
            || RainbladeFlowerSystem.ShouldCreate(9, (ushort)Terraria.Main.maxNPCs)
        )
            throw new InvalidOperationException(
                "Rainblade flower admitted the wrong impact cue/target."
            );
    }

    private static void CheckTimelineMilestones()
    {
        CheckNear(RainbladeFlowerTuning.TotalSeconds, 2.50f);

        var t0 = RainbladeFlowerSystem.EvaluateTimeline(0f);
        var t6Before = RainbladeFlowerSystem.EvaluateTimeline(5.999f);
        var t6 = RainbladeFlowerSystem.EvaluateTimeline(6f);
        var t16 = RainbladeFlowerSystem.EvaluateTimeline(16f);
        var t30 = RainbladeFlowerSystem.EvaluateTimeline(30f);
        var t60 = RainbladeFlowerSystem.EvaluateTimeline(60f);
        var t86 = RainbladeFlowerSystem.EvaluateTimeline(86f);
        var t100 = RainbladeFlowerSystem.EvaluateTimeline(100f);
        var t126 = RainbladeFlowerSystem.EvaluateTimeline(126f);
        var t134 = RainbladeFlowerSystem.EvaluateTimeline(134f);
        var t140 = RainbladeFlowerSystem.EvaluateTimeline(140f);
        var t150 = RainbladeFlowerSystem.EvaluateTimeline(150f);
        var past = RainbladeFlowerSystem.EvaluateTimeline(151f);

        if (!t0.Active || past.Active)
            throw new InvalidOperationException("Timeline active bounds mismatch.");

        // 0t -> 6t: diamond bursts > 2.0x with pop flash fading in from 0; petals start at 72%.
        CheckNear(t0.PetalScale, 0.72f);
        CheckNear(t0.PopFlash, 0f);
        CheckNear(t6Before.PopFlash, t6.PopFlash, 0.005f);
        if (t6.DiamondScaleX <= 2.0f || t6.DiamondScaleY <= 2.0f || t6.PopFlash <= 0.5f)
            throw new InvalidOperationException("Diamond pop peak did not exceed 2.0x at 6t.");
        CheckNear(t6.DiamondScaleX, 2.35f);

        // 6t -> 16t: recoil lands at 1.0x right as petals reach 100% and begin opening.
        CheckNear(t16.DiamondScaleX, 1f);
        CheckNear(t16.DiamondScaleY, 1f);
        CheckNear(t16.PetalScale, 1f);
        CheckNear(t16.ErodeFront, RainbladeFlowerTuning.ErodeOpenStart);

        // 16t -> 30t: brisk opening reaches halfway (0.44); lightning cuts off at 30t.
        CheckNear(t30.ErodeFront, 0.44f);
        CheckNear(t30.LightningPhase, 1f);
        CheckNear(RainbladeFlowerSystem.LightningOpacity(t30.LightningPhase), 0f);
        if (RainbladeFlowerSystem.LightningOpacity(t16.LightningPhase) <= 0.5f)
            throw new InvalidOperationException("Lightning faded too early before halfway mark.");

        CheckLateMilestones(t30, t60, t86, t100, t126, t134, t140, t150);
    }

    private static void CheckLateMilestones(
        RainbladeFlowerSystem.FlowerState t30,
        RainbladeFlowerSystem.FlowerState t60,
        RainbladeFlowerSystem.FlowerState t86,
        RainbladeFlowerSystem.FlowerState t100,
        RainbladeFlowerSystem.FlowerState t126,
        RainbladeFlowerSystem.FlowerState t134,
        RainbladeFlowerSystem.FlowerState t140,
        RainbladeFlowerSystem.FlowerState t150
    )
    {
        // 30t -> 150t: 100% uniform linear erosion slope (0.005/tick).
        float slopeA = (t60.ErodeFront - t30.ErodeFront) / 30f;
        float slopeB = (t100.ErodeFront - t60.ErodeFront) / 40f;
        float slopeC = (t150.ErodeFront - t100.ErodeFront) / 50f;
        CheckNear(slopeA, 0.005f, 0.0002f);
        CheckNear(slopeB, 0.005f, 0.0002f);
        CheckNear(slopeC, 0.005f, 0.0002f);
        CheckNear(t140.PetalAlpha, 1f);
        CheckNear(t150.PetalAlpha, 0f);

        // 86t -> 126t: decisive 40t horizontal pinch into razor screen-vertical needle.
        CheckNear(t86.DiamondScaleX, 1f);
        CheckNear(t126.DiamondScaleX, 0.045f);
        CheckNear(t126.DiamondScaleY, 1.30f);

        // 134t -> 150t: diamond gone while ragged hooked petal tips remain for exactly 16t.
        CheckNear(t134.DiamondAlpha, 0f);
        if (t134.PetalAlpha <= 0.9f || t134.ErodeFront >= 1.0f)
            throw new InvalidOperationException("Petals vanished before diamond tail ended.");
    }

    private static void CheckAnimationSpeedScaling()
    {
        float baseDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 1f);
        float fastDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 0.5f);
        float slowDur = RainbladeFlowerSystem.ComputeTotalDuration(1, 1.6f);
        CheckNear(baseDur, 2.50f);
        CheckNear(fastDur, 1.25f);
        CheckNear(slowDur, 4.00f);

        float[] ratios = { 0.04f, 16f / 150f, 0.20f, 86f / 150f, 126f / 150f, 134f / 150f, 1f };
        foreach (float ratio in ratios)
        {
            var sBase = RainbladeFlowerSystem.EvaluateTimelineAtAge(baseDur * ratio, baseDur);
            var sFast = RainbladeFlowerSystem.EvaluateTimelineAtAge(fastDur * ratio, fastDur);
            var sSlow = RainbladeFlowerSystem.EvaluateTimelineAtAge(slowDur * ratio, slowDur);
            CheckStateEqual(sBase, sFast);
            CheckStateEqual(sBase, sSlow);
        }
    }

    private static void CheckStateEqual(
        RainbladeFlowerSystem.FlowerState a,
        RainbladeFlowerSystem.FlowerState b
    )
    {
        if (a.Active != b.Active)
            throw new InvalidOperationException("Speed scaling changed active state.");
        CheckNear(a.PetalScale, b.PetalScale);
        CheckNear(a.PetalAlpha, b.PetalAlpha);
        CheckNear(a.ErodeFront, b.ErodeFront);
        CheckNear(a.BurnFade, b.BurnFade);
        CheckNear(a.CurlRadians, b.CurlRadians);
        CheckNear(a.DiamondScaleX, b.DiamondScaleX);
        CheckNear(a.DiamondScaleY, b.DiamondScaleY);
        CheckNear(a.DiamondAlpha, b.DiamondAlpha);
        CheckNear(a.PopFlash, b.PopFlash);
        CheckNear(a.HaloAlpha, b.HaloAlpha);
        CheckNear(a.LightningPhase, b.LightningPhase);
        CheckNear(a.TendrilPhase, b.TendrilPhase);
        CheckNear(a.LockPhase, b.LockPhase);
        CheckNear(a.Plasma, b.Plasma);
        CheckNear(a.ScrollTime, b.ScrollTime);
    }

    private static void CheckCoreReplacementFootprint()
    {
        float diameter = 100f;
        float corePairRadius =
            RainbladeFlowerSystem.PetalRadius(diameter)
            * 2f
            * RainbladeFlowerTuning.CoreDiameterRatio
            * RainbladeFlowerTuning.CoreDiamondHalfWidthRatio
            * RainbladeFlowerTuning.CoreHaloScale;
        if (
            corePairRadius >= RainbladeFlowerSystem.PetalRadius(diameter)
            || !RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                diameter,
                new Vector2(corePairRadius - 1f, 0f),
                diameter
            )
            || RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                diameter,
                new Vector2(corePairRadius + 1f, 0f),
                diameter
            )
        )
            throw new InvalidOperationException("Rainblade core replacement used petal bounds.");
        if (
            RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                0.2f,
                2.5f,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || !RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                1.0f,
                2.5f,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                false,
                1.0f,
                2.5f,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                2.3f,
                2.5f,
                Vector2.Zero,
                diameter,
                Vector2.Zero,
                diameter
            )
        )
            throw new InvalidOperationException("Rainblade replaced a non-lingering core.");
    }

    private static void CheckImpactTargetPayload()
    {
        const ushort expectedTarget = 17;
        const uint expectedGeneration = 0xDEADBEEFu;
        Vector2 expectedSize = new(256f, 96f);
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
            DomainNet.WriteImpactTarget(writer, expectedTarget, expectedGeneration, expectedSize);
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        DomainNet.ReadImpactTarget(
            reader,
            out ushort target,
            out uint generation,
            out Vector2 size
        );
        if (
            target != expectedTarget
            || generation != expectedGeneration
            || size != expectedSize
            || stream.Position != stream.Length
        )
            throw new InvalidOperationException(
                "Rainblade impact cue lost target identity or size."
            );
    }

    private static void CheckAuraPhases()
    {
        float fadeStartAge =
            RainbladeFlowerTuning.PetalFadeStartTick / RainbladeFlowerTuning.TicksPerSecond;
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(0f, 2.5f).LightningPhase, 0f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(0.5f, 2.5f).LightningPhase, 1f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(0.25f, 1.25f).LightningPhase, 1f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(0f, 2.5f).LockPhase, 0f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(fadeStartAge, 2.5f).LockPhase, 1f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(0f, 2.5f).Plasma, 1f);
        CheckNear(
            RainbladeFlowerSystem
                .EvaluateTimelineAtAge(
                    RainbladeFlowerTuning.DiamondPopPeakTick / RainbladeFlowerTuning.TicksPerSecond,
                    2.5f
                )
                .Plasma,
            0f
        );
        CheckNear(RainbladeFlowerSystem.TendrilRoot(0f), RainbladeFlowerTuning.TendrilRoot);
        CheckNear(RainbladeFlowerSystem.TendrilRoot(1f), RainbladeFlowerTuning.TendrilDetachedRoot);
        float tendrilRoot = RainbladeFlowerSystem.TendrilRoot(0f);
        if (
            !float.IsFinite(tendrilRoot)
            || tendrilRoot <= 0.4f
            || RainbladeFlowerTuning.BoltMinRoot * RainbladeFlowerTuning.BoltSlide <= 0.4f
        )
            throw new InvalidOperationException("Aura entered the diamond eye.");
        if (
            !RainbladeFlowerSystem.BoltSegmentVisible(0.4f, 0.1f, 0f)
            || RainbladeFlowerSystem.BoltSegmentVisible(0.8f, 0.1f, 0f)
            || !RainbladeFlowerSystem.BoltSegmentVisible(0.8f, 0.99f, 0.5f)
            || RainbladeFlowerSystem.BoltSegmentVisible(1f, 0.99f, 1f)
        )
            throw new InvalidOperationException("Aura bolt erosion did not break up and clear.");
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(fadeStartAge, 2.5f).TendrilPhase, 0f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(2.5f, 2.5f).TendrilPhase, 1f);
        CheckNear(RainbladeFlowerSystem.EvaluateTimelineAtAge(1.25f, 1.25f).TendrilPhase, 1f);
        if (
            RainbladeFlowerSystem.EvaluateTimelineAtAge(float.NaN, 2.5f).Active
            || RainbladeFlowerSystem.EvaluateTimelineAtAge(-1f, 2.5f).Active
            || RainbladeFlowerSystem.EvaluateTimelineAtAge(1f, 0f).Active
            || RainbladeFlowerSystem.EvaluateTimelineAtAge(float.PositiveInfinity, 2.5f).Active
        )
            throw new InvalidOperationException(
                "EvaluateTimelineAtAge admitted non-finite or out-of-range age."
            );
        if (
            !RainbladeFlowerSystem.TendrilSegmentVisible(0.3f, 0.1f, 0f)
            || RainbladeFlowerSystem.TendrilSegmentVisible(0.8f, 0.1f, 0f)
            || !RainbladeFlowerSystem.TendrilSegmentVisible(0.8f, 0.99f, 0.5f)
            || RainbladeFlowerSystem.TendrilSegmentVisible(1f, 0.99f, 1f)
        )
            throw new InvalidOperationException(
                "Tendril lightning erosion did not break up and clear."
            );
    }

    private static void CheckRandomization()
    {
        Vector2 center = new(123.4f, -87.2f);
        int first = RainbladeFlowerSystem.ComputeFlowerSeed(2, 1, 17, 99, center);
        int second = RainbladeFlowerSystem.ComputeFlowerSeed(2, 2, 17, 99, center);
        int third = RainbladeFlowerSystem.ComputeFlowerSeed(2, 3, 17, 99, center);
        if (
            first != RainbladeFlowerSystem.ComputeFlowerSeed(2, 1, 17, 99, center)
            || first == second
            || first == third
            || second == third
        )
            throw new InvalidOperationException(
                "Flower cue seed is not deterministic and variant-specific."
            );
        for (int seed = 0; seed < 500; seed++)
            CheckAuraRandomization(RainbladeFlowerSystem.CreateAura(seed));
    }

    private static void CheckAuraRandomization(RainbladeFlowerSystem.AuraData aura)
    {
        if (
            !float.IsFinite(aura.FlowerTilt)
            || MathF.Abs(aura.FlowerTilt) > RainbladeFlowerTuning.FlowerTiltMax
            || aura.Tendrils.Length < RainbladeFlowerTuning.TendrilMinCount
            || aura.Tendrils.Length > RainbladeFlowerTuning.TendrilMaxCount
            || aura.Bolts.Length < RainbladeFlowerTuning.BoltMinCount
            || aura.Bolts.Length > RainbladeFlowerTuning.BoltMaxCount
        )
            throw new InvalidOperationException("Flower variation outside allowed bounds.");
        int tendrilForks = 0;
        foreach (var strand in aura.Tendrils)
        {
            CheckTendrilGeometry(strand);
            if (strand.ForkSegment == -1)
                continue;
            tendrilForks++;
            if (
                strand.ForkSegment < RainbladeFlowerTuning.TendrilForkMinSegment
                || strand.ForkSegment > RainbladeFlowerTuning.TendrilForkMaxSegment
                || strand.ForkKinks.Length != RainbladeFlowerTuning.TendrilForkSegments + 1
                || !float.IsFinite(strand.ForkAngleOffset)
                || MathF.Abs(strand.ForkAngleOffset) < RainbladeFlowerTuning.TendrilForkMinAngle
                || MathF.Abs(strand.ForkAngleOffset) > RainbladeFlowerTuning.TendrilForkMaxAngle
            )
                throw new InvalidOperationException("Invalid black lightning fork.");
        }

        int boltForks = 0;
        foreach (var bolt in aura.Bolts)
        {
            if (bolt.ForkSegment == -1)
                continue;
            boltForks++;
            if (
                bolt.ForkSegment < RainbladeFlowerTuning.BoltForkMinSegment
                || bolt.ForkSegment > RainbladeFlowerTuning.BoltForkMaxSegment
                || !float.IsFinite(bolt.ForkAngleOffset)
                || !float.IsFinite(bolt.ForkLength)
                || MathF.Abs(bolt.ForkAngleOffset) < RainbladeFlowerTuning.BoltForkMinAngle
                || MathF.Abs(bolt.ForkAngleOffset) > RainbladeFlowerTuning.BoltForkMaxAngle
                || bolt.ForkLength < RainbladeFlowerTuning.ForkMinLength
                || bolt.ForkLength > RainbladeFlowerTuning.ForkMaxLength
            )
                throw new InvalidOperationException("Invalid bolt fork.");
        }
        if (
            tendrilForks != aura.Tendrils.Length
            || boltForks < RainbladeFlowerTuning.ForkMinCount
            || boltForks > RainbladeFlowerTuning.ForkMaxCount
        )
            throw new InvalidOperationException("Invalid fork count.");
    }

    private static void CheckTendrilGeometry(RainbladeFlowerSystem.AuraStrand strand)
    {
        if (
            strand.Kinks.Length != RainbladeFlowerTuning.TendrilSegments + 1
            || strand.Steps.Length != RainbladeFlowerTuning.TendrilSegments + 1
            || strand.Erosion.Length != RainbladeFlowerTuning.TendrilSegments
        )
            throw new InvalidOperationException("Invalid black lightning geometry.");
        CheckNear(strand.Steps[0], 0f);
        CheckNear(strand.Steps[^1], 1f);
        bool irregular = false;
        for (int i = 1; i < strand.Steps.Length; i++)
        {
            float step = strand.Steps[i] - strand.Steps[i - 1];
            if (step <= 0f)
                throw new InvalidOperationException("Tendril steps are not increasing.");
            irregular |= MathF.Abs(step - 1f / RainbladeFlowerTuning.TendrilSegments) > 0.001f;
        }
        if (!irregular)
            throw new InvalidOperationException("Tendril steps are evenly spaced.");
    }

    private static void CheckNear(float actual, float expected, float tolerance = 0.01f)
    {
        if (!float.IsFinite(actual) || MathF.Abs(actual - expected) > tolerance)
            throw new InvalidOperationException(
                $"Rainblade flower value mismatch: expected {expected}, got {actual}."
            );
    }
}
