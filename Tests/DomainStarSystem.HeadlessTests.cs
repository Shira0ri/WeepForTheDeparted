using System;
using System.Security.Cryptography;
using Terraria;
using Terraria.Utilities;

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
}
