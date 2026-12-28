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

public static partial class RainbladeFlowerSystem
{
    private static Asset<Texture2D>? voidHaloAsset;
    private static Asset<Texture2D>? inkSplashAsset;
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
        inkSplashAsset = ModContent.Request<Texture2D>(
            "WeepForTheDeparted/Assets/Textures/RainbladeInkSplash"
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
        inkSplashAsset = null;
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
        DrawInkSplashPass(batch);
        DrawAuraPass(batch, BlendState.Additive, RainbladeFlowerAuraData.AuraPass.BackGlow);
        DrawAuraPass(batch, BlendState.AlphaBlend, RainbladeFlowerAuraData.AuraPass.Ink);
        DrawPetalPass(batch, device, BlendState.AlphaBlend, false);
        DrawPetalPass(batch, device, ChrysosRenderState.AdditivePreserveAlpha, true);
        DrawCorePass(batch, ChrysosRenderState.AdditivePreserveAlpha, CoreLayer.Glow);
        DrawAuraPass(batch, BlendState.Additive, RainbladeFlowerAuraData.AuraPass.FrontGlow);
        DrawCorePass(batch, BlendState.AlphaBlend, CoreLayer.Body);
        DrawCorePass(batch, ChrysosRenderState.AdditivePreserveAlpha, CoreLayer.Flash);
    }

    private static void DrawInkSplashPass(SpriteBatch batch)
    {
        if (inkSplashAsset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;

        bool began = false;
        try
        {
            RainbladeFlowerInkSplash.BeginPass(batch);
            began = true;
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (!CanPresent(flower))
                    continue;
                RainbladeFlowerTimeline.FlowerState state = flower.State;
                if (!state.Active || state.InkSplashAlpha <= RainbladeFlowerTuning.MinDrawAlpha)
                    continue;
                RainbladeFlowerInkSplash.DrawSingleInkSplash(
                    batch,
                    texture,
                    flower.Center - Main.screenPosition,
                    PetalRadius(flower.Diameter),
                    flower.SlashAngle,
                    flower.Aura,
                    state
                );
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    private static void DrawAuraPass(
        SpriteBatch batch,
        BlendState blend,
        RainbladeFlowerAuraData.AuraPass pass
    )
    {
        bool began = false;
        try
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
            began = true;
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (CanPresent(flower))
                    RainbladeFlowerAura.DrawAura(
                        batch,
                        flower.Center - Main.screenPosition,
                        PetalRadius(flower.Diameter),
                        flower.SlashAngle,
                        flower.Aura,
                        flower.State,
                        pass
                    );
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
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
            !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
            || effect is not { IsDisposed: false }
        )
            effect = null;
        var asset = glow ? petalGlowAsset : petalAsset;
        if (asset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;
        bool bindNoise = effect != null && noise != null;
        if (bindNoise)
        {
            device.Textures[1] = noise;
            device.SamplerStates[1] = SamplerState.LinearWrap;
        }
        try
        {
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (!CanPresent(flower))
                    continue;
                RainbladeFlowerTimeline.FlowerState state = flower.State;
                if (!state.Active || state.PetalAlpha <= RainbladeFlowerTuning.MinDrawAlpha)
                    continue;
                DrawSingleFlowerPetals(batch, blend, effect, bindNoise, texture, flower, glow);
            }
        }
        finally
        {
            if (bindNoise && !device.IsDisposed)
            {
                device.Textures[1] = null;
                device.SamplerStates[1] = SamplerState.LinearClamp;
            }
        }
    }

    private static void DrawSingleFlowerPetals(
        SpriteBatch batch,
        BlendState blend,
        Effect? effect,
        bool useShader,
        Texture2D texture,
        Flower flower,
        bool glow
    )
    {
        RainbladeFlowerTimeline.FlowerState state = flower.State;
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

        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Immediate,
                blend,
                Main.DefaultSamplerState,
                DepthStencilState.None,
                Main.Rasterizer,
                effect,
                plane * Main.GameViewMatrix.TransformationMatrix
            );
            began = true;
            if (useShader && effect != null)
                ShaderLoader.ConfigureRainbladePetalFlower(
                    effect,
                    state.Plasma,
                    state.ErodeFront,
                    state.BurnFade,
                    state.ScrollTime,
                    glow
                );
            for (int order = 0; order < RainbladeFlowerTuning.PetalOrder.Length; order++)
            {
                int i = RainbladeFlowerTuning.PetalOrder[order];
                if (useShader && effect != null)
                    ShaderLoader.ConfigureRainbladePetalInstance(
                        effect,
                        RainbladeFlowerTuning.PetalErodeOffsets[i],
                        RainbladeFlowerTuning.PetalNoiseSeeds[i]
                    );
                float rotation = RainbladeFlowerTuning.PetalAngles[i] + baseTilt;
                DrawPetal(batch, texture, center, rotation, radius, alpha, i);
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }

    private static void DrawBacking(SpriteBatch batch)
    {
        if (voidHaloAsset is not { IsLoaded: true, Value: { IsDisposed: false } texture })
            return;
        if (texture.Width <= 0)
            return;

        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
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
                RainbladeFlowerTimeline.FlowerState state = flower.State;
                if (!state.Active || state.HaloAlpha <= RainbladeFlowerTuning.MinDrawAlpha)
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
            if (began && !batch.IsDisposed)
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

        bool began = false;
        try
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
            began = true;
            for (int i = 0; i < Flowers.Count; i++)
            {
                Flower flower = Flowers[i];
                if (CanPresent(flower) && flower.CoreActive)
                    DrawCore(batch, texture, flower, layer);
            }
        }
        finally
        {
            if (began && !batch.IsDisposed)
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
        RainbladeFlowerTimeline.FlowerState state = flower.State;
        if (!state.Active)
            return;
        float alpha;
        if (layer == CoreLayer.Flash)
        {
            alpha = state.PopFlash * RainbladeFlowerTuning.CoreFlashAlphaScale;
            if (state.PopFlash <= RainbladeFlowerTuning.CoreFlashDrawThreshold)
                return;
        }
        else
        {
            alpha = state.DiamondAlpha;
            if (alpha <= RainbladeFlowerTuning.MinDrawAlpha)
                return;
        }
        float baseSize =
            PetalRadius(flower.Diameter) * 2f * RainbladeFlowerTuning.CoreDiameterRatio;
        Vector2 scale = new(
            baseSize * state.DiamondScaleX / RainbladeFlowerTuning.CoreTextureSize,
            baseSize * state.DiamondScaleY / RainbladeFlowerTuning.CoreTextureSize
        );
        // Straight-alpha additive layers use SrcAlpha, so keep vertex RGB at 1 to avoid squaring alpha.
        Color tint = layer == CoreLayer.Body ? Color.White * alpha : new Color(1f, 1f, 1f, alpha);
        // Diamond & vertical needle always stay screen-vertical (rotation = 0f).
        batch.Draw(
            texture,
            flower.Center - Main.screenPosition,
            null,
            tint,
            0f,
            new Vector2(RainbladeFlowerTuning.CoreTextureSize * 0.5f),
            scale,
            SpriteEffects.None,
            0f
        );
    }
}
