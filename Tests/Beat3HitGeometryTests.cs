using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class Beat3HitGeometryTests
{
    internal static void Run()
    {
        Vector2 origin = new(10f, 20f);
        Vector2 aim = Vector2.UnitX;
        AssertRail(origin, aim, origin + aim * 100f, 45f, 100f, true, "Centerline");
        AssertRail(
            origin,
            aim,
            origin + aim * 50f + Vector2.UnitY * 45f,
            45f,
            100f,
            true,
            "Half-width edge"
        );
        AssertRail(
            origin,
            aim,
            origin + aim * 50f + Vector2.UnitY * 45.1f,
            45f,
            100f,
            false,
            "Outside half-width"
        );
        AssertRail(origin, aim, origin - aim * 10f, 45f, 100f, false, "Behind origin");
        AssertRail(origin, aim, origin + aim * 100.1f, 45f, 100f, false, "Beyond range");

        Vector2 angledAim = new(0.6f, 0.8f);
        Vector2 angledNormal = new(-0.8f, 0.6f);
        AssertRail(
            origin,
            angledAim,
            origin + angledAim * 75f,
            45f,
            100f,
            true,
            "Angled centerline"
        );
        AssertRail(
            origin,
            angledAim,
            origin + angledAim * 75f + angledNormal * 45f,
            45f,
            100f,
            true,
            "Angled half-width edge"
        );
    }

    private static void AssertRail(
        Vector2 origin,
        Vector2 aim,
        Vector2 target,
        float halfWidth,
        float maxRange,
        bool expected,
        string label
    )
    {
        bool actual = Beat3HitGeometry.IsTargetInPrecisionRail(
            origin,
            aim,
            target,
            halfWidth,
            maxRange
        );
        if (actual != expected)
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }
}
