using System;
using System.Security.Cryptography;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Utilities;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainStarSystem
{
    private static void AssertAuthoredStarCount()
    {
        if (stars.Count != 130)
            throw new InvalidOperationException("Star initialization was not idempotent.");
    }

    internal static void RunAuthoredStarTests()
    {
        var rng = new UnifiedRandom(42819);
        byte[] values = new byte[5000 * sizeof(double)];
        for (int i = 0; i < 5000; i++)
            BitConverter.GetBytes(rng.NextDouble()).CopyTo(values, i * sizeof(double));
        // Oracle: 5000 seeded System.Random(42819).NextDouble() samples (legacy sequence).
        string digest = Convert.ToHexString(SHA256.HashData(values));
        if (
            !string.Equals(
                digest,
                "5071A8F8593E91246D322E77F19F31FC8445B7FC2E98EFE6FBF54AE7EB3010D3",
                StringComparison.Ordinal
            )
        )
            throw new InvalidOperationException(
                "Engine visual RNG differs from the authored seeded sequence."
            );

        bool saved = Main.dedServ;
        try
        {
            Main.dedServ = false;
            for (int i = 0; i < 2; i++)
            {
                Clear();
                EnsureInitialized();
                if (
                    stars.Count != 130
                    || BitConverter.SingleToInt32Bits(stars[0].OrbitRadius) != 1052463177
                    || BitConverter.SingleToInt32Bits(stars[0].OrbitAngle) != 1083085647
                )
                    throw new InvalidOperationException("Authored star initialization changed.");
                EnsureInitialized();
                AssertAuthoredStarCount();
            }
        }
        finally
        {
            Clear();
            Main.dedServ = saved;
        }
    }

    internal static void VerifyStarCoreColor()
    {
        if (ComputeStarCoreColor(new Color(255, 255, 255, 0)).A != 0)
            throw new InvalidOperationException("Zero-alpha star core must remain invisible.");
        Color mid = ComputeStarCoreColor(new Color(255, 255, 255, 128));
        if (mid.A < 120 || mid.A > 136 || mid.R < 120)
            throw new InvalidOperationException(
                $"Star core alpha integer-division regression: got RGBA=({mid.R},{mid.G},{mid.B},{mid.A})."
            );
        Color high = ComputeStarCoreColor(new Color(255, 255, 255, 254));
        if (high.A < 250)
            throw new InvalidOperationException(
                $"Near-opaque star core collapsed to alpha={high.A}."
            );
        if (ComputeStarCoreColor(Color.White) != Color.White)
            throw new InvalidOperationException("Full-alpha star core must remain white.");
    }

    internal static void VerifyUltCoordSafeNormalize()
    {
        var fallback = new UltCoord3D(1f, 0f, 0f);
        AssertCoord(new UltCoord3D(0f, 0f, 0f).SafeNormalize(fallback), fallback, "zero");
        AssertCoord(new UltCoord3D(float.NaN, 1f, 0f).SafeNormalize(fallback), fallback, "NaN");
        AssertCoord(
            new UltCoord3D(float.PositiveInfinity, 0f, 0f).SafeNormalize(fallback),
            fallback,
            "+Inf"
        );
        AssertCoord(
            new UltCoord3D(0f, float.NegativeInfinity, 0f).SafeNormalize(fallback),
            fallback,
            "-Inf"
        );
        UltCoord3D unit = new UltCoord3D(0f, 3f, 4f).SafeNormalize(fallback);
        if (MathF.Abs(unit.U - 0.6f) > 0.0001f || MathF.Abs(unit.Z - 0.8f) > 0.0001f)
            throw new InvalidOperationException("Valid UltCoord3D failed normalization.");
    }

    private static void AssertCoord(UltCoord3D actual, UltCoord3D expected, string label)
    {
        if (
            MathF.Abs(actual.F - expected.F) > 1e-6f
            || MathF.Abs(actual.U - expected.U) > 1e-6f
            || MathF.Abs(actual.Z - expected.Z) > 1e-6f
        )
            throw new InvalidOperationException($"UltCoord3D.SafeNormalize failed for {label}.");
    }
}
