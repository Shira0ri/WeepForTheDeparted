using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static void DrawGlassEdge(
        SpriteBatch batch,
        Vector2 a,
        Vector2 b,
        Vector2 opposite,
        Color rim
    )
    {
        Vector2 edge = b - a;
        if (edge.LengthSquared() <= 0f)
            return;
        var normal = Vector2.Normalize(new Vector2(-edge.Y, edge.X));
        Vector2 midpoint = (a + b) * 0.5f;
        if (Vector2.Dot(normal, opposite - midpoint) < 0f)
            normal = -normal;
        Vector2 toFocus = new Vector2(Main.screenWidth, Main.screenHeight) * 0.5f - midpoint;
        float facing =
            toFocus.LengthSquared() > 0f
                ? MathF.Max(0f, Vector2.Dot(-normal, Vector2.Normalize(toFocus)))
                : 0f;
        float light = MathF.Pow(facing, ScreenBreakFinisherTuning.ShardEdgeLightPower);
        float glint = MathF.Pow(
            MathF.Abs(edge.X) / edge.Length(),
            ScreenBreakFinisherTuning.ShardSpecularPower
        );
        float fade = rim.A / 255f;
        Weep2DPrimitives.DrawLine(
            batch,
            a,
            b,
            ScreenBreakFinisherTuning.ShardDarkEdge * fade,
            ScreenBreakFinisherTuning.ShardDarkEdgeWidth
        );
        Vector2 offset = normal * ScreenBreakFinisherTuning.ShardDispersionOffset;
        Weep2DPrimitives.DrawLine(
            batch,
            a + offset,
            b + offset,
            ScreenBreakFinisherTuning.ShardRedDispersion * (fade * light),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
        Weep2DPrimitives.DrawLine(
            batch,
            a - offset,
            b - offset,
            ScreenBreakFinisherTuning.ShardCyanDispersion * (fade * light),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
        Weep2DPrimitives.DrawLine(
            batch,
            a,
            b,
            rim
                * (
                    light
                    * (
                        ScreenBreakFinisherTuning.ShardGlintBase
                        + ScreenBreakFinisherTuning.ShardGlintGain * glint
                    )
                ),
            ScreenBreakFinisherTuning.ShardRimWidth
        );
    }
}
