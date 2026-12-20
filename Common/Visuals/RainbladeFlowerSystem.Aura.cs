using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    private enum AuraPass
    {
        BackGlow,
        Ink,
        FrontGlow,
    }

    private sealed class AuraData
    {
        internal readonly AuraStrand[] Tendrils = new AuraStrand[
            RainbladeFlowerTuning.TendrilCount
        ];
        internal readonly AuraStrand[] Bolts = new AuraStrand[RainbladeFlowerTuning.BoltCount];
    }

    private sealed class AuraStrand
    {
        internal float Angle,
            Reach,
            Root,
            Phase,
            Cycles,
            Width,
            Curve;
        internal float[] Kinks = Array.Empty<float>();
        internal float[] Erosion = Array.Empty<float>();
    }

    internal static float AuraProgress(float age, float breakupAt) =>
        MathHelper.Clamp(age / (breakupAt * RainbladeFlowerTuning.AuraLifeScale), 0f, 1f);

    private static float Smooth(float start, float end, float value) =>
        MathHelper.SmoothStep(0f, 1f, MathHelper.Clamp((value - start) / (end - start), 0f, 1f));

    internal static float TendrilRoot(float progress) =>
        MathHelper.Lerp(
            RainbladeFlowerTuning.TendrilRoot,
            RainbladeFlowerTuning.TendrilDetachedRoot,
            Smooth(
                RainbladeFlowerTuning.RootDetachStart,
                RainbladeFlowerTuning.RootDetachEnd,
                progress
            )
        );

    internal static bool BoltSegmentVisible(float progress, float seed, float position) =>
        progress < 1f
        && MathHelper.Clamp(
            (progress - RainbladeFlowerTuning.ErosionStart)
                / (RainbladeFlowerTuning.ErosionEnd - RainbladeFlowerTuning.ErosionStart),
            0f,
            1f
        )
            <= seed + RainbladeFlowerTuning.ErosionPositionBias * position;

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

    private static AuraData CreateAura(int seed)
    {
        var random = new AuraRandom(seed);
        var aura = new AuraData();
        for (int i = 0; i < aura.Tendrils.Length; i++)
            aura.Tendrils[i] = CreateTendril(random, i);
        for (int i = 0; i < aura.Bolts.Length; i++)
            aura.Bolts[i] = CreateBolt(random, i);
        return aura;
    }

    private static AuraStrand CreateTendril(AuraRandom random, int index) =>
        new()
        {
            Angle =
                RainbladeFlowerTuning.PetalAngles[index]
                + MathHelper.ToRadians(
                    RainbladeFlowerTuning.ValleyAngle
                        + Range(
                            random,
                            -RainbladeFlowerTuning.ValleyJitter,
                            RainbladeFlowerTuning.ValleyJitter
                        )
                ),
            Reach = Range(
                random,
                RainbladeFlowerTuning.TendrilMinReach,
                RainbladeFlowerTuning.TendrilMaxReach
            ),
            Phase = Range(random, 0f, MathHelper.TwoPi),
            Cycles = Range(
                random,
                RainbladeFlowerTuning.TendrilMinCycles,
                RainbladeFlowerTuning.TendrilMaxCycles
            ),
            Width = Range(
                random,
                RainbladeFlowerTuning.TendrilMinWidth,
                RainbladeFlowerTuning.TendrilMaxWidth
            ),
            Curve = Range(
                random,
                -RainbladeFlowerTuning.TendrilCurve,
                RainbladeFlowerTuning.TendrilCurve
            ),
        };

    private static AuraStrand CreateBolt(AuraRandom random, int index)
    {
        var bolt = new AuraStrand
        {
            Angle = MathHelper.TwoPi * index / RainbladeFlowerTuning.BoltCount,
            Reach = Range(
                random,
                RainbladeFlowerTuning.BoltMinReach,
                RainbladeFlowerTuning.BoltMaxReach
            ),
            Root = Range(
                random,
                RainbladeFlowerTuning.BoltMinRoot,
                RainbladeFlowerTuning.BoltMaxRoot
            ),
            Curve = Range(
                random,
                -RainbladeFlowerTuning.BoltCurve,
                RainbladeFlowerTuning.BoltCurve
            ),
            Kinks = new float[RainbladeFlowerTuning.BoltSegments + 1],
            Erosion = new float[RainbladeFlowerTuning.BoltSegments],
        };
        for (int i = 0; i < bolt.Erosion.Length; i++)
        {
            bolt.Kinks[i] =
                Range(random, RainbladeFlowerTuning.BoltMinKink, RainbladeFlowerTuning.BoltMaxKink)
                * (i % 2 == 0 ? 1f : -1f);
            bolt.Erosion[i] = random.Next();
        }
        return bolt;
    }

    private static void DrawAuraPass(SpriteBatch batch, BlendState blend, AuraPass pass)
    {
        batch.Begin(
            SpriteSortMode.Deferred,
            blend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Flower flower in Flowers.Where(CanPresent))
                DrawAura(batch, flower, pass);
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawAura(SpriteBatch batch, Flower flower, AuraPass pass)
    {
        float u = AuraProgress(flower.Age, flower.BreakupAt);
        if (u >= 1f)
            return;
        Vector2 center = flower.Center - Main.screenPosition;
        float radius = PetalRadius(flower.Diameter);
        if (pass != AuraPass.FrontGlow)
            for (int i = 0; i < flower.Aura.Tendrils.Length; i++)
                DrawTendril(batch, center, radius, u, flower.Aura.Tendrils[i], i, pass);
        if (pass == AuraPass.Ink)
            return;
        int first = pass == AuraPass.BackGlow ? 0 : RainbladeFlowerTuning.BoltCount / 2;
        for (int i = first; i < first + RainbladeFlowerTuning.BoltCount / 2; i++)
            DrawBolt(batch, center, radius, u, flower.Aura.Bolts[i], i);
        if (pass == AuraPass.FrontGlow)
            DrawSparks(batch, center, radius, u, flower.Aura);
    }

    private static Vector2 TendrilPoint(
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        float s,
        bool fork
    )
    {
        float expand =
            RainbladeFlowerTuning.TendrilExpand
            + RainbladeFlowerTuning.TendrilExpandRise * (1f - MathF.Pow(1f - u, 3f));
        float distance = MathHelper.Lerp(TendrilRoot(u), strand.Reach * expand, s);
        float wave = MathF.Sin(
            s * strand.Cycles * MathHelper.TwoPi
                - u * RainbladeFlowerTuning.TendrilWaveSpeed
                + strand.Phase
        );
        float side =
            (wave * RainbladeFlowerTuning.TendrilCurve + strand.Curve * s)
            * MathF.Sin(MathHelper.Pi * s);
        if (fork)
            side +=
                Math.Max(0f, s - RainbladeFlowerTuning.ForkStart)
                * RainbladeFlowerTuning.ForkSpread;
        Vector2 axis = strand.Angle.ToRotationVector2();
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static void DrawTendril(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        int index,
        AuraPass pass
    )
    {
        bool forked =
            index == RainbladeFlowerTuning.ForkFirst || index == RainbladeFlowerTuning.ForkSecond;
        DrawTendrilLayer(batch, center, radius, u, strand, forked, pass, false);
        if (pass == AuraPass.Ink)
            DrawTendrilLayer(batch, center, radius, u, strand, forked, pass, true);
    }

    private static void DrawTendrilLayer(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        bool forked,
        AuraPass pass,
        bool inkCore
    )
    {
        for (int i = 0; i < RainbladeFlowerTuning.TendrilSegments; i++)
        {
            float a = (float)i / RainbladeFlowerTuning.TendrilSegments;
            float b = (float)(i + 1) / RainbladeFlowerTuning.TendrilSegments;
            DrawTendrilSegment(batch, center, radius, u, strand, a, b, false, pass, inkCore);
            if (forked && a >= RainbladeFlowerTuning.ForkStart)
                DrawTendrilSegment(batch, center, radius, u, strand, a, b, true, pass, inkCore);
        }
    }

    private static void DrawTendrilSegment(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        float a,
        float b,
        bool fork,
        AuraPass pass,
        bool inkCore
    )
    {
        float s = (a + b) * 0.5f;
        float width =
            radius
            * strand.Width
            * MathF.Sin(MathHelper.Pi * MathF.Pow(s, RainbladeFlowerTuning.TendrilWidthPower))
            * (1f - RainbladeFlowerTuning.TendrilTipTaper * s)
            * (1f - Smooth(RainbladeFlowerTuning.TendrilFadeStart, 1f, u));
        if (fork)
            width *= RainbladeFlowerTuning.ForkWidth;
        Vector2 start = TendrilPoint(center, radius, u, strand, a, fork);
        Vector2 end = TendrilPoint(center, radius, u, strand, b, fork);
        if (pass == AuraPass.BackGlow)
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                end,
                RainbladeFlowerTuning.AuraBloom * RainbladeFlowerTuning.BloomOpacity,
                width * RainbladeFlowerTuning.BloomWidth
            );
        else if (!inkCore)
        {
            float rim = MathHelper.Lerp(
                RainbladeFlowerTuning.RimWidth,
                RainbladeFlowerTuning.RimTightWidth,
                Smooth(RainbladeFlowerTuning.TendrilFadeStart, 1f, u)
            );
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                end,
                RainbladeFlowerTuning.AuraRim,
                width * rim
            );
        }
        else
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                end,
                RainbladeFlowerTuning.AuraInk
                    * (
                        RainbladeFlowerTuning.InkOpacity
                        * (1f - Smooth(RainbladeFlowerTuning.InkFadeStart, 1f, u))
                    ),
                width * RainbladeFlowerTuning.InkWidth
            );
    }

    private static Vector2 BoltPoint(
        Vector2 center,
        float radius,
        float u,
        AuraStrand bolt,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.BoltSegments;
        Vector2 axis = (bolt.Angle + bolt.Curve * s).ToRotationVector2();
        float distance =
            MathHelper.Lerp(bolt.Root, bolt.Reach, s)
            * (RainbladeFlowerTuning.BoltSlide + RainbladeFlowerTuning.BoltSlideRise * u);
        float kink =
            (
                bolt.Kinks[index]
                + MathF.Sin(
                    u * RainbladeFlowerTuning.BoltTremorSpeed
                        + index * RainbladeFlowerTuning.BoltTremorStep
                ) * RainbladeFlowerTuning.BoltTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * kink) * radius;
    }

    private static Color BoltColor(float u)
    {
        if (u < RainbladeFlowerTuning.ColorWarmEnd)
            return RainbladeFlowerTuning.BoltWhite;
        if (u >= RainbladeFlowerTuning.ColorRedEnd)
            return RainbladeFlowerTuning.BoltLate;
        return Color.Lerp(
            RainbladeFlowerTuning.BoltPink,
            RainbladeFlowerTuning.BoltRed,
            (u - RainbladeFlowerTuning.ColorWarmEnd)
                / (RainbladeFlowerTuning.ColorRedEnd - RainbladeFlowerTuning.ColorWarmEnd)
        );
    }

    private static void DrawBolt(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand bolt,
        int index
    )
    {
        for (int i = 0; i < RainbladeFlowerTuning.BoltSegments; i++)
        {
            float s = (float)i / RainbladeFlowerTuning.BoltSegments;
            if (!BoltSegmentVisible(u, bolt.Erosion[i], s))
                continue;
            Vector2 start = BoltPoint(center, radius, u, bolt, i);
            Vector2 end = BoltPoint(center, radius, u, bolt, i + 1);
            float width = Math.Max(
                RainbladeFlowerTuning.BoltMinimumWidth,
                radius
                    * RainbladeFlowerTuning.BoltWidth
                    * (1f - RainbladeFlowerTuning.BoltTaper * s)
                    * (1f - RainbladeFlowerTuning.BoltAgeTaper * u)
            );
            Weep2DPrimitives.DrawGlowLine(
                batch,
                start,
                end,
                BoltColor(u),
                RainbladeFlowerTuning.AuraBloom * RainbladeFlowerTuning.BloomOpacity,
                width,
                width * RainbladeFlowerTuning.BoltGlowWidth
            );
            if (
                (
                    index == RainbladeFlowerTuning.ForkFirst
                    || index == RainbladeFlowerTuning.ForkSecond
                )
                && i == RainbladeFlowerTuning.BoltSegments / 2
            )
                Weep2DPrimitives.DrawLine(
                    batch,
                    end,
                    end
                        + (bolt.Angle + RainbladeFlowerTuning.ForkSpread).ToRotationVector2()
                            * radius
                            * RainbladeFlowerTuning.ForkSpread,
                    BoltColor(u),
                    width * RainbladeFlowerTuning.ForkWidth
                );
        }
    }

    private static void DrawSparks(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraData aura
    )
    {
        if (u < RainbladeFlowerTuning.NeedleEnd)
            for (int i = 0; i < RainbladeFlowerTuning.NeedleCount; i++)
            {
                Vector2 axis = (
                    MathHelper.TwoPi * i / RainbladeFlowerTuning.NeedleCount
                ).ToRotationVector2();
                Weep2DPrimitives.DrawLine(
                    batch,
                    center + axis * radius * RainbladeFlowerTuning.NeedleStartRadius,
                    center + axis * radius * RainbladeFlowerTuning.NeedleEndRadius,
                    RainbladeFlowerTuning.BoltWhite * (1f - u / RainbladeFlowerTuning.NeedleEnd),
                    radius * RainbladeFlowerTuning.NeedleWidth
                );
            }
        if (u < RainbladeFlowerTuning.SparkStart || u >= RainbladeFlowerTuning.SparkEnd)
            return;
        float t =
            (u - RainbladeFlowerTuning.SparkStart)
            / (RainbladeFlowerTuning.SparkEnd - RainbladeFlowerTuning.SparkStart);
        foreach (AuraStrand bolt in aura.Bolts)
        {
            Vector2 axis = bolt.Angle.ToRotationVector2();
            float distance = MathHelper.Lerp(
                RainbladeFlowerTuning.SparkStartRadius,
                RainbladeFlowerTuning.SparkEndRadius,
                t
            );
            Vector2 start = center + axis * radius * distance;
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                start + axis * radius * RainbladeFlowerTuning.SparkLength,
                BoltColor(u) * MathF.Sin(MathHelper.Pi * t),
                radius * RainbladeFlowerTuning.NeedleWidth
            );
        }
    }
}
