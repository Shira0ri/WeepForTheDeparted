using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Utilities;

namespace WeepForTheDeparted.Common.Visuals.Dismember;

public partial class NihilityDismember
{
    internal static void RunShardCapTests()
    {
        UnifiedRandom saved = Main.rand;
        try
        {
            Main.rand = new UnifiedRandom(123);
            VerifyShardCap(MaxShardCount - 1, MaxShardCount);
            VerifyShardCap(MaxShardCount, MaxShardCount);
        }
        finally
        {
            Main.rand = saved;
        }
    }

    private static void VerifyShardCap(int initial, int expected)
    {
        var actor = new SeveredActor();
        for (int i = 0; i < initial; i++)
        {
            var shard = new SeverShard
            {
                Polygon = [new(-20, -20), new(20, -20), new(20, 20), new(-20, 20)],
            };
            shard.PlaneSigns.Add(1);
            shard.AngularRates.Add(0.02f);
            actor.Shards.Add(shard);
        }
        PartitionShards(actor, new SeverPlane { UnitNormal = Vector2.UnitX });
        if (actor.Shards.Count != expected)
            throw new InvalidOperationException("Shard cap lost shards or exceeded capacity.");
        foreach (SeverShard shard in actor.Shards)
        {
            if (shard.PlaneSigns.Count != 2 || shard.AngularRates.Count != 2)
                throw new InvalidOperationException("Shard plane data is misaligned.");
            if (Math.Sign(shard.AngularRates[1]) != shard.PlaneSigns[1])
                throw new InvalidOperationException(
                    "Shard angular rate does not match plane sign."
                );
        }
    }
}
