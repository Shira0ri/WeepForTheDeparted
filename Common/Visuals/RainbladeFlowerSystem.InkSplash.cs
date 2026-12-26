using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    private static void CreateInkSplash(AuraRandom random, AuraData aura)
    {
        aura.InkSplashVariant = RandomInt(random, 0, RainbladeFlowerTuning.InkSplashVariants - 1);
        aura.InkSplashFlipY = random.Next() < 0.5f;
        aura.InkSplashAngleJitter = Range(
            random,
            -RainbladeFlowerTuning.InkSplashAngleJitter,
            RainbladeFlowerTuning.InkSplashAngleJitter
        );

        int count = RandomInt(
            random,
            RainbladeFlowerTuning.InkDropletMinCount,
            RainbladeFlowerTuning.InkDropletMaxCount
        );
        aura.InkDroplets = new InkDroplet[count];
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (float)i / (count - 1) : 0.5f;
            float baseOffset = MathHelper.Lerp(
                -RainbladeFlowerTuning.InkDropletConeHalfAngle,
                RainbladeFlowerTuning.InkDropletConeHalfAngle,
                t
            );
            float jitter = Range(random, -0.09f, 0.09f);
            float angleOffset = MathHelper.Clamp(
                baseOffset + jitter,
                -RainbladeFlowerTuning.InkDropletConeHalfAngle,
                RainbladeFlowerTuning.InkDropletConeHalfAngle
            );
            aura.InkDroplets[i] = new InkDroplet(
                angleOffset,
                Range(
                    random,
                    RainbladeFlowerTuning.InkDropletMinReach,
                    RainbladeFlowerTuning.InkDropletMaxReach
                ),
                Range(
                    random,
                    RainbladeFlowerTuning.InkDropletMinRadius,
                    RainbladeFlowerTuning.InkDropletMaxRadius
                ),
                Range(
                    random,
                    RainbladeFlowerTuning.InkDropletMinSpeedBias,
                    RainbladeFlowerTuning.InkDropletMaxSpeedBias
                )
            );
        }
    }

    private static void DrawInkSplashPass(SpriteBatch batch)
    {
        if (inkSplashAsset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;

        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Deferred,
                ChrysosRenderState.NonPremultipliedToRT,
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
                if (!CanPresent(flower))
                    continue;
                FlowerState state = flower.State;
                if (!state.Active || state.InkSplashAlpha <= RainbladeFlowerTuning.MinDrawAlpha)
                    continue;
                DrawSingleInkSplash(batch, texture, flower, state);
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    private static void DrawSingleInkSplash(
        SpriteBatch batch,
        Texture2D texture,
        Flower flower,
        FlowerState state
    )
    {
        int row = Math.Clamp(
            flower.Aura.InkSplashVariant,
            0,
            RainbladeFlowerTuning.InkSplashVariants - 1
        );
        int rowHeight = (int)RainbladeFlowerTuning.InkSplashTextureHeight;
        Rectangle source = new(
            0,
            row * rowHeight,
            (int)RainbladeFlowerTuning.InkSplashTextureWidth,
            rowHeight
        );
        float rotation = flower.SlashAngle + flower.Aura.InkSplashAngleJitter;
        Vector2 cutDir = rotation.ToRotationVector2();
        float radius = PetalRadius(flower.Diameter);
        float baseScale =
            radius
            * RainbladeFlowerTuning.InkSplashLengthScale
            / RainbladeFlowerTuning.InkSplashTextureWidth;
        Vector2 scale = new(baseScale * state.InkSplashScaleX, baseScale * state.InkSplashScaleY);
        Vector2 position =
            flower.Center - Main.screenPosition + cutDir * (radius * state.InkSplashOffset);
        // Straight-alpha NonPremultipliedToRT: keep vertex RGB at 1 so hardware applies alpha once.
        Color tint = new(1f, 1f, 1f, state.InkSplashAlpha);
        batch.Draw(
            texture,
            position,
            source,
            tint,
            rotation,
            new Vector2(
                RainbladeFlowerTuning.InkSplashOriginX,
                RainbladeFlowerTuning.InkSplashOriginY
            ),
            scale,
            flower.Aura.InkSplashFlipY ? SpriteEffects.FlipVertically : SpriteEffects.None,
            0f
        );
    }

    private static void DrawInkDroplets(
        SpriteBatch batch,
        Flower flower,
        Vector2 center,
        float radius
    )
    {
        FlowerState state = flower.State;
        float alpha = state.InkSplashAlpha;
        if (alpha <= RainbladeFlowerTuning.MinDrawAlpha || state.InkDropletPhase <= 0f)
            return;

        Color inkColor = RainbladeFlowerTuning.AuraInk * alpha;
        Color rimColor =
            RainbladeFlowerTuning.AuraBloom * (RainbladeFlowerTuning.InkDropletRimOpacity * alpha);
        InkDroplet[] droplets = flower.Aura.InkDroplets;
        for (int i = 0; i < droplets.Length; i++)
        {
            InkDroplet drop = droplets[i];
            float flight = EaseOutQuart(
                MathHelper.Clamp(state.InkDropletPhase * drop.SpeedBias, 0f, 1f)
            );
            Vector2 dir = (flower.SlashAngle + drop.AngleOffset).ToRotationVector2();
            float distance =
                MathHelper.Lerp(RainbladeFlowerTuning.InkDropletStartRadius, drop.Reach, flight)
                * radius;
            float dropRadius = MathF.Max(1.4f, drop.Radius * radius * (1.10f - 0.35f * flight));
            Vector2 pos = center + dir * distance;
            Weep2DPrimitives.DrawFilledCircle(
                batch,
                pos,
                dropRadius * RainbladeFlowerTuning.InkDropletRimScale,
                rimColor,
                10
            );
            Weep2DPrimitives.DrawFilledCircle(batch, pos, dropRadius, inkColor, 10);
        }
    }
}
