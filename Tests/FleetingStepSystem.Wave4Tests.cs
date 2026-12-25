using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.GlobalProjectiles;

public sealed partial class FleetingStepSystem
{
    internal static void RunWave4RegressionTests()
    {
        var system = new FleetingStepSystem();
        try
        {
            system.ClearWorld();
            WindowExpired(-1);
            WindowExpired(Main.maxPlayers + 10);
            OnPlayerDisconnect(-1);
            OnPlayerDisconnect(Main.maxPlayers + 10);

            activeLeases[0] = true;
            expiredLeases[0] = true;
            OnPlayerDisconnect(0);
            if (activeLeases[0] || expiredLeases[0])
                throw new InvalidOperationException(
                    "FleetingStepSystem.OnPlayerDisconnect did not clear lease flags."
                );

            VerifyStaleLeaseDropped();
            VerifyRecycledProjectileIgnoresKill();
            VerifyBoundedGenerationPruning(system);
            VerifyPendingKeyProtectionAndHalfRangeGap(system);
        }
        finally
        {
            system.ClearWorld();
        }
    }

    private static void VerifyPendingKeyProtectionAndHalfRangeGap(FleetingStepSystem system)
    {
        system.ClearWorld();
        var pendingRef = new WeepProjectileRef(1, 77, ProjectileID.WoodenArrowFriendly, 5);
        var pendingKey = (pendingRef.Owner, pendingRef.Identity, pendingRef.Type);
        pending[pendingRef] = (
            new Snapshot(pendingRef, 1, Vector2.Zero, Vector2.Zero, 10, 0f, 0, 1, 1, 1),
            1u
        );
        lastKnownGeneration[pendingKey] = 5u;

        uint[] trickyGens = [0u, 0x80000000u, 0x55555555u, 0xAAAAAAAAu, uint.MaxValue, 1u];
        int identity = 10;
        for (int i = 0; i < trickyGens.Length; i++)
            lastKnownGeneration[((byte)0, identity++, ProjectileID.WoodenArrowFriendly)] =
                trickyGens[i];

        while (lastKnownGeneration.Count < MaxTrackedGenerations)
            lastKnownGeneration[((byte)0, identity++, ProjectileID.WoodenArrowFriendly)] =
                (uint)identity;

        latestObservedGeneration = 0x80000000u;
        PruneLastKnownGenerations();
        if (
            lastKnownGeneration.Count >= MaxTrackedGenerations
            || !lastKnownGeneration.TryGetValue(pendingKey, out uint kept)
            || kept != 5u
        )
            throw new InvalidOperationException(
                "FleetingStepSystem pruning dropped pending key or failed with 0x80000000 generation gap."
            );

        system.ClearWorld();
    }

    private static void VerifyBoundedGenerationPruning(FleetingStepSystem system)
    {
        var activeKey = ((byte)0, 1, (int)ProjectileID.WoodenArrowFriendly);
        lastKnownGeneration[activeKey] = 42;
        int nextIdentity = 2;
        while (lastKnownGeneration.Count < MaxTrackedGenerations)
        {
            lastKnownGeneration[((byte)0, nextIdentity, ProjectileID.WoodenArrowFriendly)] =
                (uint)nextIdentity;
            nextIdentity++;
        }

        var activeKeys = new HashSet<(byte Owner, int Identity, int Type)> { activeKey };
        PruneLastKnownGenerationsCore(activeKeys);
        if (
            lastKnownGeneration.Count >= MaxTrackedGenerations
            || !lastKnownGeneration.TryGetValue(activeKey, out uint kept)
            || kept != 42
        )
            throw new InvalidOperationException(
                "FleetingStepSystem pruning wiped active entry or failed to free capacity."
            );

        system.Unload();
        if (lastKnownGeneration.Count != 0)
            throw new InvalidOperationException(
                "FleetingStepSystem.Unload did not clear tracked generations."
            );
    }

    private static void VerifyStaleLeaseDropped()
    {
        lease = 5;
        using var stale = new MemoryStream();
        using var w = new BinaryWriter(stale);
        WriteSingleSnapshot(w, packetLease: 4, gen: 1, phase: 1);
        stale.Position = 0;
        using var r = new BinaryReader(stale);
        ReceiveProjectiles(r);
        if (pending.Count != 0)
            throw new InvalidOperationException("Stale FleetingStep lease was accepted.");
    }

    private static void VerifyRecycledProjectileIgnoresKill()
    {
        var freshState = new FleetingStepProjectile();
        var killSnap = new Snapshot(
            new WeepProjectileRef(0, 12, ProjectileID.WoodenArrowFriendly, 9),
            3,
            Vector2.Zero,
            Vector2.Zero,
            10,
            0f,
            0,
            1,
            1,
            1
        );
        if (killSnap.ShouldApply(freshState, lastGen: 0))
            throw new InvalidOperationException(
                "FleetingStep allowed Phase 3 kill on an unenrolled recycled projectile."
            );

        var releaseSnap = killSnap with { Phase = 0 };
        if (releaseSnap.ShouldApply(freshState, lastGen: 0))
            throw new InvalidOperationException(
                "FleetingStep allowed Phase 0 release on an unenrolled recycled projectile."
            );

        var staleFreeze = killSnap with
        {
            Phase = 1,
            Ref = new WeepProjectileRef(0, 12, ProjectileID.WoodenArrowFriendly, 5),
        };
        if (staleFreeze.ShouldApply(freshState, lastGen: 5))
            throw new InvalidOperationException(
                "FleetingStep allowed stale generation freeze on a recycled projectile."
            );
        if (!staleFreeze.ShouldApply(freshState, lastGen: 4))
            throw new InvalidOperationException(
                "FleetingStep rejected valid newer generation freeze."
            );
    }

    private static void WriteSingleSnapshot(BinaryWriter w, uint packetLease, uint gen, byte phase)
    {
        w.Write(1u);
        w.Write(1u);
        w.Write(packetLease);
        w.Write((ushort)1);
        new WeepProjectileRef(0, 1, ProjectileID.WoodenArrowFriendly, gen).Write(w);
        w.Write(phase);
        w.Write(0f);
        w.Write(0f);
        w.Write(0f);
        w.Write(0f);
        w.Write(10);
        w.Write(0f);
        w.Write((short)0);
        w.Write((sbyte)1);
    }
}
