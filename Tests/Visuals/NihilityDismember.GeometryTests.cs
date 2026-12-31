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
            VerifyMiniCutIsolationAndPlaneRemoval();
            VerifyCaptureGenerationMatch();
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
        NihilityDismemberGeometry.PartitionShards(
            actor,
            new SeverPlane { UnitNormal = Vector2.UnitX }
        );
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

    private static void VerifyMiniCutIsolationAndPlaneRemoval()
    {
        ResetSession();
        var actor = new SeveredActor
        {
            Slot = 7,
            CasterSlot = -1,
            CastId = 0,
            SnapshotWidth = 128,
            SnapshotHeight = 128,
        };
        actor.Shards.Add(
            new SeverShard
            {
                Polygon = [new(-64, -64), new(64, -64), new(64, 64), new(-64, 64)],
                CenterOfMass = Vector2.Zero,
            }
        );
        var mini = new SeveredActor
        {
            Slot = 7,
            CasterSlot = MiniCutCasterSlot,
            CastId = 0,
        };
        Actors.Add(mini);
        Actors.Add(actor);
        if (!ReferenceEquals(GetEntry(7), actor))
            throw new InvalidOperationException(
                "GetEntry did not prefer non-mini-cut cast:0 actor."
            );

        NihilityDismemberGeometry.AppendPlane(
            actor,
            Vector2.Zero,
            0f,
            0,
            durationTicks: 20,
            isMiniCut: true
        );
        NihilityDismemberGeometry.AppendPlane(actor, Vector2.Zero, 0.5f, 0, isMiniCut: false);
        NihilityDismemberGeometry.AppendPlane(
            actor,
            Vector2.Zero,
            1.2f,
            0,
            durationTicks: 20,
            isMiniCut: true
        );
        AssertShardPlaneAlignment(actor, 3);
        NihilityDismemberGeometry.RemovePlaneAt(actor, 0);
        AssertShardPlaneAlignment(actor, 2);
        if (actor.Planes[0].IsMiniCut)
            throw new InvalidOperationException("RemovePlaneAt removed wrong plane index.");
        ResetSession();
    }

    private static void AssertShardPlaneAlignment(SeveredActor actor, int expectedPlanes)
    {
        if (actor.Planes.Count != expectedPlanes)
            throw new InvalidOperationException(
                $"Expected {expectedPlanes} planes, got {actor.Planes.Count}."
            );
        foreach (SeverShard shard in actor.Shards)
        {
            if (
                shard.PlaneSigns.Count != expectedPlanes
                || shard.AngularRates.Count != expectedPlanes
            )
                throw new InvalidOperationException(
                    "Shard PlaneSigns/AngularRates drifted from actor.Planes."
                );
        }
    }

    private static void VerifyCaptureGenerationMatch()
    {
        if (!IsCaptureGenerationMatch(0, 7, isMultiplayerClient: false))
            throw new InvalidOperationException("Actor generation 0 must match any NPC.");
        if (!IsCaptureGenerationMatch(5, 5, isMultiplayerClient: false))
            throw new InvalidOperationException("Matching generations must match.");
        if (IsCaptureGenerationMatch(5, 6, isMultiplayerClient: false))
            throw new InvalidOperationException("Mismatched generations must fail.");
        if (IsCaptureGenerationMatch(5, 0, isMultiplayerClient: false))
            throw new InvalidOperationException("SP/Server must reject npcGeneration 0.");
        if (!IsCaptureGenerationMatch(5, 0, isMultiplayerClient: true))
            throw new InvalidOperationException("MP client must allow pre-sync npcGeneration 0.");
    }
}
