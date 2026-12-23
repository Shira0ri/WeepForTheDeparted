using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed partial class RainbladeFlowerSystem : ModSystem
{
    private sealed class Flower
    {
        internal Vector2 Center;
        internal ushort Target;
        internal uint Generation;
        internal int Owner;
        internal float Age;
        internal float BreakupAt;
        internal float RevealAt;
        internal float Diameter;
        internal float SlashAngle;
        internal bool HasTarget;
        internal bool CoreActive = true;
        internal AuraData Aura = null!;
    }

    internal sealed class AuraData
    {
        internal float FlowerTilt;
        internal AuraStrand[] Tendrils = Array.Empty<AuraStrand>();
        internal AuraStrand[] Bolts = Array.Empty<AuraStrand>();
        internal float[] NeedleAngles = new float[RainbladeFlowerTuning.NeedleCount];
        internal float[] NeedleRadii = new float[RainbladeFlowerTuning.NeedleCount];
    }

    internal sealed class AuraStrand
    {
        internal float Angle,
            Reach,
            Root,
            Width,
            Curve;
        internal float ForkAngleOffset,
            ForkLength;
        internal int ForkSegment = -1;
        internal float SparkAngle,
            SparkStartScale,
            SparkEndScale;
        internal float[] Kinks = Array.Empty<float>();
        internal float[] Steps = Array.Empty<float>();
        internal float[] Erosion = Array.Empty<float>();
        internal float[] ForkKinks = Array.Empty<float>();
    }

    internal static int ComputeFlowerSeed(
        int owner,
        byte variant,
        ushort target,
        uint generation,
        Vector2 center
    )
    {
        uint hash = RainbladeFlowerTuning.HashSeed;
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
            hash ^= value + RainbladeFlowerTuning.HashSeed;
            hash ^= hash >> RainbladeFlowerTuning.HashShiftA;
            hash *= RainbladeFlowerTuning.HashMulA;
            hash ^= hash >> RainbladeFlowerTuning.HashShiftB;
            hash *= RainbladeFlowerTuning.HashMulB;
            return hash ^ (hash >> RainbladeFlowerTuning.HashShiftA);
        }
    }

    private sealed class AuraRandom
    {
        private uint state;

        internal AuraRandom(int seed) =>
            state = seed == 0 ? RainbladeFlowerTuning.AuraSeedFallback : unchecked((uint)seed);

        internal float Next()
        {
            state ^= state << RainbladeFlowerTuning.AuraShiftA;
            state ^= state >> RainbladeFlowerTuning.AuraShiftB;
            state ^= state << RainbladeFlowerTuning.AuraShiftC;
            return (state >> RainbladeFlowerTuning.AuraRandomDiscardBits)
                * RainbladeFlowerTuning.AuraRandomScale;
        }
    }

    private static float Range(AuraRandom random, float min, float max) =>
        MathHelper.Lerp(min, max, random.Next());

    private static int RandomInt(AuraRandom random, int min, int max) =>
        min + (int)(random.Next() * (max - min + 1));

    private static float RandomSign(AuraRandom random) => random.Next() < 0.5f ? -1f : 1f;

    private static void Shuffle(AuraRandom random, int[] indices)
    {
        for (int i = indices.Length - 1; i > 0; i--)
        {
            int j = RandomInt(random, 0, i);
            (indices[i], indices[j]) = (indices[j], indices[i]);
        }
    }

    internal static AuraData CreateAura(int seed)
    {
        var random = new AuraRandom(seed);
        var aura = new AuraData
        {
            FlowerTilt = Range(
                random,
                -RainbladeFlowerTuning.FlowerTiltMax,
                RainbladeFlowerTuning.FlowerTiltMax
            ),
        };
        int count = RandomInt(
            random,
            RainbladeFlowerTuning.TendrilMinCount,
            RainbladeFlowerTuning.TendrilMaxCount
        );
        aura.Tendrils = new AuraStrand[count];
        int[] valleys = new int[RainbladeFlowerTuning.PetalAngles.Length];
        for (int i = 0; i < valleys.Length; i++)
            valleys[i] = i;
        Shuffle(random, valleys);
        for (int i = 0; i < count; i++)
        {
            bool extra = i >= valleys.Length;
            int valley = extra ? RandomInt(random, 0, valleys.Length - 1) : valleys[i];
            float jitter = Range(
                random,
                -RainbladeFlowerTuning.ValleyJitter,
                RainbladeFlowerTuning.ValleyJitter
            );
            aura.Tendrils[i] = CreateTendril(
                random,
                RainbladeFlowerTuning.PetalAngles[valley]
                    + aura.FlowerTilt
                    + MathHelper.ToRadians(RainbladeFlowerTuning.ValleyAngle + jitter)
            );
        }
        ConfigureTendrilForks(random, aura.Tendrils);
        CreateBoltsAndNeedles(random, aura);
        return aura;
    }

    private static void ConfigureTendrilForks(AuraRandom random, AuraStrand[] strands)
    {
        foreach (AuraStrand strand in strands)
        {
            strand.ForkSegment = RandomInt(
                random,
                RainbladeFlowerTuning.TendrilForkMinSegment,
                RainbladeFlowerTuning.TendrilForkMaxSegment
            );
            strand.ForkAngleOffset =
                RandomSign(random)
                * Range(
                    random,
                    RainbladeFlowerTuning.TendrilForkMinAngle,
                    RainbladeFlowerTuning.TendrilForkMaxAngle
                );
            strand.ForkLength = Range(
                random,
                RainbladeFlowerTuning.BoltForkMinLength,
                RainbladeFlowerTuning.BoltForkMaxLength
            );
            strand.ForkKinks = CreateTendrilKinks(
                random,
                RainbladeFlowerTuning.TendrilForkSegments
            );
        }
    }

    private static float[] CreateTendrilKinks(AuraRandom random, int segments)
    {
        float[] kinks = new float[segments + 1];
        for (int i = 1; i < segments; i++)
            kinks[i] =
                kinks[i - 1] * RainbladeFlowerTuning.TendrilKinkMemory
                + Range(
                    random,
                    RainbladeFlowerTuning.TendrilMinKink,
                    RainbladeFlowerTuning.TendrilMaxKink
                ) * RandomSign(random);
        return kinks;
    }

    private static AuraStrand CreateTendril(AuraRandom random, float angle)
    {
        var strand = new AuraStrand
        {
            Angle = angle,
            Reach = Range(
                random,
                RainbladeFlowerTuning.TendrilMinReach,
                RainbladeFlowerTuning.TendrilMaxReach
            ),
            Width = Range(
                random,
                RainbladeFlowerTuning.TendrilMinWidth,
                RainbladeFlowerTuning.TendrilMaxWidth
            ),
            Kinks = CreateTendrilKinks(random, RainbladeFlowerTuning.TendrilSegments),
            Steps = CreateTendrilSteps(random),
            Curve = Range(
                random,
                -RainbladeFlowerTuning.TendrilCurveDrift,
                RainbladeFlowerTuning.TendrilCurveDrift
            ),
        };
        return strand;
    }

    private static float[] CreateTendrilSteps(AuraRandom random)
    {
        float[] steps = new float[RainbladeFlowerTuning.TendrilSegments + 1];
        for (int i = 1; i < steps.Length; i++)
            steps[i] =
                steps[i - 1]
                + Range(
                    random,
                    RainbladeFlowerTuning.TendrilMinStep,
                    RainbladeFlowerTuning.TendrilMaxStep
                );
        float total = steps[^1];
        for (int i = 1; i < steps.Length; i++)
            steps[i] /= total;
        return steps;
    }

    private static readonly List<Flower> Flowers = new(8);

    internal static bool IsEnabled() =>
        WeepClientConfig.Instance?.EnableRainbladeFlowerEffects ?? true;

    internal static bool ShouldCreate(byte cue, ushort target) =>
        ShouldCreate(cue, target, IsEnabled());

    internal static bool ShouldCreate(byte cue, ushort target, bool enabled) =>
        enabled && cue == 9 && target < Main.maxNPCs;

    internal static float ClampDiameter(Vector2 size) =>
        MathHelper.Clamp(
            Math.Max(size.X, size.Y) * RainbladeFlowerTuning.TargetDiameterScale,
            RainbladeFlowerTuning.MinDiameter,
            RainbladeFlowerTuning.MaxDiameter
        );

    internal static float BloomScale(float reveal, float hold)
    {
        float eased = 1f - MathF.Pow(1f - MathHelper.Clamp(reveal, 0f, 1f), 3f);
        return eased
            * (1f + RainbladeFlowerTuning.BloomOvershoot * (1f - MathHelper.Clamp(hold, 0f, 1f)));
    }

    internal static float ReleaseDistance(float progress) =>
        RainbladeFlowerTuning.ReleaseRadiusFraction * MathHelper.Clamp(progress, 0f, 1f);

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

    internal static float ReleaseAlpha(float progress) => 1f - MathHelper.Clamp(progress, 0f, 1f);

    internal static float CoreDiamondFactor(float progress) =>
        1f - MathHelper.Clamp(progress, 0f, 1f);

    internal static float CoreFadeFactor(float progress)
    {
        float fadeStart =
            1f - RainbladeFlowerTuning.CoreFadeSeconds / RainbladeFlowerTuning.CoreTailSeconds;
        float fadeDuration =
            RainbladeFlowerTuning.CoreFadeSeconds / RainbladeFlowerTuning.CoreTailSeconds;
        return 1f - MathHelper.Clamp((progress - fadeStart) / fadeDuration, 0f, 1f);
    }

    internal static bool CoreFootprintsOverlap(
        Vector2 centerA,
        float diameterA,
        Vector2 centerB,
        float diameterB
    )
    {
        float radius =
            (diameterA + diameterB)
            * RainbladeFlowerTuning.CoreRadiusScale
            * RainbladeFlowerTuning.CoreHaloScale;
        return Vector2.DistanceSquared(centerA, centerB) <= radius * radius;
    }

    internal static bool ShouldReplaceCore(
        bool active,
        float age,
        float breakupAt,
        Vector2 oldCenter,
        float oldDiameter,
        Vector2 newCenter,
        float newDiameter
    ) =>
        active
        && age >= breakupAt
        && age < breakupAt + RainbladeFlowerTuning.CoreTailSeconds
        && CoreFootprintsOverlap(oldCenter, oldDiameter, newCenter, newDiameter);

    internal static void SpawnFromImpactCue(
        byte cue,
        byte variant,
        int owner,
        Vector2 center,
        ushort target,
        uint generation,
        Vector2 size,
        float slashAngle,
        float revealSpeedScale,
        float holdSpeedScale
    )
    {
        if (ShouldCreate(cue, target) && CanPresentOwner(owner))
            Spawn(
                owner,
                variant,
                center,
                target,
                generation,
                size,
                slashAngle,
                revealSpeedScale,
                holdSpeedScale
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
        float revealSpeedScale,
        float holdSpeedScale
    )
    {
        float diameter = ClampDiameter(size) * RainbladeFlowerTuning.DiameterScale(variant);
        ReplaceOverlappingCores(center, diameter);
        Flowers.Add(
            new Flower
            {
                Owner = owner,
                Aura = CreateAura(ComputeFlowerSeed(owner, variant, target, generation, center)),
                Center = center,
                Target = target,
                Generation = generation,
                HasTarget = true,
                Diameter = diameter,
                SlashAngle = slashAngle,
                RevealAt =
                    RainbladeFlowerTuning.RevealSeconds
                    * RainbladeFlowerTuning.RevealScale(variant)
                    * revealSpeedScale,
                BreakupAt =
                    RainbladeFlowerTuning.BreakupSeconds
                    * RainbladeFlowerTuning.HoldScale(variant)
                    * holdSpeedScale,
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
                    prior.BreakupAt,
                    prior.Center,
                    prior.Diameter,
                    center,
                    diameter
                )
            )
                prior.CoreActive = false;
        }
    }

    public override void PostUpdateEverything()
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
            flower.Age += 1f / 60f;
            ShedPetal(flower);
            float lifetime =
                flower.BreakupAt
                + Math.Max(
                    RainbladeFlowerTuning.PetalTailSeconds,
                    RainbladeFlowerTuning.CoreTailSeconds
                );
            if (flower.Age >= lifetime)
                Flowers.RemoveAt(i);
        }
    }

    private static void FollowTarget(Flower flower)
    {
        if (!flower.HasTarget || flower.Age >= flower.BreakupAt)
        {
            flower.HasTarget = false;
            return;
        }

        NPC target = Main.npc[flower.Target];
        if (
            target.active
            && target.life > 0
            && target.GetGlobalNPC<CrimsonKnotGlobalNpc>().SpawnGeneration == flower.Generation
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
        return owner.active && (owner.whoAmI == Main.myPlayer || DomainNet.CanPresent(owner));
    }

    public override void ClearWorld() => Flowers.Clear();

    public override void OnWorldLoad() => Flowers.Clear();

    public override void OnWorldUnload() => Flowers.Clear();

    public override void Unload() => Flowers.Clear();
}
