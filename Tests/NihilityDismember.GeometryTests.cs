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
            VerifyCasterCastIsolation();
            VerifyGenerationAndServerGuards();
            VerifyCaptureThrottle();
        }
        finally
        {
            Main.rand = saved;
            ResetSession();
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

    private static void VerifyCasterCastIsolation()
    {
        ResetSession();
        var a = new SeveredActor
        {
            Slot = 4,
            CasterSlot = 1,
            CastId = 9,
        };
        var b = new SeveredActor
        {
            Slot = 4,
            CasterSlot = 2,
            CastId = 9,
        };
        Actors.Add(a);
        Actors.Add(b);
        if (a.TargetKey == b.TargetKey)
            throw new InvalidOperationException("TargetKey collided across casters.");
        if (!ReferenceEquals(FindActor(4, 1, 9), a) || !ReferenceEquals(FindActor(4, 2, 9), b))
            throw new InvalidOperationException("FindActor failed to isolate CasterSlot.");
        RemoveCast(1, 9);
        if (CurrentActorCount() != 1 || !ReferenceEquals(Actors[0], b))
            throw new InvalidOperationException("RemoveCast(caster, cast) removed wrong actor.");
        RemoveCast(9);
        if (CurrentActorCount() != 0)
            throw new InvalidOperationException("RemoveCast(cast) did not clear matching cast.");
    }

    private static int CurrentActorCount() => Actors.Count;

    private static void VerifyGenerationAndServerGuards()
    {
        if (!IsGenerationMatch(0, 7) || !IsGenerationMatch(5, 5) || IsGenerationMatch(5, 6))
            throw new InvalidOperationException("IsGenerationMatch invariant failed.");
        bool savedDedServ = Main.dedServ;
        try
        {
            Main.dedServ = true;
            var npc = new NPC { active = true };
            if (TriggerGroup(npc, Vector2.Zero, 0f) || groupBuffer.Count != 0)
                throw new InvalidOperationException(
                    "TriggerGroup ran or leaked buffer on dedServ."
                );
        }
        finally
        {
            Main.dedServ = savedDedServ;
        }
    }

    private static void VerifyCaptureThrottle()
    {
        var fresh = new SeveredActor { SnapshotWidth = 64, HasSnapshot = false };
        if (!NihilityDismemberRender.ShouldCaptureActor(fresh))
            throw new InvalidOperationException("Uncaptured actor should require capture.");

        var full = new SeveredActor
        {
            SnapshotWidth = 64,
            HasSnapshot = true,
            LastCaptureAge = 0,
            Age = 10,
        };
        full.Planes.Add(new SeverPlane { IsMiniCut = false });
        if (NihilityDismemberRender.ShouldCaptureActor(full))
            throw new InvalidOperationException("Captured full dismember should not recapture.");

        var mini = new SeveredActor
        {
            SnapshotWidth = 64,
            HasSnapshot = true,
            LastCaptureAge = 0,
            Age = 1,
        };
        mini.Planes.Add(new SeverPlane { IsMiniCut = true });
        if (NihilityDismemberRender.ShouldCaptureActor(mini))
            throw new InvalidOperationException(
                "Pure mini-cut should be throttled inside interval."
            );
        mini.Age = 10;
        if (!NihilityDismemberRender.ShouldCaptureActor(mini))
            throw new InvalidOperationException("Pure mini-cut should recapture after interval.");
    }
}
