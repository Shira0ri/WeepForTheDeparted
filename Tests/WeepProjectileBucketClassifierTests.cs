using System;
using System.Reflection;
using Terraria.ModLoader;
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
        VerifyClientAutoloadAndLifecycle();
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

    private static void VerifyClientAutoloadAndLifecycle()
    {
        RequireClientAutoload(typeof(WeepWorldRenderHub));
        RequireClientAutoload(typeof(NihilityAfterimageTintPlayer));
        RequireDeclaredMethods(
            typeof(WeepWorldRenderHub),
            "Load",
            "Unload",
            "PostDrawTiles",
            "OnWorldLoad",
            "OnWorldUnload",
            "ClearWorld",
            "PostUpdateEverything"
        );
        RequireNotModSystem(typeof(WeepEntityChainSystem));
        RequireNotModSystem(typeof(NaughtWaterReflectionSystem));
        RequireNotModSystem(typeof(DomainAtmosphereSystem));
        RequireNotModSystem(typeof(DomainWaterWakeSystem));
        RequireNotModSystem(typeof(NihilityAfterimageRenderer));
        RequireNotModSystem(typeof(RainbladeFlowerSystem));
        RequireNotModSystem(typeof(WeepDualFieldDistortionSystem));
    }

    private static void RequireNotModSystem(Type type)
    {
        if (typeof(ModSystem).IsAssignableFrom(type))
            throw new InvalidOperationException(
                $"{type.Name} should be driven by WeepWorldRenderHub instead of registering a separate ModSystem."
            );
    }

    private static void RequireDeclaredMethods(Type type, params string[] hooks)
    {
        const BindingFlags declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        for (int i = 0; i < hooks.Length; i++)
        {
            if (type.GetMethod(hooks[i], declared) == null)
                throw new InvalidOperationException($"{type.Name} missing {hooks[i]}.");
        }
    }

    private static void RequireClientAutoload(Type type)
    {
        var attr = type.GetCustomAttribute<AutoloadAttribute>();
        if (attr is null || attr.Side != ModSide.Client)
            throw new InvalidOperationException(
                $"{type.Name} must declare [Autoload(Side = ModSide.Client)]."
            );
    }
}
