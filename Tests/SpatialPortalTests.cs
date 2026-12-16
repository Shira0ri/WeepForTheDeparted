using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Tests;

internal static class SpatialPortalTests
{
    public static void Run()
    {
        VerifyFifoEvictionAtCapNine();
        VerifyCrackThenCutAndOpenExpiry();
        VerifyDistanceCullAndIdleExpiry();
        VerifyRapidDoubleHitReturnsToExactRestScale();
        VerifyWcagBrightFlashLimiter();
        VerifyStaggeredEchoQueueTiming();
        VerifyRingPlacementFallbackAndBladeIntersection();
    }

    private static void VerifyFifoEvictionAtCapNine()
    {
        var pool = new SpatialPortalPool(WeepBalance.SpatialPortalMaxCount);
        for (uint i = 1; i <= 9; i++)
        {
            bool evicted = pool.Spawn(i, new Vector2(i * 20f, 0f), 1.5f, 900, out uint evictedId);
            Assert(!evicted && evictedId == 0u, "Portals 1..9 must not evict.");
        }

        Assert(pool.Count == 9, "Pool must hold 9 portals.");
        bool tenthEvicted = pool.Spawn(
            10u,
            new Vector2(200f, 0f),
            1.5f,
            900,
            out uint tenthEvictedId
        );
        Assert(tenthEvicted && tenthEvictedId == 1u, "10th portal must evict oldest (FIFO id=1).");
        Assert(pool.Count == 9, "Pool count must remain 9 after FIFO eviction.");
        Assert(!pool.TryGetById(1u, out _), "Evicted id=1 must be gone.");
        Assert(pool.TryGetById(10u, out _), "New id=10 must be present.");
    }

    private static void VerifyCrackThenCutAndOpenExpiry()
    {
        var pool = new SpatialPortalPool();
        pool.Spawn(1u, new Vector2(200f, 0f), MathHelper.PiOver2, 900, out _);

        Assert(
            pool.TryGetById(1u, out var closed) && closed.State == SpatialPortalPool.State.Closed,
            "Newly spawned portal must start Closed."
        );

        bool cracked = pool.TryCrackOpen(
            1u,
            WeepBalance.SpatialPortalOpenDurationTicks,
            out Vector2 pos
        );
        Assert(cracked && pos == new Vector2(200f, 0f), "First hit must crack portal open.");
        Assert(
            !pool.TryCrackOpen(1u, WeepBalance.SpatialPortalOpenDurationTicks, out _),
            "Already-open portal must not crack open a second time."
        );

        var removed = new List<(uint Id, SpatialPortalPool.ClearReason Reason)>();
        for (int t = 0; t < WeepBalance.SpatialPortalOpenDurationTicks; t++)
            pool.Tick(Vector2.Zero, WeepBalance.SpatialPortalMaxDistancePx, true, removed);

        Assert(pool.Count == 0, "Open portal must expire after 180 ticks (3s).");
        Assert(
            removed.Count == 1
                && removed[0].Id == 1u
                && removed[0].Reason == SpatialPortalPool.ClearReason.Expired,
            "Expiry must report Expired reason."
        );
    }

    private static void VerifyDistanceCullAndIdleExpiry()
    {
        var pool = new SpatialPortalPool();
        pool.Spawn(1u, new Vector2(1400f, 0f), MathHelper.PiOver2, 900, out _);
        pool.Spawn(2u, new Vector2(200f, 0f), MathHelper.PiOver2, 2, out _);

        var removed = new List<(uint Id, SpatialPortalPool.ClearReason Reason)>();
        pool.Tick(Vector2.Zero, WeepBalance.SpatialPortalMaxDistancePx, true, removed);
        Assert(
            removed.Count == 1
                && removed[0].Id == 1u
                && removed[0].Reason == SpatialPortalPool.ClearReason.OutOfRange,
            "Portal >1 screen away must cull with OutOfRange."
        );

        removed.Clear();
        pool.Tick(Vector2.Zero, WeepBalance.SpatialPortalMaxDistancePx, true, removed);
        Assert(
            removed.Count == 1
                && removed[0].Id == 2u
                && removed[0].Reason == SpatialPortalPool.ClearReason.Expired,
            "Closed portal reaching 0 idle ticks must expire."
        );
    }

    private static void VerifyRapidDoubleHitReturnsToExactRestScale()
    {
        var pool = new SpatialPortalPool();
        pool.Spawn(1u, new Vector2(200f, 0f), MathHelper.PiOver2, 900, out _);
        pool.TryCrackOpen(1u, 180, out _);

        // Settle spawn & crack-open tweens first.
        for (int t = 0; t < 20; t++)
            pool.Tick(Vector2.Zero, 1150f, false, null);

        // Fire two rapid hits 2 ticks apart (game-feel Step 7 double-hit check).
        pool.TriggerFlare(1u, allowBrightFlash: true);
        pool.Tick(Vector2.Zero, 1150f, false, null);
        pool.Tick(Vector2.Zero, 1150f, false, null);
        pool.TriggerFlare(1u, allowBrightFlash: true);

        // Advance past recoil + flare decay while still outside collapse warning window.
        for (int t = 0; t < 20; t++)
            pool.Tick(Vector2.Zero, 1150f, false, null);

        Assert(pool.TryGetById(1u, out var settled), "Portal should still be active.");
        SpatialPortalPool.ComputeRenderScale(settled, out float w, out float h);
        Assert(
            MathF.Abs(w - 1f) < 0.0001f && MathF.Abs(h - 1f) < 0.0001f,
            $"Rapid double-hit scale must return to exact (1, 1); got ({w}, {h})."
        );
        Assert(settled.FlareIntensity == 0f, "Flare intensity must decay to exact 0.");
    }

    private static void VerifyWcagBrightFlashLimiter()
    {
        var limiter = new SpatialPortalPool.FlashRateLimiter(3);
        Assert(limiter.TryConsumeBrightFlash(10u), "Flash 1 within 1s allowed.");
        Assert(limiter.TryConsumeBrightFlash(20u), "Flash 2 within 1s allowed.");
        Assert(limiter.TryConsumeBrightFlash(30u), "Flash 3 within 1s allowed.");
        Assert(
            !limiter.TryConsumeBrightFlash(40u),
            "4th bright flash within 60 ticks must be throttled."
        );
        Assert(
            limiter.TryConsumeBrightFlash(71u),
            "Bright flash recovers once oldest exits 60-tick window."
        );
    }

    private static void VerifyStaggeredEchoQueueTiming()
    {
        var queue = new SpatialPortalPool.EchoQueue();
        queue.Enqueue(
            new SpatialPortalPool.EchoOrder
            {
                DelayTicks = 2,
                EchoIndex = 1,
                Damage = 40,
            }
        );
        queue.Enqueue(
            new SpatialPortalPool.EchoOrder
            {
                DelayTicks = 5,
                EchoIndex = 2,
                Damage = 40,
            }
        );

        var ready = new List<SpatialPortalPool.EchoOrder>();
        queue.TickAndDrain(ready);
        Assert(ready.Count == 0, "Tick 1: no echoes should fire yet.");

        queue.TickAndDrain(ready);
        Assert(ready.Count == 1 && ready[0].EchoIndex == 1, "Tick 2: Echo 1 must fire.");

        ready.Clear();
        queue.TickAndDrain(ready);
        queue.TickAndDrain(ready);
        Assert(ready.Count == 0, "Ticks 3-4: Echo 2 still waiting.");

        queue.TickAndDrain(ready);
        Assert(ready.Count == 1 && ready[0].EchoIndex == 2, "Tick 5: Echo 2 must fire.");
        Assert(queue.Count == 0, "Queue should be empty after all echoes drain.");
    }

    private static void VerifyRingPlacementFallbackAndBladeIntersection()
    {
        // Reject everything farther than 120 px so solver must step inward to 96 px.
        bool ok = SpatialPortalPool.Geometry.TryResolveRingPosition(
            Vector2.Zero,
            0f,
            WeepBalance.SpatialPortalMinRingPx,
            WeepBalance.SpatialPortalMaxRingPx,
            0.5f,
            static pos => pos.Length() <= 120f,
            out Vector2 resolved
        );
        Assert(
            ok && MathF.Abs(resolved.Length() - 96f) < 1f,
            "Tight terrain must fall back to 96 px ring."
        );

        bool hitCenter = SpatialPortalPool.Geometry.IntersectsBladeSegment(
            Vector2.Zero,
            new Vector2(200f, 0f),
            new Vector2(150f, 30f),
            MathHelper.PiOver2,
            WeepBalance.SpatialPortalTearHalfLengthPx,
            WeepBalance.SpatialPortalHitRadiusPx
        );
        Assert(hitCenter, "Blade passing within hit radius of portal must intersect.");

        bool missFar = SpatialPortalPool.Geometry.IntersectsBladeSegment(
            Vector2.Zero,
            new Vector2(100f, 0f),
            new Vector2(260f, 180f),
            MathHelper.PiOver2,
            WeepBalance.SpatialPortalTearHalfLengthPx,
            WeepBalance.SpatialPortalHitRadiusPx
        );
        Assert(!missFar, "Distant portal must not intersect blade segment.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException($"SpatialPortalTests failed: {message}");
    }
}
