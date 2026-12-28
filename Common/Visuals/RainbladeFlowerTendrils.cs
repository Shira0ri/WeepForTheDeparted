using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class RainbladeFlowerTendrils
{
    internal static void ConfigureTendrilForks(
        RainbladeFlowerAuraData.AuraRandom random,
        RainbladeFlowerAuraData.AuraStrand[] strands
    )
    {
        foreach (RainbladeFlowerAuraData.AuraStrand strand in strands)
        {
            strand.ForkSegment = random.RandomInt(
                RainbladeFlowerTuning.TendrilForkMinSegment,
                RainbladeFlowerTuning.TendrilForkMaxSegment
            );
            strand.ForkAngleOffset =
                random.RandomSign()
                * random.Range(
                    RainbladeFlowerTuning.TendrilForkMinAngle,
                    RainbladeFlowerTuning.TendrilForkMaxAngle
                );
            strand.ForkLength = random.Range(
                RainbladeFlowerTuning.ForkMinLength,
                RainbladeFlowerTuning.ForkMaxLength
            );
            strand.ForkKinks = CreateTendrilKinks(
                random,
                RainbladeFlowerTuning.TendrilForkSegments
            );
        }
    }

    internal static RainbladeFlowerAuraData.AuraStrand CreateTendril(
        RainbladeFlowerAuraData.AuraRandom random,
        float angle,
        int index
    )
    {
        float startDelay =
            index < 2 ? 0f : random.Range(0f, RainbladeFlowerTuning.TendrilStartDelayMax);
        float endTime = random.Range(
            RainbladeFlowerTuning.TendrilMinEndPhase,
            RainbladeFlowerTuning.TendrilMaxEndPhase
        );
        return new RainbladeFlowerAuraData.AuraStrand
        {
            Angle = angle,
            Reach = random.Range(
                RainbladeFlowerTuning.TendrilMinReach,
                RainbladeFlowerTuning.TendrilMaxReach
            ),
            Root = RainbladeFlowerTuning.TendrilRoot,
            Width = random.Range(
                RainbladeFlowerTuning.TendrilMinWidth,
                RainbladeFlowerTuning.TendrilMaxWidth
            ),
            StartDelay = startDelay,
            EndTime = MathF.Max(startDelay + 0.40f, endTime),
            Kinks = CreateTendrilKinks(random, RainbladeFlowerTuning.TendrilSegments),
            Steps = CreateTendrilSteps(random),
            Curve = random.Range(
                -RainbladeFlowerTuning.TendrilCurveDrift,
                RainbladeFlowerTuning.TendrilCurveDrift
            ),
        };
    }

    internal static Vector2 TendrilPoint(
        Vector2 center,
        float radius,
        float u,
        RainbladeFlowerAuraData.AuraStrand strand,
        int index
    )
    {
        float s = strand.Steps[index];
        float distance = MathHelper.Lerp(RainbladeFlowerTuning.TendrilRoot, strand.Reach, s);
        float jitterPhase = MathF.Floor(u * RainbladeFlowerTuning.TendrilJitterHz);
        float side =
            (
                strand.Kinks[index]
                + strand.Curve * MathF.Sin(MathHelper.Pi * s)
                + MathF.Sin(
                    jitterPhase * 1.7f
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                        + strand.Angle
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        Vector2 axis = strand.Angle.ToRotationVector2();
        return center + (axis * distance + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    internal static void DrawTendril(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float phase,
        RainbladeFlowerAuraData.AuraStrand strand,
        RainbladeFlowerAuraData.AuraPass pass
    )
    {
        float u = RainbladeFlowerTimeline.StrandLocalProgress(
            phase,
            strand.StartDelay,
            strand.EndTime
        );
        (float tail, float head) = RainbladeFlowerTimeline.ComputeLightningSpan(
            u,
            RainbladeFlowerTuning.TendrilGrowEnd,
            RainbladeFlowerTuning.TendrilRetractStart
        );
        if (head <= tail)
            return;

        DrawTendrilLayer(batch, center, radius, u, tail, head, strand, pass, false);
        if (pass == RainbladeFlowerAuraData.AuraPass.Ink)
            DrawTendrilLayer(batch, center, radius, u, tail, head, strand, pass, true);
    }

    private static float[] CreateTendrilKinks(
        RainbladeFlowerAuraData.AuraRandom random,
        int segments
    )
    {
        float[] kinks = new float[segments + 1];
        for (int i = 1; i < segments; i++)
            kinks[i] =
                kinks[i - 1] * RainbladeFlowerTuning.TendrilKinkMemory
                + random.Range(
                    RainbladeFlowerTuning.TendrilMinKink,
                    RainbladeFlowerTuning.TendrilMaxKink
                ) * random.RandomSign();
        return kinks;
    }

    private static float[] CreateTendrilSteps(RainbladeFlowerAuraData.AuraRandom random)
    {
        float[] steps = new float[RainbladeFlowerTuning.TendrilSegments + 1];
        for (int i = 1; i < steps.Length; i++)
            steps[i] =
                steps[i - 1]
                + random.Range(
                    RainbladeFlowerTuning.TendrilMinStep,
                    RainbladeFlowerTuning.TendrilMaxStep
                );
        float total = steps[^1];
        for (int i = 1; i < steps.Length; i++)
            steps[i] /= total;
        return steps;
    }

    private static Vector2 TendrilForkPoint(
        Vector2 root,
        float radius,
        float u,
        RainbladeFlowerAuraData.AuraStrand strand,
        int index
    )
    {
        float s = (float)index / RainbladeFlowerTuning.TendrilForkSegments;
        Vector2 axis = (strand.Angle + strand.ForkAngleOffset).ToRotationVector2();
        float jitterPhase = MathF.Floor(u * RainbladeFlowerTuning.TendrilJitterHz);
        float side =
            (
                strand.ForkKinks[index]
                + MathF.Sin(
                    jitterPhase * 1.7f
                        + index * RainbladeFlowerTuning.TendrilTremorStep
                        + strand.Angle
                ) * RainbladeFlowerTuning.TendrilTremor
            ) * MathF.Sin(MathHelper.Pi * s);
        return root + (axis * strand.ForkLength * s + new Vector2(-axis.Y, axis.X) * side) * radius;
    }

    private static void DrawTendrilLayer(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        float tail,
        float head,
        RainbladeFlowerAuraData.AuraStrand strand,
        RainbladeFlowerAuraData.AuraPass pass,
        bool core
    )
    {
        float ageScale = 1f - RainbladeFlowerTuning.TendrilAgeTaper * u;
        for (int i = 0; i < RainbladeFlowerTuning.TendrilSegments; i++)
        {
            float s0 = strand.Steps[i];
            float s1 = strand.Steps[i + 1];
            float clipStart = MathF.Max(s0, tail);
            float clipEnd = MathF.Min(s1, head);
            if (clipEnd <= clipStart)
                continue;

            float segLen = MathF.Max(1e-5f, s1 - s0);
            Vector2 p0 = TendrilPoint(center, radius, u, strand, i);
            Vector2 p1 = TendrilPoint(center, radius, u, strand, i + 1);
            var start = Vector2.Lerp(p0, p1, (clipStart - s0) / segLen);
            var end = Vector2.Lerp(p0, p1, (clipEnd - s0) / segLen);
            float sMid = (clipStart + clipEnd) * 0.5f;
            float width = radius * strand.Width * (1f - sMid) * (1f - sMid) * ageScale;
            DrawTendrilLine(batch, start, end, width, u, pass, core);
        }

        if (strand.ForkSegment >= 0)
            DrawTendrilFork(batch, center, radius, u, tail, head, ageScale, strand, pass, core);
    }

    private static void DrawTendrilFork(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float u,
        float tail,
        float head,
        float ageScale,
        RainbladeFlowerAuraData.AuraStrand strand,
        RainbladeFlowerAuraData.AuraPass pass,
        bool core
    )
    {
        float forkPos = strand.Steps[strand.ForkSegment];
        (float forkTail, float forkHead) = RainbladeFlowerTimeline.ComputeForkSpan(
            tail,
            head,
            forkPos,
            RainbladeFlowerTuning.TendrilForkGrowSpan,
            RainbladeFlowerTuning.TendrilForkRetractSpan
        );
        if (forkHead <= forkTail)
            return;

        Vector2 root = TendrilPoint(center, radius, u, strand, strand.ForkSegment);
        float baseWidth =
            radius
            * strand.Width
            * (1f - forkPos)
            * (1f - forkPos)
            * ageScale
            * RainbladeFlowerTuning.ForkWidth;
        float invSegments = 1f / RainbladeFlowerTuning.TendrilForkSegments;

        for (int i = 0; i < RainbladeFlowerTuning.TendrilForkSegments; i++)
        {
            float fs0 = i * invSegments;
            float fs1 = (i + 1) * invSegments;
            float clipStart = MathF.Max(fs0, forkTail);
            float clipEnd = MathF.Min(fs1, forkHead);
            if (clipEnd <= clipStart)
                continue;

            Vector2 p0 = TendrilForkPoint(root, radius, u, strand, i);
            Vector2 p1 = TendrilForkPoint(root, radius, u, strand, i + 1);
            var start = Vector2.Lerp(p0, p1, (clipStart - fs0) / invSegments);
            var end = Vector2.Lerp(p0, p1, (clipEnd - fs0) / invSegments);
            float sMid = (clipStart + clipEnd) * 0.5f;
            DrawTendrilLine(
                batch,
                start,
                end,
                baseWidth * (1f - RainbladeFlowerTuning.TendrilTipTaper * sMid),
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
        RainbladeFlowerAuraData.AuraPass pass,
        bool core
    )
    {
        float fade =
            1f - RainbladeFlowerTimeline.Smooth(RainbladeFlowerTuning.TendrilFadeStart, 1f, u);
        if (fade <= RainbladeFlowerTuning.MinDrawAlpha)
            return;
        Color color = RainbladeFlowerTuning.AuraRim;
        float scale = RainbladeFlowerTuning.RimWidth;
        if (pass == RainbladeFlowerAuraData.AuraPass.BackGlow)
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
                    * (
                        1f
                        - RainbladeFlowerTimeline.Smooth(RainbladeFlowerTuning.InkFadeStart, 1f, u)
                    )
                );
            scale = RainbladeFlowerTuning.InkWidth;
        }
        Weep2DPrimitives.DrawLine(batch, start, end, color * fade, width * scale);
    }
}
