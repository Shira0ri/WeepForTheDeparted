using System;
using System.Linq;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    internal static bool HasAnyDrawable() =>
        IsEnabled() && !Main.gameMenu && !Main.dedServ && Flowers.Any(CanPresent);

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (!IsEnabled() || Main.dedServ || Flowers.Count == 0)
            return;
        DrawBacking(batch);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.BackGlow);
        DrawAuraPass(batch, BlendState.AlphaBlend, AuraPass.Ink);
        DrawPetalPass(batch, device, BlendState.AlphaBlend, false);
        DrawPetalPass(batch, device, BlendState.Additive, true);
        DrawPass(batch, BlendState.Additive, true, true);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.FrontGlow);
        DrawPass(batch, BlendState.AlphaBlend, false, true);
    }

    private static void DrawPetalPass(
        SpriteBatch batch,
        GraphicsDevice device,
        BlendState blend,
        bool glow
    )
    {
        Effect? effect = ShaderLoader.RainbladePetalShader;
        Texture2D? noise = ChrysosShaderLoader.RiftNoise?.Value;
        if (noise == null)
            effect = null;
        try
        {
            foreach (Flower flower in Flowers.Where(CanPresent))
            {
                Vector2 center = flower.Center - Main.screenPosition;
                Matrix plane =
                    Matrix.CreateTranslation(-center.X, -center.Y, 0f)
                    * Matrix.CreateRotationZ(-flower.SlashAngle)
                    * Matrix.CreateScale(1f, RainbladeFlowerTuning.PlaneCompression, 1f)
                    * Matrix.CreateRotationZ(flower.SlashAngle)
                    * Matrix.CreateTranslation(center.X, center.Y, 0f);
                batch.Begin(
                    SpriteSortMode.Immediate,
                    blend,
                    Main.DefaultSamplerState,
                    DepthStencilState.None,
                    Main.Rasterizer,
                    effect,
                    plane * Main.GameViewMatrix.TransformationMatrix
                );
                try
                {
                    float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
                    float release = MathHelper.Clamp(
                        (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
                        0f,
                        1f
                    );
                    if (effect != null && noise != null)
                    {
                        ShaderLoader.ConfigureRainbladePetal(
                            effect,
                            1f - reveal,
                            release,
                            Main.GlobalTimeWrappedHourly,
                            glow
                        );
                        device.Textures[1] = noise;
                        device.SamplerStates[1] = SamplerState.LinearWrap;
                        effect.CurrentTechnique.Passes[0].Apply();
                    }
                    DrawFlower(batch, flower, glow, false);
                }
                finally
                {
                    batch.End();
                }
            }
        }
        finally
        {
            device.Textures[1] = null;
            device.SamplerStates[1] = SamplerState.LinearClamp;
        }
    }

    private static void DrawBacking(SpriteBatch batch)
    {
        Texture2D texture = ModContent
            .Request<Texture2D>("WeepForTheDeparted/Assets/Textures/RainbladeVoidHalo")
            .Value;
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
            {
                float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
                float release = MathHelper.Clamp(
                    (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
                    0f,
                    1f
                );
                float scale = flower.Diameter * RainbladeFlowerTuning.BackingScale / texture.Width;
                batch.Draw(
                    texture,
                    flower.Center - Main.screenPosition,
                    null,
                    Color.White * (reveal * (1f - release)),
                    0f,
                    texture.Size() * 0.5f,
                    scale,
                    SpriteEffects.None,
                    0f
                );
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawPass(SpriteBatch batch, BlendState blend, bool glow, bool coreOnly)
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
                DrawFlower(batch, flower, glow, coreOnly);
        }
        finally
        {
            batch.End();
        }
    }

    private static bool CanPresent(Flower flower) => CanPresentOwner(flower.Owner);

    private static void DrawFlower(SpriteBatch batch, Flower flower, bool glow, bool coreOnly)
    {
        float reveal = MathHelper.Clamp(flower.Age / flower.RevealAt, 0f, 1f);
        float hold = MathHelper.Clamp(flower.Age / flower.BreakupAt, 0f, 1f);
        float release = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.PetalTailSeconds,
            0f,
            1f
        );
        Vector2 center = flower.Center - Main.screenPosition;
        if (!coreOnly)
            DrawPetals(
                batch,
                center,
                PetalRadius(flower.Diameter),
                reveal,
                hold,
                release,
                glow,
                flower.Aura.FlowerTilt,
                flower.SlashAngle
            );
        if (coreOnly)
            DrawCore(batch, center, flower, glow);
    }

    private static void DrawPetals(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float reveal,
        float hold,
        float release,
        bool glow,
        float tilt,
        float slashAngle
    )
    {
        Texture2D texture = ModContent
            .Request<Texture2D>(
                glow
                    ? "WeepForTheDeparted/Assets/Textures/RainbladePetalGlow"
                    : "WeepForTheDeparted/Assets/Textures/RainbladePetal"
            )
            .Value;
        for (int order = 0; order < RainbladeFlowerTuning.PetalOrder.Length; order++)
        {
            int i = RainbladeFlowerTuning.PetalOrder[order];
            bool back = order < RainbladeFlowerTuning.BackPetalCount;
            float depthScale = back ? RainbladeFlowerTuning.BackPetalScale : 1f;
            float backValue = glow
                ? RainbladeFlowerTuning.BackPetalGlow
                : RainbladeFlowerTuning.BackPetalValue;
            Vector2 axis = (RainbladeFlowerTuning.PetalAngles[i] + tilt).ToRotationVector2();
            Vector2 tangent = new(-axis.Y, axis.X);
            Vector2 origin =
                center
                + radius
                    * (
                        axis * ReleaseDistance(release)
                        + tangent * RainbladeFlowerTuning.ReleaseWind * release
                    );
            float length =
                radius
                * BloomScale(reveal, hold)
                * RainbladeFlowerTuning.PetalLengths[i]
                * depthScale;
            float width =
                radius
                * RainbladeFlowerTuning.PetalWidthScale
                * RainbladeFlowerTuning.PetalWidths[i]
                * depthScale
                * BloomScale(reveal, hold)
                * (1f - RainbladeFlowerTuning.ReleasePinch * release);
            DrawPetal(
                batch,
                texture,
                origin,
                axis.ToRotation()
                    - RainbladeFlowerTuning.SettleRadians * hold
                    + RainbladeFlowerTuning.ReleaseCurl * release,
                length,
                width,
                (
                    1f
                    - RainbladeFlowerTuning.PetalDepthShade
                        * (1f - MathF.Sin(axis.ToRotation() - slashAngle))
                ) * (back ? backValue : 1f),
                i
            );
        }
    }

    private static void DrawPetal(
        SpriteBatch batch,
        Texture2D texture,
        Vector2 origin,
        float rotation,
        float length,
        float halfWidth,
        float alpha,
        int index
    )
    {
        int row = RainbladeFlowerTuning.PetalVariants[index];
        Rectangle source = new(
            0,
            row * (int)RainbladeFlowerTuning.PetalVariantHeight,
            texture.Width,
            (int)RainbladeFlowerTuning.PetalVariantHeight
        );
        Vector2 scale = new(
            length / RainbladeFlowerTuning.PetalTextureLength,
            halfWidth / RainbladeFlowerTuning.PetalTextureHalfWidth
        );
        batch.Draw(
            texture,
            origin,
            source,
            Color.White * alpha,
            rotation,
            new Vector2(
                RainbladeFlowerTuning.PetalTextureRootX,
                RainbladeFlowerTuning.PetalTextureRootY
            ),
            scale,
            RainbladeFlowerTuning.PetalFlip[index]
                ? SpriteEffects.FlipVertically
                : SpriteEffects.None,
            0f
        );
    }

    private static void DrawCore(SpriteBatch batch, Vector2 center, Flower flower, bool glow)
    {
        if (
            !flower.CoreActive
            || flower.Age >= flower.BreakupAt + RainbladeFlowerTuning.CoreTailSeconds
        )
            return;
        float release = MathHelper.Clamp(
            (flower.Age - flower.BreakupAt) / RainbladeFlowerTuning.CoreTailSeconds,
            0f,
            1f
        );
        float reveal = MathHelper.Clamp(
            flower.Age / RainbladeFlowerTuning.CoreRevealSeconds,
            0f,
            1f
        );
        float factor = CoreDiamondFactor(release);
        float opacity = glow ? CoreFadeFactor(release) : factor;
        float sizeFactor = factor;
        Texture2D texture = ModContent
            .Request<Texture2D>(
                glow
                    ? "WeepForTheDeparted/Assets/Textures/RainbladeCoreGlow"
                    : "WeepForTheDeparted/Assets/Textures/RainbladeCore"
            )
            .Value;
        float size =
            flower.Diameter
            * RainbladeFlowerTuning.CoreRadiusScale
            * RainbladeFlowerTuning.CoreTextureDiameterScale
            * sizeFactor;
        batch.Draw(
            texture,
            center,
            null,
            Color.White * (reveal * opacity),
            0f,
            new Vector2(RainbladeFlowerTuning.CoreTextureSize / 2f),
            size / RainbladeFlowerTuning.CoreTextureSize,
            SpriteEffects.None,
            0f
        );
    }
}
