using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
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
