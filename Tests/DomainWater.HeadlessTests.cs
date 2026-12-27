using System;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Visuals.Water;

public static partial class DomainWater
{
    internal static void RunWakeLifecycleTests()
    {
        if (
            !NihilityDomainBloom.IsEnabled(DomainVfxQuality.Full)
            || NihilityDomainBloom.IsEnabled(DomainVfxQuality.Reduced)
            || DownsampleFor(DomainVfxQuality.Full) != DomainWaterWakeTuning.FullDownsample
            || DownsampleFor(DomainVfxQuality.Reduced) != DomainWaterWakeTuning.ReducedDownsample
        )
            throw new InvalidOperationException("Domain quality gating changed.");
        try
        {
            ResetWakes();
            AddWake(new Wake { Position = new Vector2(12f, 34f), Age = 7 });
            rainTimer = 3;
            stepTimer = 4;
            wasGrounded = true;
            previousVerticalSpeed = 5f;
            ResolutionChanged(Vector2.Zero);
            CheckPreserved();
            ReleaseWakeTarget();
            CheckPreserved();
            ResetWakes();
            CheckReset();
            var hub = new WeepWorldRenderHub();
            AddWake(new Wake { Position = Vector2.One, Age = 1 });
            hub.OnWorldUnload();
            CheckReset();
            AddWake(new Wake { Position = Vector2.One, Age = 1 });
            hub.OnWorldLoad();
            CheckReset();
            AddWake(new Wake { Position = Vector2.One, Age = 1 });
            hub.ClearWorld();
            CheckReset();
        }
        finally
        {
            ResetWakes();
        }
    }

    private static void CheckReset()
    {
        if (
            Wakes.Count != 0
            || rainTimer != 0
            || stepTimer != 0
            || wasGrounded
            || MathF.Abs(previousVerticalSpeed) > 0.0001f
        )
            throw new InvalidOperationException("Session reset did not clear wake state.");
    }

    private static void CheckPreserved()
    {
        if (
            Wakes.Count != 1
            || Wakes[0].Position != new Vector2(12f, 34f)
            || Wakes[0].Age != 7
            || rainTimer != 3
            || stepTimer != 4
            || !wasGrounded
            || MathF.Abs(previousVerticalSpeed - 5f) > 0.0001f
        )
            throw new InvalidOperationException("Target release cleared live wake state.");
    }
}
