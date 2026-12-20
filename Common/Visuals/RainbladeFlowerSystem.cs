using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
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
        internal bool HasTarget;
        internal bool CoreActive = true;
        internal AuraData Aura = null!;
    }

    private static readonly List<Flower> Flowers = new(8);
    private static int auraSpawnCounter;

    internal static bool ShouldCreate(byte cue, ushort target) => cue == 9 && target < Main.maxNPCs;

    internal static float ClampDiameter(Vector2 size) =>
        MathHelper.Clamp(
            Math.Max(size.X, size.Y) * RainbladeFlowerTuning.TargetDiameterScale,
            RainbladeFlowerTuning.MinDiameter,
            RainbladeFlowerTuning.MaxDiameter
        );

    internal static float HoldLengthScale(float progress) =>
        1f - RainbladeFlowerTuning.PetalHoldExtension * (1f - MathHelper.Clamp(progress, 0f, 1f));

    internal static float ReleaseDistance(float progress)
    {
        float t = MathHelper.Clamp(progress, 0f, 1f);
        float total =
            RainbladeFlowerTuning.PetalReleaseDistance + RainbladeFlowerTuning.PetalDriftSpeed;
        return total * (1f - MathF.Pow(1f - t, 3f));
    }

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
                Aura = CreateAura(
                    unchecked(
                        ++auraSpawnCounter
                        ^ target
                        ^ (int)generation
                        ^ BitConverter.SingleToInt32Bits(center.X)
                        ^ BitConverter.SingleToInt32Bits(center.Y)
                    )
                ),
                Center = center,
                Target = target,
                Generation = generation,
                HasTarget = true,
                Diameter = diameter,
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
