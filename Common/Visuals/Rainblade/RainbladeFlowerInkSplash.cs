using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal static class RainbladeFlowerInkSplash
{
    internal static void CreateInkSplash(
        RainbladeFlowerAuraData.AuraRandom random,
        RainbladeFlowerAuraData aura
    )
    {
        aura.InkSplashVariant = random.RandomInt(0, RainbladeFlowerTuning.InkSplashVariants - 1);
        aura.InkSplashFlipY = random.Next() < 0.5f;
        aura.InkSplashAngleJitter = random.Range(
            -RainbladeFlowerTuning.InkSplashAngleJitter,
            RainbladeFlowerTuning.InkSplashAngleJitter
        );

        int count = random.RandomInt(
            RainbladeFlowerTuning.InkDropletMinCount,
            RainbladeFlowerTuning.InkDropletMaxCount
        );
        aura.InkDroplets = new RainbladeFlowerAuraData.InkDroplet[count];
        for (int i = 0; i < count; i++)
        {
            float t = count > 1 ? (float)i / (count - 1) : 0.5f;
            float baseOffset = MathHelper.Lerp(
                -RainbladeFlowerTuning.InkDropletConeHalfAngle,
                RainbladeFlowerTuning.InkDropletConeHalfAngle,
                t
            );
            float jitter = random.Range(-0.09f, 0.09f);
            float angleOffset = MathHelper.Clamp(
                baseOffset + jitter,
                -RainbladeFlowerTuning.InkDropletConeHalfAngle,
                RainbladeFlowerTuning.InkDropletConeHalfAngle
            );
            aura.InkDroplets[i] = new RainbladeFlowerAuraData.InkDroplet(
                angleOffset,
                random.Range(
                    RainbladeFlowerTuning.InkDropletMinReach,
                    RainbladeFlowerTuning.InkDropletMaxReach
                ),
                random.Range(
                    RainbladeFlowerTuning.InkDropletMinRadius,
                    RainbladeFlowerTuning.InkDropletMaxRadius
                ),
                random.Range(
                    RainbladeFlowerTuning.InkDropletMinSpeedBias,
                    RainbladeFlowerTuning.InkDropletMaxSpeedBias
                )
            );
        }
    }

    internal ref struct PassScope
    {
        private readonly SpriteBatch? batch;
        private bool active;

        internal PassScope(SpriteBatch batch)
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
            this.batch = batch;
            active = true;
        }

        public void Dispose()
        {
            if (!active)
                return;
            active = false;
            if (batch is { IsDisposed: false })
                batch.End();
        }
    }

    internal static PassScope BeginPass(SpriteBatch batch) => new(batch);

    internal static void DrawSingleInkSplash(
        SpriteBatch batch,
        Texture2D texture,
        Vector2 screenCenter,
        float radius,
        float slashAngle,
        RainbladeFlowerAuraData aura,
        RainbladeFlowerTimeline.FlowerState state
    )
    {
        int row = Math.Clamp(aura.InkSplashVariant, 0, RainbladeFlowerTuning.InkSplashVariants - 1);
        int rowHeight = (int)RainbladeFlowerTuning.InkSplashTextureHeight;
        Rectangle source = new(
            0,
            row * rowHeight,
            (int)RainbladeFlowerTuning.InkSplashTextureWidth,
            rowHeight
        );
        float rotation = slashAngle + aura.InkSplashAngleJitter;
        Vector2 cutDir = rotation.ToRotationVector2();
        float baseScale =
            radius
            * RainbladeFlowerTuning.InkSplashLengthScale
            / RainbladeFlowerTuning.InkSplashTextureWidth;
        Vector2 scale = new(baseScale * state.InkSplashScaleX, baseScale * state.InkSplashScaleY);
        Vector2 position = screenCenter + cutDir * (radius * state.InkSplashOffset);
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
            aura.InkSplashFlipY ? SpriteEffects.FlipVertically : SpriteEffects.None,
            0f
        );
    }

    internal static void DrawInkDroplets(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float slashAngle,
        RainbladeFlowerAuraData aura,
        RainbladeFlowerTimeline.FlowerState state
    )
    {
        float alpha = state.InkSplashAlpha;
        if (alpha <= RainbladeFlowerTuning.MinDrawAlpha || state.InkDropletPhase <= 0f)
            return;

        Color inkColor = RainbladeFlowerTuning.AuraInk * alpha;
        Color rimColor =
            RainbladeFlowerTuning.AuraBloom * (RainbladeFlowerTuning.InkDropletRimOpacity * alpha);
        RainbladeFlowerAuraData.InkDroplet[] droplets = aura.InkDroplets;
        for (int i = 0; i < droplets.Length; i++)
        {
            RainbladeFlowerAuraData.InkDroplet drop = droplets[i];
            float flight = RainbladeFlowerTimeline.EaseOutQuart(
                MathHelper.Clamp(state.InkDropletPhase * drop.SpeedBias, 0f, 1f)
            );
            Vector2 dir = (slashAngle + drop.AngleOffset).ToRotationVector2();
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
