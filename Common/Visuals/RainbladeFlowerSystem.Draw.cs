using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    internal static bool HasAnyDrawable() =>
        !Main.gameMenu && !Main.dedServ && Flowers.Any(CanPresent);

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (Main.dedServ || Flowers.Count == 0)
            return;
        batch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            foreach (Flower flower in Flowers.Where(CanPresent))
                DrawFlower(batch, flower);
        }
        finally
        {
            batch.End();
        }
    }

    private static bool CanPresent(Flower flower) => CanPresentOwner(flower.Owner);

    private static void DrawFlower(SpriteBatch batch, Flower flower)
    {
        float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
        float hold = MathHelper.Clamp(flower.Age / flower.BreakupAt, 0f, 1f);
        float release = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
            0f,
            1f
        );
        Vector2 center = flower.Center - Main.screenPosition;
        DrawPetals(batch, center, PetalRadius(flower.Diameter), reveal, hold, release);
        DrawCore(batch, center, flower);
    }

    private static void DrawPetals(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float reveal,
        float hold,
        float release
    )
    {
        float push = ReleaseDistance(release);
        float alpha = ReleaseAlpha(release);
        for (int i = 0; i < RainbladeFlowerTuning.PetalAngles.Length; i++)
        {
            Vector2 axis = RainbladeFlowerTuning.PetalAngles[i].ToRotationVector2();
            Vector2 origin = center + axis * push;
            float curl = release * (i % 2 == 0 ? 1f : -1f) * RainbladeFlowerTuning.PetalReleaseCurl;
            float length =
                radius
                * HoldLengthScale(hold)
                * (1f - RainbladeFlowerTuning.PetalLengthShrink * release);
            float width =
                radius
                * RainbladeFlowerTuning.PetalWidthScale
                * (1f - RainbladeFlowerTuning.PetalWidthShrink * release);
            DrawPetal(batch, origin, axis, length, width, reveal, alpha, curl);
        }
    }

    private static void DrawPetal(
        SpriteBatch batch,
        Vector2 origin,
        Vector2 axis,
        float length,
        float halfWidth,
        float reveal,
        float alpha,
        float curl
    )
    {
        Vector2 side = new(-axis.Y, axis.X);
        Vector2 tip = origin + axis * length;
        float rimReveal = MathHelper.Clamp(
            (reveal - RainbladeFlowerTuning.PetalRimRevealDelay)
                / RainbladeFlowerTuning.PetalRimRevealWindow,
            0f,
            1f
        );
        for (int step = 0; step < RainbladeFlowerTuning.PetalCurveSegments; step++)
        {
            float t0 = step / (float)RainbladeFlowerTuning.PetalCurveSegments;
            float t1 = (step + 1) / (float)RainbladeFlowerTuning.PetalCurveSegments;
            DrawPetalSegment(
                batch,
                origin,
                axis,
                side,
                length,
                halfWidth,
                t0,
                t1,
                curl,
                reveal,
                rimReveal,
                alpha
            );
        }
        Weep2DPrimitives.DrawLine(
            batch,
            origin,
            tip,
            RainbladeFlowerTuning.PetalSpine * (reveal * alpha),
            Math.Max(
                RainbladeFlowerTuning.MinPetalSpineWidth,
                halfWidth * RainbladeFlowerTuning.PetalSpineWidthScale
            )
        );
    }

    private static void DrawPetalSegment(
        SpriteBatch batch,
        Vector2 origin,
        Vector2 axis,
        Vector2 side,
        float length,
        float halfWidth,
        float t0,
        float t1,
        float curl,
        float reveal,
        float rimReveal,
        float alpha
    )
    {
        Vector2 a0 = PetalEdge(origin, axis, side, length, halfWidth, t0, curl, -1f);
        Vector2 a1 = PetalEdge(origin, axis, side, length, halfWidth, t1, curl, -1f);
        Vector2 b0 = PetalEdge(origin, axis, side, length, halfWidth, t0, curl, 1f);
        Vector2 b1 = PetalEdge(origin, axis, side, length, halfWidth, t1, curl, 1f);
        Color fill = RainbladeFlowerTuning.PetalFill * (reveal * alpha);
        float fillWidth = Math.Max(
            RainbladeFlowerTuning.MinPetalStrokeWidth,
            halfWidth * RainbladeFlowerTuning.PetalFillWidthScale
        );
        Weep2DPrimitives.DrawLine(
            batch,
            a0,
            b0,
            fill,
            Math.Max(
                RainbladeFlowerTuning.MinPetalBridgeWidth,
                length
                    / RainbladeFlowerTuning.PetalCurveSegments
                    * RainbladeFlowerTuning.PetalBridgeOverlap
            )
        );
        Weep2DPrimitives.DrawLine(batch, a0, a1, fill, fillWidth);
        Weep2DPrimitives.DrawLine(batch, b0, b1, fill, fillWidth);
        Color rim = RainbladeFlowerTuning.PetalRim * (rimReveal * alpha);
        float rimWidth = Math.Max(
            RainbladeFlowerTuning.MinRimWidth,
            halfWidth * RainbladeFlowerTuning.PetalRimWidthScale
        );
        Weep2DPrimitives.DrawLine(batch, a0, a1, rim, rimWidth);
        Weep2DPrimitives.DrawLine(batch, b0, b1, rim, rimWidth);
    }

    private static Vector2 PetalEdge(
        Vector2 origin,
        Vector2 axis,
        Vector2 side,
        float length,
        float halfWidth,
        float t,
        float curl,
        float sideSign
    )
    {
        float widthAsymmetry =
            sideSign < 0f
                ? RainbladeFlowerTuning.PetalAsymmetryBase
                    + (1f - t) * RainbladeFlowerTuning.PetalAsymmetryTaper
                : 1f;
        float width = MathF.Sin(MathHelper.Pi * t) * halfWidth * widthAsymmetry;
        float bow = curl * t * t * length;
        return origin + axis * (t * length) + side * (bow + width * sideSign);
    }

    private static void DrawCore(SpriteBatch batch, Vector2 center, Flower flower)
    {
        if (
            !flower.CoreActive
            || flower.Age >= flower.BreakupAt + RainbladeFlowerTuning.CoreTailSeconds
        )
            return;
        float coreRelease = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.CoreTailSeconds,
            0f,
            1f
        );
        float fade = CoreFadeFactor(coreRelease);
        float radius = flower.Diameter * RainbladeFlowerTuning.CoreRadiusScale;
        float coreReveal = MathHelper.Clamp(
            flower.Age / RainbladeFlowerTuning.CoreRevealSeconds,
            0f,
            1f
        );
        DrawSoftCore(
            batch,
            center,
            radius * RainbladeFlowerTuning.CoreHaloScale,
            RainbladeFlowerTuning.CoreHalo * (coreReveal * fade * coreRelease)
        );
        DrawCoreGlow(batch, center, radius, coreReveal, coreRelease, fade);
        float diamondFactor = CoreDiamondFactor(coreRelease);
        if (diamondFactor > 0f)
            DrawCoreDiamond(batch, center, radius, diamondFactor, coreReveal * diamondFactor);
    }

    private static void DrawCoreGlow(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float reveal,
        float release,
        float fade
    )
    {
        float glowRadius =
            radius
            * RainbladeFlowerTuning.CoreGlowRadiusScale
            * (1f + release * RainbladeFlowerTuning.CoreGlowRise);
        Color glow =
            Color.Lerp(RainbladeFlowerTuning.CoreInner, RainbladeFlowerTuning.ReleasedCore, release)
            * (reveal * fade * release);
        DrawSoftCore(batch, center, glowRadius, glow);
    }

    private static void DrawSoftCore(SpriteBatch batch, Vector2 center, float radius, Color color)
    {
        for (int layer = RainbladeFlowerTuning.CoreSoftLayers; layer > 0; layer--)
        {
            float scale = layer / (float)RainbladeFlowerTuning.CoreSoftLayers;
            Weep2DPrimitives.DrawFilledCircle(
                batch,
                center,
                radius * scale,
                color * RainbladeFlowerTuning.CoreSoftLayerOpacity,
                RainbladeFlowerTuning.CoreHaloSegments
            );
        }
    }

    private static void DrawCoreDiamond(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float diamondFactor,
        float alpha
    )
    {
        float diamond =
            radius
            * MathHelper.Lerp(
                RainbladeFlowerTuning.CoreCompactScale,
                RainbladeFlowerTuning.CoreDiamondScale,
                diamondFactor
            );
        float diamondHeight = diamond * RainbladeFlowerTuning.CoreDiamondVerticalScale;
        Color edge = RainbladeFlowerTuning.CoreEdge * alpha;
        DrawDiamond(
            batch,
            center + new Vector2(0f, -diamondHeight),
            center + new Vector2(diamond, 0f),
            center + new Vector2(0f, diamondHeight),
            center + new Vector2(-diamond, 0f),
            edge,
            Math.Max(
                RainbladeFlowerTuning.MinCoreStrokeWidth,
                radius * RainbladeFlowerTuning.CoreEdgeWidthScale
            )
        );
        float inner = diamond * RainbladeFlowerTuning.CoreInnerDiamondScale;
        DrawDiamond(
            batch,
            center + new Vector2(0f, -inner * RainbladeFlowerTuning.CoreDiamondVerticalScale),
            center + new Vector2(inner, 0f),
            center + new Vector2(0f, inner * RainbladeFlowerTuning.CoreDiamondVerticalScale),
            center + new Vector2(-inner, 0f),
            RainbladeFlowerTuning.CoreInner * alpha,
            Math.Max(
                RainbladeFlowerTuning.MinCoreInnerWidth,
                radius * RainbladeFlowerTuning.CoreInnerWidthScale
            )
        );
    }

    private static void DrawDiamond(
        SpriteBatch batch,
        Vector2 top,
        Vector2 right,
        Vector2 bottom,
        Vector2 left,
        Color color,
        float width
    )
    {
        Weep2DPrimitives.DrawLine(batch, top, right, color, width);
        Weep2DPrimitives.DrawLine(batch, right, bottom, color, width);
        Weep2DPrimitives.DrawLine(batch, bottom, left, color, width);
        Weep2DPrimitives.DrawLine(batch, left, top, color, width);
    }
}
