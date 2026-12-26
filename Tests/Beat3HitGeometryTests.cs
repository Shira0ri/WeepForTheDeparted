using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Tests;

internal static class Beat3HitGeometryTests
{
    internal static void Run()
    {
        Vector2 origin = new(10f, 20f);
        TestCardinalOverlap(origin);
        TestCardinalBoundaries(origin);
        TestDiagonalOverlap(origin);
        TestDiagonalRejections(origin);
        TestDegenerateInputs(origin);
    }

    private static void TestCardinalOverlap(Vector2 origin)
    {
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, 15, 30, 10),
            45f,
            100f,
            true,
            "Crossed rectangle"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, 65, 30, 10),
            45f,
            100f,
            true,
            "Upper width touch"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, -35, 30, 10),
            45f,
            100f,
            true,
            "Lower width touch"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, 20, 30, 1),
            45f,
            100f,
            true,
            "Thin rectangle"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(5, -80, 200, 200),
            45f,
            100f,
            true,
            "Large overlap"
        );
    }

    private static void TestCardinalBoundaries(Vector2 origin)
    {
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, 66, 30, 10),
            45f,
            100f,
            false,
            "Above rail"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, -36, 30, 10),
            45f,
            100f,
            false,
            "Below rail"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(110, 15, 4, 10),
            45f,
            100f,
            true,
            "Forward endpoint touch"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(111, 15, 30, 10),
            45f,
            100f,
            false,
            "Beyond forward endpoint"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(8, 15, 4, 10),
            45f,
            100f,
            true,
            "Origin contact"
        );
        AssertRail(
            origin,
            Vector2.UnitX,
            new Rectangle(7, 15, 2, 10),
            45f,
            100f,
            false,
            "Behind origin"
        );
    }

    private static void TestDiagonalOverlap(Vector2 origin)
    {
        var diagonal = Vector2.Normalize(new Vector2(1f, 1f));
        AssertRail(
            origin,
            diagonal,
            new Rectangle(100, 180, 100, 60),
            45f,
            200f,
            true,
            "Diagonal body crosses despite nearest corner miss"
        );
        AssertRail(
            origin,
            diagonal,
            new Rectangle(110, 170, 20, 20),
            45f,
            200f,
            true,
            "Diagonal crossing"
        );
        AssertRail(
            origin,
            diagonal,
            new Rectangle(110, 171, 20, 20),
            45f,
            200f,
            true,
            "Diagonal body overlap"
        );
        AssertRail(
            origin,
            new Vector2(4f, 4f),
            new Rectangle(110, 170, 20, 20),
            45f,
            200f,
            true,
            "Non-unit aim is normalized"
        );
    }

    private static void TestDiagonalRejections(Vector2 origin)
    {
        var diagonal = Vector2.Normalize(new Vector2(1f, 1f));
        AssertRail(
            origin,
            diagonal,
            new Rectangle(160, 220, 20, 20),
            45f,
            200f,
            false,
            "Beyond diagonal range"
        );
        AssertRail(
            origin,
            diagonal,
            new Rectangle(80, 170, 10, 10),
            45f,
            200f,
            false,
            "Diagonal lateral rejection"
        );
        AssertRail(
            origin,
            diagonal,
            new Rectangle(150, 210, 20, 20),
            45f,
            200f,
            false,
            "Corner projection false positive"
        );
    }

    private static void TestDegenerateInputs(Vector2 origin)
    {
        Rectangle box = new(10, 20, 30, 30);
        AssertRail(origin, Vector2.Zero, box, 45f, 100f, false, "Zero-length aim");
        AssertRail(origin, new Vector2(float.NaN, 0f), box, 45f, 100f, false, "NaN aim");
        AssertRail(
            origin,
            new Vector2(float.PositiveInfinity, 1f),
            box,
            45f,
            100f,
            false,
            "Infinite aim"
        );
        AssertRail(origin, Vector2.UnitX, box, -1f, 100f, false, "Negative halfWidth");
        AssertRail(origin, Vector2.UnitX, box, float.NaN, 100f, false, "NaN halfWidth");
        AssertRail(origin, Vector2.UnitX, box, 45f, -1f, false, "Negative maxRange");
        AssertRail(
            origin,
            Vector2.UnitX,
            box,
            45f,
            float.PositiveInfinity,
            false,
            "Infinite maxRange"
        );
    }

    private static void AssertRail(
        Vector2 origin,
        Vector2 aim,
        Rectangle hitbox,
        float halfWidth,
        float maxRange,
        bool expected,
        string label
    )
    {
        bool actual = Beat3HitGeometry.IsTargetInPrecisionRail(
            origin,
            aim,
            hitbox,
            halfWidth,
            maxRange
        );
        if (actual != expected)
            throw new InvalidOperationException($"{label}: expected {expected}, got {actual}.");
    }
}
