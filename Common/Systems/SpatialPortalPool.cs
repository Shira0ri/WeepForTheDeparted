using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Systems;

internal sealed class SpatialPortalPool
{
    internal enum State : byte
    {
        Closed = 0,
        Open = 1,
    }

    internal enum ClearReason : byte
    {
        Expired = 0,
        FifoEvicted = 1,
        OutOfRange = 2,
        DomainSuppressed = 3,
        LifecycleReset = 4,
    }

    [StructLayout(LayoutKind.Auto)]
    internal struct Entry
    {
        public uint Id;
        public Vector2 Position;
        public float Angle;
        public State State;
        public int TicksLeft;

        // Client visual/juice animation state (0..1; always snaps to exact rest values).
        public float SpawnPopProgress;
        public float OpenProgress;
        public float CrackImpulse;
        public float RecoilProgress;
        public float FlareIntensity;
    }

    internal readonly struct EchoOrder
    {
        public int DelayTicks { get; init; }
        public int Beat { get; init; }
        public Vector2 Aim { get; init; }
        public int Damage { get; init; }
        public int CritChance { get; init; }
        public float KnockBack { get; init; }
        public int EchoIndex { get; init; }
        public int[] PhysicalHitNpcIds { get; init; }

        public EchoOrder WithDelay(int delayTicks) =>
            new()
            {
                DelayTicks = delayTicks,
                Beat = Beat,
                Aim = Aim,
                Damage = Damage,
                CritChance = CritChance,
                KnockBack = KnockBack,
                EchoIndex = EchoIndex,
                PhysicalHitNpcIds = PhysicalHitNpcIds,
            };
    }

    internal sealed class EchoQueue
    {
        private readonly List<EchoOrder> pending = new(8);

        public int Count => pending.Count;

        public void Enqueue(in EchoOrder order) => pending.Add(order);

        public void Clear() => pending.Clear();

        public void TickAndDrain(List<EchoOrder> ready)
        {
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                EchoOrder order = pending[i];
                int nextDelay = order.DelayTicks - 1;
                if (nextDelay <= 0)
                {
                    pending.RemoveAt(i);
                    ready.Add(order);
                }
                else
                {
                    pending[i] = order.WithDelay(nextDelay);
                }
            }
        }
    }

    internal sealed class FlashRateLimiter
    {
        private readonly uint[] recentTicks;
        private int count;

        public FlashRateLimiter(int maxPerSecond = WeepBalance.SpatialPortalMaxBrightFlashesPerSec)
        {
            recentTicks = new uint[Math.Max(1, maxPerSecond)];
        }

        public bool TryConsumeBrightFlash(uint currentTick)
        {
            int write = 0;
            for (int i = 0; i < count; i++)
            {
                if (unchecked(currentTick - recentTicks[i]) < 60u)
                    recentTicks[write++] = recentTicks[i];
            }

            count = write;
            if (count >= recentTicks.Length)
                return false;

            recentTicks[count++] = currentTick;
            return true;
        }

        public void Clear() => count = 0;
    }

    internal static class Geometry
    {
        private static readonly float[] AngleOffsets =
        [
            0f,
            0.38f,
            -0.38f,
            0.78f,
            -0.78f,
            1.18f,
            -1.18f,
            1.57f,
            -1.57f,
            2.15f,
            -2.15f,
            MathF.PI,
        ];

        public static float DistanceSegmentToPointSquared(Vector2 a, Vector2 b, Vector2 p)
        {
            Vector2 ab = b - a;
            float lenSq = ab.LengthSquared();
            if (lenSq <= 0.0001f)
                return Vector2.DistanceSquared(a, p);

            float t = MathHelper.Clamp(Vector2.Dot(p - a, ab) / lenSq, 0f, 1f);
            Vector2 closest = a + ab * t;
            return Vector2.DistanceSquared(closest, p);
        }

        public static bool IntersectsBladeSegment(
            Vector2 bladeStart,
            Vector2 bladeEnd,
            Vector2 portalCenter,
            float portalAngle,
            float halfLength,
            float hitRadius
        )
        {
            float radiusSq = hitRadius * hitRadius;
            if (DistanceSegmentToPointSquared(bladeStart, bladeEnd, portalCenter) <= radiusSq)
                return true;

            Vector2 axis = new(MathF.Cos(portalAngle), MathF.Sin(portalAngle));
            Vector2 endA = portalCenter - axis * halfLength;
            Vector2 endB = portalCenter + axis * halfLength;
            float tipRadiusSq = (hitRadius * 0.65f) * (hitRadius * 0.65f);
            return DistanceSegmentToPointSquared(bladeStart, bladeEnd, endA) <= tipRadiusSq
                || DistanceSegmentToPointSquared(bladeStart, bladeEnd, endB) <= tipRadiusSq;
        }

        public static bool TryResolveRingPosition(
            Vector2 ownerCenter,
            float baseAngle,
            float minRadius,
            float maxRadius,
            float radiusFraction,
            Func<Vector2, bool> isClear,
            out Vector2 resolved
        )
        {
            float primaryRadius = MathHelper.Lerp(
                minRadius,
                maxRadius,
                MathHelper.Clamp(radiusFraction, 0f, 1f)
            );
            ReadOnlySpan<float> radii = [primaryRadius, minRadius, 140f, 96f];

            for (int r = 0; r < radii.Length; r++)
            {
                float dist = radii[r];
                for (int a = 0; a < AngleOffsets.Length; a++)
                {
                    float theta = baseAngle + AngleOffsets[a];
                    Vector2 candidate =
                        ownerCenter + new Vector2(MathF.Cos(theta), MathF.Sin(theta)) * dist;
                    if (isClear(candidate))
                    {
                        resolved = candidate;
                        return true;
                    }
                }
            }

            resolved = ownerCenter;
            return false;
        }

        public static bool IsWithinScreenBox(
            Vector2 ownerCenter,
            Vector2 targetCenter,
            float halfWidth,
            float halfHeight
        ) =>
            MathF.Abs(targetCenter.X - ownerCenter.X) <= halfWidth
            && MathF.Abs(targetCenter.Y - ownerCenter.Y) <= halfHeight;
    }

    private const float SpawnPopStep = 1f / 8f;
    private const float OpenPopStep = 1f / 10f;
    private const float CrackDecayStep = 1f / 14f;
    private const float RecoilStep = 1f / 9f;
    private const float FlareDecayStep = 1f / 10f;

    private readonly List<Entry> entries;
    private readonly int maxCount;

    public SpatialPortalPool(int maxCount = WeepBalance.SpatialPortalMaxCount)
    {
        this.maxCount = Math.Max(1, maxCount);
        entries = new List<Entry>(this.maxCount);
    }

    public int Count => entries.Count;

    public Entry this[int index] => entries[index];

    public bool TryGetById(uint id, out Entry entry)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id == id)
            {
                entry = entries[i];
                return true;
            }
        }

        entry = default;
        return false;
    }

    public bool Spawn(uint id, Vector2 position, float angle, int idleTicks, out uint evictedId)
    {
        evictedId = 0u;
        if (entries.Count >= maxCount)
        {
            evictedId = entries[0].Id;
            entries.RemoveAt(0);
        }

        entries.Add(
            new Entry
            {
                Id = id,
                Position = position,
                Angle = angle,
                State = State.Closed,
                TicksLeft = Math.Max(1, idleTicks),
                SpawnPopProgress = 0f,
                OpenProgress = 0f,
                CrackImpulse = 0f,
                RecoilProgress = 1f,
                FlareIntensity = 0f,
            }
        );
        return evictedId != 0u;
    }

    public void RestoreSnapshotEntry(
        uint id,
        Vector2 position,
        float angle,
        State state,
        int ticksLeft
    )
    {
        if (entries.Count >= maxCount)
            entries.RemoveAt(0);

        bool isOpen = state == State.Open;
        entries.Add(
            new Entry
            {
                Id = id,
                Position = position,
                Angle = angle,
                State = state,
                TicksLeft = Math.Max(1, ticksLeft),
                SpawnPopProgress = 1f,
                OpenProgress = isOpen ? 1f : 0f,
                CrackImpulse = 0f,
                RecoilProgress = 1f,
                FlareIntensity = 0f,
            }
        );
    }

    public bool TryCrackOpen(uint id, int openTicks, out Vector2 position)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id != id || entries[i].State != State.Closed)
                continue;

            Entry e = entries[i];
            e.State = State.Open;
            e.TicksLeft = Math.Max(1, openTicks);
            e.OpenProgress = 0f;
            e.CrackImpulse = 1f;
            e.RecoilProgress = 1f;
            e.FlareIntensity = 1f;
            entries[i] = e;
            position = e.Position;
            return true;
        }

        position = default;
        return false;
    }

    public bool TriggerFlare(uint id, bool allowBrightFlash)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id != id)
                continue;

            Entry e = entries[i];
            e.RecoilProgress = 0f;
            e.FlareIntensity = allowBrightFlash ? 1f : 0.55f;
            entries[i] = e;
            return true;
        }

        return false;
    }

    public bool RemoveById(uint id)
    {
        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i].Id != id)
                continue;

            entries.RemoveAt(i);
            return true;
        }

        return false;
    }

    public void Clear() => entries.Clear();

    public void Tick(
        Vector2 ownerCenter,
        float maxDistPx,
        bool authorityMode,
        List<(uint Id, ClearReason Reason)>? removed
    )
    {
        float maxDistSq = maxDistPx * maxDistPx;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            Entry e = entries[i];
            e.TicksLeft--;
            AdvanceTweens(ref e);

            if (authorityMode)
            {
                if (e.TicksLeft <= 0)
                {
                    entries.RemoveAt(i);
                    removed?.Add((e.Id, ClearReason.Expired));
                    continue;
                }

                if (Vector2.DistanceSquared(ownerCenter, e.Position) > maxDistSq)
                {
                    entries.RemoveAt(i);
                    removed?.Add((e.Id, ClearReason.OutOfRange));
                    continue;
                }
            }
            else if (e.TicksLeft <= -30)
            {
                entries.RemoveAt(i);
                continue;
            }

            entries[i] = e;
        }
    }

    private static void AdvanceTweens(ref Entry e)
    {
        if (e.SpawnPopProgress < 1f)
            e.SpawnPopProgress = MathF.Min(1f, e.SpawnPopProgress + SpawnPopStep);

        if (e.State == State.Open && e.OpenProgress < 1f)
            e.OpenProgress = MathF.Min(1f, e.OpenProgress + OpenPopStep);

        if (e.CrackImpulse > 0f)
            e.CrackImpulse = MathF.Max(0f, e.CrackImpulse - CrackDecayStep);

        if (e.RecoilProgress < 1f)
            e.RecoilProgress = MathF.Min(1f, e.RecoilProgress + RecoilStep);

        if (e.FlareIntensity > 0f)
            e.FlareIntensity = MathF.Max(0f, e.FlareIntensity - FlareDecayStep);
    }

    public static void ComputeRenderScale(Entry entry, out float widthScale, out float heightScale)
    {
        float spawnPop = entry.SpawnPopProgress >= 1f ? 1f : EaseOutBack(entry.SpawnPopProgress);

        widthScale = 1f;
        heightScale = spawnPop;

        if (entry.State != State.Open)
            return;

        if (entry.OpenProgress < 1f)
        {
            float openEase = EaseOutBack(entry.OpenProgress);
            widthScale *= openEase;
            heightScale *= MathHelper.Lerp(1.20f, 1f, MathF.Min(1f, entry.OpenProgress * 1.4f));
        }

        if (entry.RecoilProgress < 1f)
        {
            float t = entry.RecoilProgress;
            float pinch =
                t < 0.30f
                    ? MathHelper.Lerp(1f, 0.65f, t / 0.30f)
                    : MathHelper.Lerp(0.65f, 1f, EaseOutBack((t - 0.30f) / 0.70f));
            widthScale *= pinch;
            heightScale *= 1f + (1f - pinch) * 0.25f;
        }

        if (entry.TicksLeft > 0 && entry.TicksLeft <= WeepBalance.SpatialPortalCollapseWarningTicks)
        {
            float collapseT =
                1f - (float)entry.TicksLeft / WeepBalance.SpatialPortalCollapseWarningTicks;
            widthScale *= MathHelper.Lerp(1f, 0.15f, EaseInQuad(collapseT));
        }
    }

    public static float EaseOutBack(float t)
    {
        if (t <= 0f)
            return 0f;
        if (t >= 1f)
            return 1f;

        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public static float EaseInQuad(float t)
    {
        float clamped = MathHelper.Clamp(t, 0f, 1f);
        return clamped * clamped;
    }
}
