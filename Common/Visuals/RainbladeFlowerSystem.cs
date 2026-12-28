using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Configs;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class RainbladeFlowerSystem
{
    private sealed class Flower
    {
        internal Vector2 Center;
        internal ushort Target;
        internal uint Generation;
        internal int Owner;
        internal float Age;
        internal float TotalDuration;
        internal float Diameter;
        internal float SlashAngle;
        internal bool HasTarget;
        internal bool CoreActive = true;
        internal RainbladeFlowerTimeline.FlowerState State;
        internal RainbladeFlowerAuraData Aura = null!;
    }

    internal static int ComputeFlowerSeed(
        int owner,
        byte variant,
        ushort target,
        uint generation,
        Vector2 center
    )
    {
        uint hash = 0x9E3779B9u;
        hash = MixSeed(hash, unchecked((uint)owner));
        hash = MixSeed(hash, variant);
        hash = MixSeed(hash, target);
        hash = MixSeed(hash, generation);
        hash = MixSeed(hash, unchecked((uint)(int)MathF.Round(center.X)));
        hash = MixSeed(hash, unchecked((uint)(int)MathF.Round(center.Y)));
        return unchecked((int)hash);
    }

    private static uint MixSeed(uint hash, uint value)
    {
        unchecked
        {
            hash ^= value + 0x9E3779B9u;
            hash ^= hash >> 16;
            hash *= 0x85EBCA6Bu;
            hash ^= hash >> 13;
            hash *= 0xC2B2AE35u;
            return hash ^ (hash >> 16);
        }
    }

    internal const int MaxActiveFlowers = 16;
    private static readonly List<Flower> Flowers = new(8);

    internal static int ActiveFlowerCount => Flowers.Count;

    internal static int SelectFlowerEvictionIndex(
        IReadOnlyList<(float Age, float TotalDuration)> flowers
    )
    {
        if (flowers.Count == 0)
            return -1;

        int oldestFading = -1;
        float oldestFadingTick = -1f;
        int oldestAny = 0;
        float oldestAnyTick = RainbladeFlowerTimeline.NormalizedTick(
            flowers[0].Age,
            flowers[0].TotalDuration
        );

        for (int i = 0; i < flowers.Count; i++)
        {
            float tick = RainbladeFlowerTimeline.NormalizedTick(
                flowers[i].Age,
                flowers[i].TotalDuration
            );
            if (tick > oldestAnyTick)
            {
                oldestAnyTick = tick;
                oldestAny = i;
            }
            if (tick >= RainbladeFlowerTuning.PetalFadeStartTick && tick > oldestFadingTick)
            {
                oldestFadingTick = tick;
                oldestFading = i;
            }
        }

        return oldestFading >= 0 ? oldestFading : oldestAny;
    }

    private static void EnforceFlowerCap()
    {
        while (Flowers.Count >= MaxActiveFlowers)
        {
            int index = SelectFlowerEvictionIndex(Flowers);
            if (index < 0)
                break;
            Flowers.RemoveAt(index);
        }
    }

    private static int SelectFlowerEvictionIndex(IReadOnlyList<Flower> flowers)
    {
        if (flowers.Count == 0)
            return -1;
        int oldestFading = -1;
        float oldestFadingTick = -1f;
        int oldestAny = 0;
        float oldestAnyTick = RainbladeFlowerTimeline.NormalizedTick(
            flowers[0].Age,
            flowers[0].TotalDuration
        );
        for (int i = 0; i < flowers.Count; i++)
        {
            float tick = RainbladeFlowerTimeline.NormalizedTick(
                flowers[i].Age,
                flowers[i].TotalDuration
            );
            UpdateEvictionCandidate(
                i,
                tick,
                ref oldestAny,
                ref oldestAnyTick,
                ref oldestFading,
                ref oldestFadingTick
            );
        }
        return oldestFading >= 0 ? oldestFading : oldestAny;
    }

    internal static void UpdateEvictionCandidate(
        int index,
        float tick,
        ref int oldestAny,
        ref float oldestAnyTick,
        ref int oldestFading,
        ref float oldestFadingTick
    )
    {
        if (tick > oldestAnyTick)
        {
            oldestAnyTick = tick;
            oldestAny = index;
        }
        if (tick >= RainbladeFlowerTuning.PetalFadeStartTick && tick > oldestFadingTick)
        {
            oldestFadingTick = tick;
            oldestFading = index;
        }
    }

    internal static void Load() => LoadDrawAssets();

    internal static bool IsEnabled() =>
        WeepClientConfig.Instance?.EnableRainbladeFlowerEffects ?? true;

    internal static bool ShouldCreate(ushort target) => ShouldCreate(target, IsEnabled());

    internal static bool ShouldCreate(ushort target, bool enabled) =>
        !Main.dedServ && enabled && target < Main.maxNPCs;

    internal static float ClampDiameter(Vector2 size) =>
        MathHelper.Clamp(
            Math.Max(size.X, size.Y) * RainbladeFlowerTuning.TargetDiameterScale,
            RainbladeFlowerTuning.MinDiameter,
            RainbladeFlowerTuning.MaxDiameter
        );

    internal static float MaximumTipSpan(float diameter)
    {
        float maxSquared = 0f;
        float radius = diameter * 0.5f;
        foreach (float angleA in RainbladeFlowerTuning.PetalAngles)
        {
            Vector2 a = angleA.ToRotationVector2() * radius;
            foreach (float angleB in RainbladeFlowerTuning.PetalAngles)
            {
                Vector2 b = angleB.ToRotationVector2() * radius;
                maxSquared = Math.Max(maxSquared, Vector2.DistanceSquared(a, b));
            }
        }
        return MathF.Sqrt(maxSquared);
    }

    internal static float PetalRadius(float diameter) => diameter * 0.5f / MaximumTipSpan(1f);

    internal static bool CoreFootprintsOverlap(
        Vector2 centerA,
        float diameterA,
        Vector2 centerB,
        float diameterB
    )
    {
        float radius =
            (PetalRadius(diameterA) + PetalRadius(diameterB))
            * RainbladeFlowerTuning.CoreDiameterRatio
            * RainbladeFlowerTuning.CoreDiamondHalfWidthRatio
            * RainbladeFlowerTuning.CoreHaloScale;
        return Vector2.DistanceSquared(centerA, centerB) <= radius * radius;
    }

    internal static bool ShouldReplaceCore(
        bool active,
        float age,
        float totalDuration,
        Vector2 oldCenter,
        float oldDiameter,
        Vector2 newCenter,
        float newDiameter
    )
    {
        float tick = RainbladeFlowerTimeline.NormalizedTick(age, totalDuration);
        return active
            && tick >= RainbladeFlowerTuning.PetalFadeStartTick
            && tick < RainbladeFlowerTuning.DiamondEndTick
            && CoreFootprintsOverlap(oldCenter, oldDiameter, newCenter, newDiameter);
    }

    internal static void SpawnFromRainbladeImpact(
        byte variant,
        int owner,
        Vector2 center,
        ushort target,
        uint generation,
        Vector2 size,
        float slashAngle,
        float holdSpeedScale
    )
    {
        if (ShouldCreate(target) && CanPresentOwner(owner))
            Spawn(owner, variant, center, target, generation, size, slashAngle, holdSpeedScale);
    }

    internal static float ComputeTotalDuration(byte variant, float holdSpeedScale)
    {
        float safeHoldScale =
            float.IsFinite(holdSpeedScale) && holdSpeedScale > 0f
                ? MathF.Max(0.01f, holdSpeedScale)
                : 1f;
        return MathF.Max(
            1e-2f,
            RainbladeFlowerTuning.TotalSeconds
                * RainbladeFlowerTuning.HoldScale(variant)
                * safeHoldScale
        );
    }

    private static void Spawn(
        int owner,
        byte variant,
        Vector2 center,
        ushort target,
        uint generation,
        Vector2 size,
        float slashAngle,
        float holdSpeedScale
    )
    {
        float diameter = ClampDiameter(size) * RainbladeFlowerTuning.DiameterScale(variant);
        float totalDuration = ComputeTotalDuration(variant, holdSpeedScale);
        ReplaceOverlappingCores(center, diameter);
        EnforceFlowerCap();
        Flowers.Add(
            new Flower
            {
                Owner = owner,
                Aura = RainbladeFlowerAura.CreateAura(
                    ComputeFlowerSeed(owner, variant, target, generation, center)
                ),
                Center = center,
                Target = target,
                Generation = generation,
                HasTarget = true,
                Diameter = diameter,
                SlashAngle = slashAngle,
                TotalDuration = totalDuration,
                State = RainbladeFlowerTimeline.EvaluateTimelineAtAge(0f, totalDuration),
            }
        );
    }

    private static void ReplaceOverlappingCores(Vector2 center, float diameter)
    {
        for (int i = 0; i < Flowers.Count; i++)
        {
            Flower prior = Flowers[i];
            if (
                ShouldReplaceCore(
                    prior.CoreActive,
                    prior.Age,
                    prior.TotalDuration,
                    prior.Center,
                    prior.Diameter,
                    center,
                    diameter
                )
            )
                prior.CoreActive = false;
        }
    }

    internal static void Update()
    {
        if (Main.gameMenu)
        {
            Flowers.Clear();
            return;
        }

        for (int i = Flowers.Count - 1; i >= 0; i--)
        {
            Flower flower = Flowers[i];
            FollowTarget(flower);
            flower.Age += 1f / RainbladeFlowerTuning.TicksPerSecond;
            flower.State = RainbladeFlowerTimeline.EvaluateTimelineAtAge(
                flower.Age,
                flower.TotalDuration
            );
            ShedPetal(flower);
            if (flower.Age >= flower.TotalDuration)
                Flowers.RemoveAt(i);
        }
    }

    private static void FollowTarget(Flower flower)
    {
        if (
            !flower.HasTarget
            || RainbladeFlowerTimeline.NormalizedTick(flower.Age, flower.TotalDuration)
                >= RainbladeFlowerTuning.PetalFadeStartTick
        )
        {
            flower.HasTarget = false;
            return;
        }

        NPC target = Main.npc[flower.Target];
        if (
            target.active
            && target.life > 0
            && WeepVisualHost.TryGetNpcGeneration(target, out uint generation)
            && generation == flower.Generation
        )
            flower.Center = target.Center;
        else
            flower.HasTarget = false;
    }

    private static bool CanPresentOwner(int ownerIndex)
    {
        if (ownerIndex < 0 || ownerIndex >= Main.maxPlayers)
            return false;
        Player owner = Main.player[ownerIndex];
        return owner.active
            && (owner.whoAmI == Main.myPlayer || WeepVisualHost.CanPresentPlayer(owner));
    }

    internal static void Reset() => Flowers.Clear();

    internal static void Unload()
    {
        Flowers.Clear();
        UnloadDrawAssets();
    }
}
