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
        CheckSymmetry();
        CheckPetalDepth();
        CheckImpactAdmission();
        CheckReleaseAndCorePhases();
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
            CheckNear(RainbladeFlowerTuning.RevealScale(variant), 1f);
            CheckNear(RainbladeFlowerTuning.HoldScale(variant), 1f);
        }
    }

    private static void CheckSymmetry()
    {
        for (int i = 0; i < RainbladeFlowerTuning.PetalAngles.Length; i++)
        {
            int next = (i + 1) % RainbladeFlowerTuning.PetalAngles.Length;
            float spacing = MathHelper.WrapAngle(
                RainbladeFlowerTuning.PetalAngles[next] - RainbladeFlowerTuning.PetalAngles[i]
            );
            CheckNear(spacing, MathHelper.TwoPi / RainbladeFlowerTuning.PetalAngles.Length);
            CheckNear(RainbladeFlowerTuning.PetalLengths[i], 1f);
            CheckNear(RainbladeFlowerTuning.PetalWidths[i], 1f);
            if (
                RainbladeFlowerTuning.PetalVariants[i] != RainbladeFlowerTuning.PetalVariants[0]
                || RainbladeFlowerTuning.PetalFlip[i] != RainbladeFlowerTuning.PetalFlip[0]
            )
                throw new InvalidOperationException("Petal silhouettes differ across spokes.");
        }
    }

    private static void CheckPetalDepth()
    {
        bool[] seen = new bool[RainbladeFlowerTuning.PetalAngles.Length];
        foreach (int index in RainbladeFlowerTuning.PetalOrder)
        {
            if (index < 0 || index >= seen.Length || seen[index])
                throw new InvalidOperationException("Petal depth order is not a permutation.");
            seen[index] = true;
        }
        if (RainbladeFlowerTuning.PetalOrder.Length != seen.Length)
            throw new InvalidOperationException("Expected two back and three front petals.");
        CheckNear(RainbladeFlowerTuning.BackPetalCount, 2f);
        CheckNear(RainbladeFlowerTuning.BackPetalScale, 0.93f);
        CheckNear(RainbladeFlowerTuning.BackPetalValue, 0.80f);
        CheckNear(RainbladeFlowerTuning.BackPetalGlow, 0.72f);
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

    private static void CheckReleaseAndCorePhases()
    {
        CheckNear(RainbladeFlowerSystem.BloomScale(0f, 0f), 0f);
        CheckNear(RainbladeFlowerSystem.BloomScale(1f, 0f), 1.12f);
        CheckNear(RainbladeFlowerSystem.BloomScale(1f, 1f), 1f);
        CheckNear(
            RainbladeFlowerTuning.CoreTailSeconds / RainbladeFlowerTuning.PetalTailSeconds,
            0.4f
        );
        CheckNear(RainbladeFlowerSystem.ReleaseDistance(0f), 0f);
        CheckNear(RainbladeFlowerSystem.ReleaseAlpha(0f), 1f);
        CheckNear(RainbladeFlowerSystem.ReleaseAlpha(0.5f), 0.5f);
        CheckNear(RainbladeFlowerSystem.ReleaseAlpha(1f), 0f);
        CheckNear(RainbladeFlowerSystem.CoreDiamondFactor(0f), 1f);
        CheckNear(RainbladeFlowerSystem.CoreDiamondFactor(1f), 0f);
        float coreFade = RainbladeFlowerSystem.CoreFadeFactor(0.9f);
        if (!float.IsFinite(coreFade) || coreFade <= 0f)
            throw new InvalidOperationException("Rainblade core faded before its authored tail.");
        CheckNear(RainbladeFlowerSystem.CoreFadeFactor(1f), 0f);
        float halfRelease = RainbladeFlowerSystem.ReleaseDistance(0.5f);
        float finalRelease = RainbladeFlowerSystem.ReleaseDistance(1f);
        if (
            !float.IsFinite(halfRelease)
            || !float.IsFinite(finalRelease)
            || halfRelease <= 0f
            || halfRelease >= finalRelease
        )
            throw new InvalidOperationException("Rainblade petals do not release continuously.");
    }

    private static void CheckCoreReplacementFootprint()
    {
        if (
            !RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                100f,
                new Vector2(10f, 0f),
                100f
            )
            || RainbladeFlowerSystem.CoreFootprintsOverlap(
                Vector2.Zero,
                100f,
                new Vector2(25f, 0f),
                100f
            )
        )
            throw new InvalidOperationException("Rainblade core replacement used petal bounds.");
        if (
            RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                0.5f,
                0.6f,
                Vector2.Zero,
                100f,
                Vector2.Zero,
                100f
            )
            || !RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                0.7f,
                0.6f,
                Vector2.Zero,
                100f,
                Vector2.Zero,
                100f
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                false,
                0.7f,
                0.6f,
                Vector2.Zero,
                100f,
                Vector2.Zero,
                100f
            )
            || RainbladeFlowerSystem.ShouldReplaceCore(
                true,
                2f,
                0.6f,
                Vector2.Zero,
                100f,
                Vector2.Zero,
                100f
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
        CheckNear(RainbladeFlowerSystem.AuraProgress(0f, 0.6f), 0f);
        CheckNear(
            RainbladeFlowerSystem.AuraProgress(0.6f * RainbladeFlowerTuning.AuraLifeScale, 0.6f),
            1f
        );
        CheckNear(
            RainbladeFlowerSystem.AuraProgress(0.3f, 0.3f),
            RainbladeFlowerSystem.AuraProgress(0.6f, 0.6f)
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
        CheckNear(
            RainbladeFlowerSystem.TendrilProgress(
                RainbladeFlowerTuning.RevealSeconds,
                RainbladeFlowerTuning.RevealSeconds,
                RainbladeFlowerTuning.BreakupSeconds
            ),
            0f
        );
        CheckNear(
            RainbladeFlowerSystem.TendrilProgress(
                RainbladeFlowerTuning.RevealSeconds + RainbladeFlowerTuning.TendrilDurationSeconds,
                RainbladeFlowerTuning.RevealSeconds,
                RainbladeFlowerTuning.BreakupSeconds
            ),
            1f
        );
        if (
            RainbladeFlowerTuning.RevealSeconds + RainbladeFlowerTuning.TendrilDurationSeconds
                >= RainbladeFlowerTuning.BreakupSeconds
            || RainbladeFlowerSystem.TendrilProgress(
                RainbladeFlowerTuning.RevealSeconds + 0.08f,
                RainbladeFlowerTuning.RevealSeconds,
                RainbladeFlowerTuning.BreakupSeconds * 0.5f
            ) < 1f
            || !float.IsFinite(RainbladeFlowerSystem.TendrilProgress(float.NaN, 0.08f, 0.6f))
        )
            throw new InvalidOperationException(
                "Tendril lightning lingered instead of clearing fast."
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
                || bolt.ForkLength < RainbladeFlowerTuning.BoltForkMinLength
                || bolt.ForkLength > RainbladeFlowerTuning.BoltForkMaxLength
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

    private static void CheckNear(float actual, float expected)
    {
        if (!float.IsFinite(actual) || MathF.Abs(actual - expected) > 0.01f)
            throw new InvalidOperationException("Rainblade flower geometry or phase changed.");
    }
}
