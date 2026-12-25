using System;
using Terraria;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class SlashedDreamUltimate
{
    internal static void RunWave4FastReplicaTimingTests()
    {
        var ult = (SlashedDreamUltimate)new SlashedDreamUltimate().NewInstance(new Projectile());
        ult.cinematicSpeed = 2f;
        ult.swingDuration = 10;
        ult.swingType = 2;
        ult.PartitionRainblade3Timing(10, out int expectedCoil, out int expectedBlur);
        ult.SetReplicaChoreography();
        if (ult.coilEndTick != expectedCoil || ult.blurEndTick != expectedBlur)
            throw new InvalidOperationException(
                "Fast ultimate Rainblade 3 replica timing diverged from authority."
            );

        ult.swingDuration = 8;
        ult.swingType = 3;
        ult.PartitionResurgeTiming(8, out expectedCoil, out expectedBlur);
        ult.SetReplicaChoreography();
        if (ult.coilEndTick != expectedCoil || ult.blurEndTick != expectedBlur)
            throw new InvalidOperationException(
                "Fast ultimate Resurge replica timing diverged from authority."
            );
    }
}
