using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class RainbladeFlowerSystem
{
    private static Asset<Texture2D>? voidHaloAsset;
    private static Asset<Texture2D>? petalAsset;
    private static Asset<Texture2D>? petalGlowAsset;
    private static Asset<Texture2D>? coreAsset;
    private static Asset<Texture2D>? coreGlowAsset;
    private static Asset<Texture2D>? coreFlashAsset;

    private static void LoadDrawAssets()
    {
        if (Main.dedServ)
            return;

        voidHaloAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladeVoidHalo"
        );
        petalAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladePetal"
        );
        petalGlowAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladePetalGlow"
        );
        coreAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladeCore"
        );
        coreGlowAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladeCoreGlow"
        );
        coreFlashAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladeCoreFlash"
        );
    }

    private static void UnloadDrawAssets()
    {
        voidHaloAsset = null;
        petalAsset = null;
        petalGlowAsset = null;
        coreAsset = null;
        coreGlowAsset = null;
        coreFlashAsset = null;
    }

    internal static bool HasAnyDrawable()
    {
        if (!IsEnabled() || Main.gameMenu || Main.dedServ)
            return false;
        for (int i = 0; i < Flowers.Count; i++)
        {
            if (CanPresent(Flowers[i]))
                return true;
        }
        return false;
    }

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (
            !IsEnabled()
            || Main.dedServ
            || Flowers.Count == 0
            || batch is not { IsDisposed: false }
            || device is not { IsDisposed: false }
        )
            return;
        DrawBacking(batch);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.BackGlow);
        DrawAuraPass(batch, BlendState.AlphaBlend, AuraPass.Ink);
        DrawPetalPass(batch, device, BlendState.AlphaBlend, false);
        DrawPetalPass(batch, device, BlendState.Additive, true);
        DrawCorePass(batch, BlendState.Additive, CoreLayer.Glow);
        DrawAuraPass(batch, BlendState.Additive, AuraPass.FrontGlow);
        DrawCorePass(batch, BlendState.AlphaBlend, CoreLayer.Body);
        DrawCorePass(batch, BlendState.Additive, CoreLayer.Flash);
    }

    private enum CoreLayer
    {
        Glow,
        Body,
        Flash,
    }

    private static void DrawPetalPass(
        SpriteBatch batch,
        GraphicsDevice device,
        BlendState blend,
        bool glow
    )
    {
        Effect? effect = ShaderLoader.RainbladePetalShader;
        if (
            !WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.RiftNoise, out Texture2D? noise)
            || effect is not { IsDisposed: false }
        )
            effect = null;
        var asset = glow ? petalGlowAsset : petalAsset;
        if (asset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;
        try
        {
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (!CanPresent(flower))
                    continue;
                float tick = NormalizedTick(flower.Age, flower.TotalDuration);
                FlowerState state = EvaluateTimeline(tick);
                if (!state.Active || state.PetalAlpha <= 0.01f)
                    continue;
                DrawSingleFlowerPetals(
                    batch,
                    device,
                    blend,
                    effect,
                    noise,
                    texture,
                    flower,
                    state,
                    tick,
                    glow
                );
            }
        }
        finally
        {
            if (!device.IsDisposed)
            {
                device.Textures[1] = null;
                device.SamplerStates[1] = SamplerState.LinearClamp;
            }
        }
    }

    private static void DrawSingleFlowerPetals(
        SpriteBatch batch,
        GraphicsDevice device,
        BlendState blend,
        Effect? effect,
        Texture2D? noise,
        Texture2D texture,
        Flower flower,
        in FlowerState state,
        float tick,
        bool glow
    )
    {
        Vector2 center = flower.Center - Main.screenPosition;
        Matrix plane =
            Matrix.CreateTranslation(-center.X, -center.Y, 0f)
            * Matrix.CreateRotationZ(-flower.SlashAngle)
            * Matrix.CreateScale(1f, RainbladeFlowerTuning.PlaneCompression, 1f)
            * Matrix.CreateRotationZ(flower.SlashAngle)
            * Matrix.CreateTranslation(center.X, center.Y, 0f);
        float radius = PetalRadius(flower.Diameter) * state.PetalScale;
        float baseTilt =
            MathHelper.ToRadians(RainbladeFlowerTuning.PetalBaseTiltDegrees)
            + flower.Aura.FlowerTilt
            + state.CurlRadians;
        float alpha = state.PetalAlpha * (glow ? RainbladeFlowerTuning.PetalGlowAlpha : 1f);
        float plasma =
            1f - MathHelper.Clamp(tick / RainbladeFlowerTuning.DiamondPopPeakTick, 0f, 1f);
        float scrollTime = tick / RainbladeFlowerTuning.TicksPerSecond;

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
            for (int order = 0; order < RainbladeFlowerTuning.PetalOrder.Length; order++)
            {
                int i = RainbladeFlowerTuning.PetalOrder[order];
                if (effect != null && noise != null)
                {
                    ShaderLoader.ConfigureRainbladePetal(
                        effect,
                        plasma,
                        state.ErodeFront,
                        state.BurnFade,
                        scrollTime,
                        glow,
                        RainbladeFlowerTuning.PetalErodeOffsets[i],
                        RainbladeFlowerTuning.PetalNoiseSeeds[i]
                    );
                    effect.CurrentTechnique.Passes[0].Apply();
                    device.Textures[1] = noise;
                    device.SamplerStates[1] = SamplerState.LinearWrap;
                }
                float rotation = RainbladeFlowerTuning.PetalAngles[i] + baseTilt;
                DrawPetal(batch, texture, center, rotation, radius, alpha, i);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static void DrawBacking(SpriteBatch batch)
    {
        if (voidHaloAsset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;
        if (texture.Width <= 0)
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
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (!CanPresent(flower))
                    continue;
                FlowerState state = EvaluateTimelineAtAge(flower.Age, flower.TotalDuration);
                if (!state.Active || state.HaloAlpha <= 0.01f)
                    continue;
                float span = PetalRadius(flower.Diameter) * 2f;
                float scale = span * RainbladeFlowerTuning.BackingScale / texture.Width;
                batch.Draw(
                    texture,
                    flower.Center - Main.screenPosition,
                    null,
                    Color.White * state.HaloAlpha,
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

    private static void DrawCorePass(SpriteBatch batch, BlendState blend, CoreLayer layer)
    {
        Asset<Texture2D>? asset = layer switch
        {
            CoreLayer.Glow => coreGlowAsset,
            CoreLayer.Flash => coreFlashAsset,
            _ => coreAsset,
        };
        if (asset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;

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
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (CanPresent(flower) && flower.CoreActive)
                    DrawCore(batch, texture, flower, layer);
            }
        }
        finally
        {
            batch.End();
        }
    }

    private static bool CanPresent(Flower flower) => CanPresentOwner(flower.Owner);

    private static void DrawPetal(
        SpriteBatch batch,
        Texture2D texture,
        Vector2 origin,
        float rotation,
        float radius,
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
        // Uniform X/Y scale preserves exact Crimson Knot petal aspect ratio.
        float uniformScale = radius / RainbladeFlowerTuning.PetalTextureLength;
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
            new Vector2(uniformScale, uniformScale),
            RainbladeFlowerTuning.PetalFlip[index]
                ? SpriteEffects.FlipVertically
                : SpriteEffects.None,
            0f
        );
    }

    private static void DrawCore(
        SpriteBatch batch,
        Texture2D texture,
        Flower flower,
        CoreLayer layer
    )
    {
        FlowerState state = EvaluateTimelineAtAge(flower.Age, flower.TotalDuration);
        if (!state.Active || state.DiamondAlpha <= 0.01f)
            return;
        float alpha =
            layer == CoreLayer.Flash
                ? state.PopFlash * RainbladeFlowerTuning.CoreFlashAlphaScale
                : state.DiamondAlpha;
        if (
            layer == CoreLayer.Flash
            && state.PopFlash <= RainbladeFlowerTuning.CoreFlashDrawThreshold
        )
            return;
        float baseSize =
            PetalRadius(flower.Diameter) * 2f * RainbladeFlowerTuning.CoreDiameterRatio;
        Vector2 scale = new(
            baseSize * state.DiamondScaleX / RainbladeFlowerTuning.CoreTextureSize,
            baseSize * state.DiamondScaleY / RainbladeFlowerTuning.CoreTextureSize
        );
        // Diamond & vertical needle always stay screen-vertical (rotation = 0f).
        batch.Draw(
            texture,
            flower.Center - Main.screenPosition,
            null,
            Color.White * alpha,
            0f,
            new Vector2(RainbladeFlowerTuning.CoreTextureSize * 0.5f),
            scale,
            SpriteEffects.None,
            0f
        );
    }
}
