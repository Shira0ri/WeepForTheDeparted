using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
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
                RainbladeFlowerTuning.ForkMinLength,
                RainbladeFlowerTuning.ForkMaxLength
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

    private static AuraStrand CreateTendril(AuraRandom random, float angle) =>
        new()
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
            Erosion = CreateTendrilErosion(random),
            Curve = Range(
                random,
                -RainbladeFlowerTuning.TendrilCurveDrift,
                RainbladeFlowerTuning.TendrilCurveDrift
            ),
        };

    private static float[] CreateTendrilErosion(AuraRandom random)
    {
        float[] erosion = new float[RainbladeFlowerTuning.TendrilSegments];
        for (int i = 0; i < erosion.Length; i++)
            erosion[i] = random.Next();
        return erosion;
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

    private static Vector2 TendrilPoint(
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        int index
    )
    {
        float s = strand.Steps[index];
        float exit = Smooth(RainbladeFlowerTuning.TendrilExitStart, 1f, u);
        float distance =
            MathHelper.Lerp(
                TendrilRoot(u),
                strand.Reach
                    * (
                        RainbladeFlowerTuning.TendrilExpand
                        + RainbladeFlowerTuning.TendrilExpandRise * u
                    ),
                s
            )
            + exit * RainbladeFlowerTuning.TendrilWhipReach * s;
        float side =
            (
                strand.Kinks[index]
                + strand.Curve * MathF.Sin(MathHelper.Pi * s)
                + MathF.Sin(
                    u * RainbladeFlowerTuning.TendrilTremorSpeed
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        Vector2 axis = (
            strand.Angle + exit * RainbladeFlowerTuning.TendrilWhipAngle * s
        ).ToRotationVector2();
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static Vector2 TendrilForkPoint(
        Vector2 root,
        float radius,
        float u,
        AuraStrand strand,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.TendrilForkSegments;
        Vector2 axis = (strand.Angle + strand.ForkAngleOffset).ToRotationVector2();
        float side =
            (
                strand.ForkKinks[index]
                + MathF.Sin(
                    u * RainbladeFlowerTuning.TendrilTremorSpeed
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        return root + (axis * strand.ForkLength * s + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static void DrawTendril(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        AuraPass pass
    )
    {
        DrawTendrilLayer(batch, center, radius, u, strand, pass, false);
        if (pass == AuraPass.Ink)
            DrawTendrilLayer(batch, center, radius, u, strand, pass, true);
    }

    private static void DrawTendrilLayer(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        AuraPass pass,
        bool core
    )
    {
        for (int i = 0; i < RainbladeFlowerTuning.TendrilSegments; i++)
        {
            float s = strand.Steps[i];
            if (!TendrilSegmentVisible(u, strand.Erosion[i], s))
                continue;
            float width =
                radius
                * strand.Width
                * (1f - s)
                * (1f - s)
                * (1f - Smooth(RainbladeFlowerTuning.TendrilExitStart, 1f, u));
            DrawTendrilLine(
                batch,
                TendrilPoint(center, radius, u, strand, i),
                TendrilPoint(center, radius, u, strand, i + 1),
                width,
                u,
                pass,
                core
            );
            if (i == strand.ForkSegment)
                DrawTendrilFork(batch, center, radius, u, strand, width, pass, core);
        }
    }

    private static void DrawTendrilFork(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        AuraStrand strand,
        float width,
        AuraPass pass,
        bool core
    )
    {
        Vector2 root = TendrilPoint(center, radius, u, strand, strand.ForkSegment);
        for (int i = 0; i < RainbladeFlowerTuning.TendrilForkSegments; i++)
        {
            float s = (float)i / RainbladeFlowerTuning.TendrilForkSegments;
            DrawTendrilLine(
                batch,
                TendrilForkPoint(root, radius, u, strand, i),
                TendrilForkPoint(root, radius, u, strand, i + 1),
                width
                    * RainbladeFlowerTuning.ForkWidth
                    * (1f - RainbladeFlowerTuning.TendrilTipTaper * s),
                u,
                pass,
                core
            );
        }
    }

    private static void DrawTendrilLine(
        SpriteBatch batch,
        Vector2 start,
        Vector2 end,
        float width,
        float u,
        AuraPass pass,
        bool core
    )
    {
        float fade = 1f - Smooth(RainbladeFlowerTuning.TendrilFadeStart, 1f, u);
        Color color = RainbladeFlowerTuning.AuraRim;
        float scale = RainbladeFlowerTuning.RimWidth;
        if (pass == AuraPass.BackGlow)
        {
            color = RainbladeFlowerTuning.AuraBloom * RainbladeFlowerTuning.BloomOpacity;
            scale = RainbladeFlowerTuning.BloomWidth;
        }
        else if (core)
        {
            color =
                RainbladeFlowerTuning.AuraInk
                * (
                    RainbladeFlowerTuning.InkOpacity
                    * (1f - Smooth(RainbladeFlowerTuning.InkFadeStart, 1f, u))
                );
            scale = RainbladeFlowerTuning.InkWidth;
        }
        Weep2DPrimitives.DrawLine(batch, start, end, color * fade, width * scale);
    }
}
