using System;
using System.IO;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Networking;

internal static partial class DismemberNet
{
    internal static void RunCutAgeTests()
    {
        const ushort duration = 10;
        uint now = WeepNet.Tick;
        foreach (uint age in new uint[] { 0, duration - 1, duration, uint.MaxValue })
        {
            Cut cut = new(
                0,
                1,
                0,
                1,
                unchecked(now - age),
                0,
                1,
                Vector2.Zero,
                0f,
                duration,
                0,
                1f,
                1f
            );
            if (cut.Age != age || (cut.Age < cut.Duration) != (age < duration))
                throw new InvalidOperationException(
                    "Mini-cut age or expiration boundary mismatch."
                );
        }
        VerifySnapshotAge(0, duration);
        VerifySnapshotAge(duration - 1, duration);
        VerifySnapshotAge(duration, duration);
        VerifySnapshotAge(uint.MaxValue, duration);
    }

    private static void VerifySnapshotAge(uint age, ushort duration)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        Cut sent = new(
            0,
            17,
            0,
            23,
            unchecked(WeepNet.Tick - age),
            3,
            29,
            new Vector2(1.25f, -2.5f),
            0.75f,
            duration,
            2,
            1.5f,
            0.4f
        );
        sent.WritePayload(writer);
        writer.Flush();
        stream.Position = 0;
        using var reader = new BinaryReader(stream);
        cuts.Clear();
        try
        {
            Receive(reader);
            if (cuts.Count != (age < duration ? 1 : 0) || (cuts.Count > 0 && cuts[0] != sent))
                throw new InvalidOperationException("Mini-cut snapshot age was not preserved.");
        }
        finally
        {
            cuts.Clear();
        }
    }
}
