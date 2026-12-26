using System;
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

    internal static float Ramp(float value, float start, float end) =>
        MathHelper.Clamp((value - start) / (end - start), 0f, 1f);

    private static float Smooth(float start, float end, float value) =>
        MathHelper.SmoothStep(0f, 1f, Ramp(value, start, end));

    private static bool SegmentVisible(
        float progress,
        float start,
        float end,
        float positionBias,
        float seed,
        float position
    ) => progress < 1f && Ramp(progress, start, end) <= seed + positionBias * position;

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

    internal static float LightningOpacity(float lightningProgress) =>
        lightningProgress >= 1f
            ? 0f
            : 1f - Smooth(RainbladeFlowerTuning.LightningFadeOutStart, 1f, lightningProgress);

    internal static bool BoltSegmentVisible(float progress, float seed, float position) =>
        SegmentVisible(
            progress,
            RainbladeFlowerTuning.ErosionStart,
            RainbladeFlowerTuning.ErosionEnd,
            RainbladeFlowerTuning.ErosionPositionBias,
            seed,
            position
        );

    internal static bool TendrilSegmentVisible(float progress, float seed, float position) =>
        SegmentVisible(
            progress,
            RainbladeFlowerTuning.TendrilErosionStart,
            RainbladeFlowerTuning.TendrilErosionEnd,
            RainbladeFlowerTuning.TendrilErosionPositionBias,
            seed,
            position
        );

    private static void CreateBoltsAndNeedles(AuraRandom random, AuraData aura)
    {
        int count = RandomInt(
            random,
            RainbladeFlowerTuning.BoltMinCount,
            RainbladeFlowerTuning.BoltMaxCount
        );
        aura.Bolts = new AuraStrand[count];
        float boltBase = Range(random, 0f, MathHelper.TwoPi);
        for (int i = 0; i < count; i++)
            aura.Bolts[i] = CreateBolt(
                random,
                boltBase
                    + MathHelper.TwoPi * i / count
                    + Range(
                        random,
                        -RainbladeFlowerTuning.BoltJitter,
                        RainbladeFlowerTuning.BoltJitter
                    )
            );
        int[] order = new int[count];
        for (int i = 0; i < count; i++)
            order[i] = i;
        Shuffle(random, order);
        int forks = RandomInt(
            random,
            RainbladeFlowerTuning.ForkMinCount,
            RainbladeFlowerTuning.ForkMaxCount
        );
        for (int i = 0; i < forks; i++)
        {
            AuraStrand bolt = aura.Bolts[order[i]];
            bolt.ForkSegment = RandomInt(
                random,
                RainbladeFlowerTuning.BoltForkMinSegment,
                RainbladeFlowerTuning.BoltForkMaxSegment
            );
            bolt.ForkAngleOffset =
                RandomSign(random)
                * Range(
                    random,
                    RainbladeFlowerTuning.BoltForkMinAngle,
                    RainbladeFlowerTuning.BoltForkMaxAngle
                );
            bolt.ForkLength = Range(
                random,
                RainbladeFlowerTuning.ForkMinLength,
                RainbladeFlowerTuning.ForkMaxLength
            );
        }
        CreateNeedles(random, aura);
    }

    private static void CreateNeedles(AuraRandom random, AuraData aura)
    {
        float needleBase = Range(random, 0f, MathHelper.TwoPi);
        for (int i = 0; i < aura.NeedleAngles.Length; i++)
        {
            aura.NeedleAngles[i] =
                needleBase
                + MathHelper.TwoPi * i / aura.NeedleAngles.Length
                + Range(
                    random,
                    -RainbladeFlowerTuning.NeedleJitter,
                    RainbladeFlowerTuning.NeedleJitter
                );
            aura.NeedleRadii[i] = Range(
                random,
                RainbladeFlowerTuning.NeedleMinEndRadius,
                RainbladeFlowerTuning.NeedleMaxEndRadius
            );
        }
    }

    private static AuraStrand CreateBolt(AuraRandom random, float angle)
    {
        var bolt = new AuraStrand
        {
            Angle = angle,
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
            SparkAngle = Range(
                random,
                -RainbladeFlowerTuning.SparkJitter,
                RainbladeFlowerTuning.SparkJitter
            ),
            SparkStartScale = Range(
                random,
                RainbladeFlowerTuning.SparkMinRadiusScale,
                RainbladeFlowerTuning.SparkMaxRadiusScale
            ),
            SparkEndScale = Range(
                random,
                RainbladeFlowerTuning.SparkMinRadiusScale,
                RainbladeFlowerTuning.SparkMaxRadiusScale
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
        bool began = false;
        try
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
            began = true;
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (CanPresent(flower))
                    DrawAura(batch, flower, pass);
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    private static void DrawAura(SpriteBatch batch, Flower flower, AuraPass pass)
    {
        FlowerState state = flower.State;
        if (!state.Active)
            return;
        Vector2 center = flower.Center - Main.screenPosition;
        float radius = PetalRadius(flower.Diameter);

        // Electric lightning, needles, sparks & lock ring cut off cleanly by 30t (0.50s baseline).
        float lightningU = state.LightningPhase;
        if (lightningU < 1f && pass != AuraPass.Ink)
        {
            float lightningFade = LightningOpacity(lightningU);
            float lockU = state.LockPhase;
            if (pass == AuraPass.FrontGlow && lockU < 1f)
            {
                float ringRadius =
                    radius
                    * MathHelper.Lerp(
                        RainbladeFlowerTuning.LockStartRadius,
                        RainbladeFlowerTuning.LockEndRadius,
                        lockU
                    );
                Weep2DPrimitives.DrawCircle(
                    batch,
                    center,
                    ringRadius,
                    RainbladeFlowerTuning.BoltPink * (1f - lockU),
                    RainbladeFlowerTuning.LockWidth,
                    RainbladeFlowerTuning.LockSegments
                );
            }
            int split = flower.Aura.Bolts.Length / 2;
            int first = pass == AuraPass.BackGlow ? 0 : split;
            int end = pass == AuraPass.BackGlow ? split : flower.Aura.Bolts.Length;
            for (int i = first; i < end; i++)
                DrawBolt(batch, center, radius, lightningU, lightningFade, flower.Aura.Bolts[i]);
            if (pass == AuraPass.FrontGlow)
                DrawSparks(batch, center, radius, lightningU, lightningFade, flower.Aura);
        }

        // Ink tendrils span the scaled petal dissipation phase (16t -> 150t baseline).
        if (state.LockPhase < 1f || state.TendrilPhase >= 1f || pass == AuraPass.FrontGlow)
            return;
        float sproutScale = MathHelper.Lerp(
            RainbladeFlowerTuning.TendrilSproutStartScale,
            1f,
            Smooth(0f, RainbladeFlowerTuning.TendrilSproutEnd, state.TendrilPhase)
        );
        for (int i = 0; i < flower.Aura.Tendrils.Length; i++)
            DrawTendril(
                batch,
                center,
                radius * sproutScale,
                state.TendrilPhase,
                flower.Aura.Tendrils[i],
                pass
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
        float fade,
        AuraStrand bolt
    )
    {
        Color coreColor = BoltColor(u) * fade;
        Color bloomColor =
            RainbladeFlowerTuning.AuraBloom * (RainbladeFlowerTuning.BloomOpacity * fade);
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
                coreColor,
                bloomColor,
                width,
                width * RainbladeFlowerTuning.BoltGlowWidth
            );
            if (i == bolt.ForkSegment)
                Weep2DPrimitives.DrawLine(
                    batch,
                    end,
                    end
                        + (bolt.Angle + bolt.ForkAngleOffset).ToRotationVector2()
                            * radius
                            * bolt.ForkLength,
                    coreColor,
                    width * RainbladeFlowerTuning.ForkWidth
                );
        }
    }

    private static void DrawSparks(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        float fade,
        AuraData aura
    )
    {
        if (u < RainbladeFlowerTuning.NeedleEnd)
            for (int i = 0; i < RainbladeFlowerTuning.NeedleCount; i++)
            {
                Vector2 axis = aura.NeedleAngles[i].ToRotationVector2();
                Weep2DPrimitives.DrawLine(
                    batch,
                    center + axis * radius * RainbladeFlowerTuning.NeedleStartRadius,
                    center + axis * radius * aura.NeedleRadii[i],
                    RainbladeFlowerTuning.BoltWhite
                        * ((1f - u / RainbladeFlowerTuning.NeedleEnd) * fade),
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
            Vector2 axis = (bolt.Angle + bolt.SparkAngle).ToRotationVector2();
            float distance = MathHelper.Lerp(
                RainbladeFlowerTuning.SparkStartRadius * bolt.SparkStartScale,
                RainbladeFlowerTuning.SparkEndRadius * bolt.SparkEndScale,
                t
            );
            Vector2 start = center + axis * radius * distance;
            Weep2DPrimitives.DrawLine(
                batch,
                start,
                start + axis * radius * RainbladeFlowerTuning.SparkLength,
                BoltColor(u) * (MathF.Sin(MathHelper.Pi * t) * fade),
                radius * RainbladeFlowerTuning.NeedleWidth
            );
        }
    }
}
