using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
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
        Texture2D texture = ModContent
            .Request<Texture2D>("WeepForTheDeparted/Assets/Textures/RainbladePetal")
            .Value;
        float scaleY = halfWidth / RainbladeFlowerTuning.PetalTextureHalfWidth;
        float scaleX = length / RainbladeFlowerTuning.PetalTextureLength;
        float tipY = RainbladeFlowerTuning.PetalTextureTipOffset * scaleY;
        float correction = length / MathF.Sqrt(length * length + tipY * tipY);
        Vector2 scale = new(scaleX * correction, scaleY * correction);
        float rotation = axis.ToRotation() + curl;
        batch.Draw(
            texture,
            origin,
            null,
            Color.White * (reveal * alpha),
            rotation,
            new Vector2(
                RainbladeFlowerTuning.PetalTextureRootX,
                RainbladeFlowerTuning.PetalTextureRootY
            ),
            scale,
            SpriteEffects.None,
            0f
        );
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
