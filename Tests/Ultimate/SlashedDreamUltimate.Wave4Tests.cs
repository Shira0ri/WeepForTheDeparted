using System;
using Terraria;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunWave4FastReplicaTimingTests()
    {
        var ult = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(new Projectile());
        ult.timeline.SetCinematicSpeed(2f);
        ult.timeline.ConfigureSwingForReplicaTest(swingType: 2, swingDuration: 10);
        ult.timeline.PartitionRainblade3Timing(10, out int expectedCoil, out int expectedBlur);
        ult.timeline.PartitionActiveSwingTiming();
        if (ult.coilEndTick != expectedCoil || ult.blurEndTick != expectedBlur)
            throw new InvalidOperationException(
                "Fast ultimate Rainblade 3 replica timing diverged from authority."
            );

        ult.timeline.ConfigureSwingForReplicaTest(swingType: 3, swingDuration: 8);
        ult.timeline.PartitionResurgeTiming(8, out expectedCoil, out expectedBlur);
        ult.timeline.PartitionActiveSwingTiming();
        if (ult.coilEndTick != expectedCoil || ult.blurEndTick != expectedBlur)
            throw new InvalidOperationException(
                "Fast ultimate Resurge replica timing diverged from authority."
            );
    }
}
