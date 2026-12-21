using System;
using WeepForTheDeparted.Common.Visuals;
using WeepProjectileBucket = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileBucket;
using WeepProjectileSnapshot = WeepForTheDeparted.Common.Visuals.WeepProjectileBucketClassifier.WeepProjectileSnapshot;

namespace WeepForTheDeparted.Tests;

public static class WeepProjectileBucketClassifierTests
{
    public static void Run()
    {
        VerifyBuckets();
        VerifyOwnerFiltering();
        VerifyEmptyAndMenu();
    }

    private static WeepProjectileSnapshot Snapshot(WeepProjectileBucket kind) =>
        new(kind, true, true, true, false, false, true);

    private static void Expect(
        WeepProjectileSnapshot snapshot,
        WeepProjectileBucket expected,
        bool menu = false
    )
    {
        var actual = WeepProjectileBucketClassifier.Classify(snapshot, menu);
        if (actual != expected)
            throw new InvalidOperationException(
                $"Expected {expected}, got {actual} for {snapshot}."
            );
    }

    private static void VerifyBuckets()
    {
        foreach (
            var kind in new[]
            {
                WeepProjectileBucket.Rift,
                WeepProjectileBucket.CycleSlash,
                WeepProjectileBucket.Swing,
                WeepProjectileBucket.Mirror,
                WeepProjectileBucket.Ultimate,
            }
        )
            Expect(Snapshot(kind), kind);
        Expect(
            Snapshot(WeepProjectileBucket.Rift) with
            {
                HasOwner = false,
                CanPresent = false,
            },
            WeepProjectileBucket.Rift
        );
        Expect(
            Snapshot(WeepProjectileBucket.CycleSlash) with
            {
                HasOwner = false,
                CanPresent = false,
            },
            WeepProjectileBucket.CycleSlash
        );
    }

    private static void VerifyOwnerFiltering()
    {
        var swing = Snapshot(WeepProjectileBucket.Swing);
        Expect(swing with { HasOwner = false }, WeepProjectileBucket.None);
        Expect(swing with { OwnerActive = false }, WeepProjectileBucket.None);
        Expect(swing with { CanPresent = false }, WeepProjectileBucket.None);
        Expect(swing with { OwnerDead = true, OwnerGhost = true }, WeepProjectileBucket.Swing);
        var mirror = Snapshot(WeepProjectileBucket.Mirror);
        Expect(mirror with { HasOwner = false, CanPresent = false }, WeepProjectileBucket.Mirror);
        Expect(mirror with { CanPresent = false }, WeepProjectileBucket.None);
        Expect(
            mirror with
            {
                OwnerActive = false,
                OwnerDead = true,
                OwnerGhost = true,
            },
            WeepProjectileBucket.Mirror
        );
        var ult = Snapshot(WeepProjectileBucket.Ultimate);
        Expect(ult with { HasOwner = false }, WeepProjectileBucket.None);
        Expect(ult with { OwnerActive = false }, WeepProjectileBucket.None);
        Expect(ult with { OwnerDead = true }, WeepProjectileBucket.None);
        Expect(ult with { OwnerGhost = true }, WeepProjectileBucket.None);
        Expect(ult with { CanPresent = false }, WeepProjectileBucket.None);
    }

    private static void VerifyEmptyAndMenu()
    {
        foreach (
            var kind in new[]
            {
                WeepProjectileBucket.Rift,
                WeepProjectileBucket.CycleSlash,
                WeepProjectileBucket.Swing,
                WeepProjectileBucket.Mirror,
                WeepProjectileBucket.Ultimate,
            }
        )
        {
            Expect(Snapshot(kind) with { Active = false }, WeepProjectileBucket.None);
            Expect(Snapshot(kind), WeepProjectileBucket.None, menu: true);
        }
        Expect(Snapshot(WeepProjectileBucket.None), WeepProjectileBucket.None);
    }
}
