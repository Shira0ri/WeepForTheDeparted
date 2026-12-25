using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronUltOrbRenderer
{
    private static void DrawAllPetalLayers(
        SpriteBatch sb,
        Effect? shader,
        Vector2 center,
        float ringDrawDim,
        int stacks,
        int overflow,
        bool recastLocked,
        float time
    )
    {
        DrawBasePetalsAndCrimsonRing(sb, center, ringDrawDim, stacks, recastLocked);
        DrawPetalFlashPass(sb, shader, _petalMask?.Value, center, ringDrawDim);

        float ringEnergyWeight = MathF.Max(_readyBlend, _ultBlend);
        if (ringEnergyWeight <= 0.01f)
            return;

        DrawReadyEnergyShader(
            sb,
            shader,
            _ringFullMask?.Value,
            _coreNoise?.Value,
            center,
            ringDrawDim,
            ringEnergyWeight,
            overflow,
            time
        );
        DrawRingFullGlow(
            sb,
            _ringFullGlow?.Value,
            center,
            ringDrawDim,
            ringEnergyWeight,
            overflow,
            time
        );
    }

    private static void DrawBasePetalsAndCrimsonRing(
        SpriteBatch sb,
        Vector2 center,
        float ringDrawDim,
        int stacks,
        bool recastLocked
    )
    {
        sb.End();
        sb.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.UIScaleMatrix
        );

        float nonUltWeight = 1f - _ultBlend;
        Texture2D? petalEmpty = _petalEmpty?.Value;
        Texture2D? petalFilled = _petalFilled?.Value;
        if (nonUltWeight > 0.01f && petalEmpty is not null && petalFilled is not null)
        {
            float petalScale = ringDrawDim / MathF.Max(1f, petalFilled.Width);
            Vector2 origin = petalFilled.Size() * 0.5f;
            Color filledTint =
                recastLocked && stacks >= AcheronUltOrbTuning.PetalCount
                    ? AcheronUltOrbTuning.RecastLockedPetalTint * nonUltWeight
                    : Color.White * nonUltWeight;
            Color emptyTint = Color.White * nonUltWeight;

            for (int i = 0; i < AcheronUltOrbTuning.PetalCount; i++)
            {
                float rot = i * (MathHelper.TwoPi / AcheronUltOrbTuning.PetalCount);
                bool filled = i < stacks;
                sb.Draw(
                    filled ? petalFilled : petalEmpty,
                    center,
                    null,
                    filled ? filledTint : emptyTint,
                    rot,
                    origin,
                    petalScale,
                    SpriteEffects.None,
                    0f
                );
            }
        }

        if (_ultBlend > 0.01f && _ringFullBase?.Value is { } ringBase)
        {
            float ringScale = ringDrawDim / MathF.Max(1f, ringBase.Width);
            sb.Draw(
                ringBase,
                center,
                null,
                Color.White * _ultBlend,
                0f,
                ringBase.Size() * 0.5f,
                ringScale,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawPetalFlashPass(
        SpriteBatch sb,
        Effect? shader,
        Texture2D? petalMask,
        Vector2 center,
        float ringDrawDim
    )
    {
        if (petalMask is null || !HasActivePetalFlash())
            return;

        float scale = ringDrawDim / MathF.Max(1f, petalMask.Width);
        Vector2 origin = petalMask.Size() * 0.5f;

        if (shader is not null)
            DrawPetalFlashShader(sb, shader, petalMask, center, origin, scale);
        else
            DrawPetalFlashFallback(sb, petalMask, center, origin, scale);
    }

    private static bool HasActivePetalFlash()
    {
        for (int i = 0; i < AcheronUltOrbTuning.PetalCount; i++)
        {
            if (_slotFlashDelay[i] <= 0f && _slotFlashTimer[i] > 0.005f)
                return true;
        }

        return false;
    }

    private static void DrawPetalFlashShader(
        SpriteBatch sb,
        Effect shader,
        Texture2D petalMask,
        Vector2 center,
        Vector2 origin,
        float scale
    )
    {
        if (shader.Techniques["PetalFlash"] is { } flashTech)
            shader.CurrentTechnique = flashTech;

        shader.Parameters["uTintColor"]?.SetValue(AcheronUltOrbTuning.FlashVioletTint.ToVector3());
        shader.Parameters["uHotColor"]?.SetValue(AcheronUltOrbTuning.FlashWhiteHot.ToVector3());
        shader.Parameters["uIntensity"]?.SetValue(1.35f);

        for (int i = 0; i < AcheronUltOrbTuning.PetalCount; i++)
        {
            if (_slotFlashDelay[i] > 0f || _slotFlashTimer[i] <= 0.005f)
                continue;

            shader.Parameters["uProgress"]?.SetValue(1f - _slotFlashTimer[i]);
            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader,
                Main.UIScaleMatrix
            );
            float rot = i * (MathHelper.TwoPi / AcheronUltOrbTuning.PetalCount);
            sb.Draw(
                petalMask,
                center,
                null,
                Color.White,
                rot,
                origin,
                scale,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawPetalFlashFallback(
        SpriteBatch sb,
        Texture2D petalMask,
        Vector2 center,
        Vector2 origin,
        float scale
    )
    {
        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.Additive,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.UIScaleMatrix
        );
        for (int i = 0; i < AcheronUltOrbTuning.PetalCount; i++)
        {
            if (_slotFlashDelay[i] > 0f || _slotFlashTimer[i] <= 0.005f)
                continue;

            float rot = i * (MathHelper.TwoPi / AcheronUltOrbTuning.PetalCount);
            sb.Draw(
                petalMask,
                center,
                null,
                AcheronUltOrbTuning.FlashVioletTint * _slotFlashTimer[i],
                rot,
                origin,
                scale,
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawReadyEnergyShader(
        SpriteBatch sb,
        Effect? shader,
        Texture2D? ringMask,
        Texture2D? coreNoise,
        Vector2 center,
        float ringDrawDim,
        float ringEnergyWeight,
        int overflow,
        float time
    )
    {
        if (shader is null || ringMask is null || coreNoise is null)
            return;

        BindReadyEnergyParameters(shader, ringEnergyWeight, overflow, time);

        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            return;
        Texture? prevTex1 = gd.Textures[1];
        SamplerState? prevSampler1 = gd.SamplerStates[1];
        try
        {
            gd.Textures[1] = coreNoise;
            gd.SamplerStates[1] = SamplerState.LinearWrap;

            sb.End();
            sb.Begin(
                SpriteSortMode.Immediate,
                BlendState.Additive,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                shader,
                Main.UIScaleMatrix
            );

            float maskScale = ringDrawDim / MathF.Max(1f, ringMask.Width);
            sb.Draw(
                ringMask,
                center,
                null,
                Color.White,
                0f,
                ringMask.Size() * 0.5f,
                maskScale,
                SpriteEffects.None,
                0f
            );
        }
        finally
        {
            gd.Textures[1] = prevTex1;
            if (prevSampler1 is not null)
                gd.SamplerStates[1] = prevSampler1;
        }
    }

    private static void BindReadyEnergyParameters(
        Effect shader,
        float ringEnergyWeight,
        int overflow,
        float time
    )
    {
        float overflowBoost = 1f + (overflow * AcheronUltOrbTuning.OverflowGlowBoostPerStack);
        var energyTint = Color.Lerp(
            AcheronUltOrbTuning.ReadyVioletEnergy,
            AcheronUltOrbTuning.UltCrimsonEnergy,
            _ultBlend
        );
        var energyHot = Color.Lerp(
            AcheronUltOrbTuning.ReadyVioletHot,
            AcheronUltOrbTuning.UltCrimsonHot,
            _ultBlend
        );
        float baseIntensity = MathHelper.Lerp(
            AcheronUltOrbTuning.ReadyEnergyBaseIntensity,
            AcheronUltOrbTuning.UltEnergyBaseIntensity,
            _ultBlend
        );

        if (shader.Techniques["ReadyEnergy"] is { } readyTech)
            shader.CurrentTechnique = readyTech;

        shader.Parameters["uTime"]?.SetValue(time);
        shader.Parameters["uIntensity"]?.SetValue(baseIntensity * ringEnergyWeight * overflowBoost);
        shader.Parameters["uTintColor"]?.SetValue(energyTint.ToVector3());
        shader.Parameters["uHotColor"]?.SetValue(energyHot.ToVector3());
    }

    private static void DrawRingFullGlow(
        SpriteBatch sb,
        Texture2D? ringGlow,
        Vector2 center,
        float ringDrawDim,
        float ringEnergyWeight,
        int overflow,
        float time
    )
    {
        if (ringGlow is null)
            return;

        float overflowBoost = 1f + (overflow * AcheronUltOrbTuning.OverflowGlowBoostPerStack);
        var glowTint = Color.Lerp(
            AcheronUltOrbTuning.ReadyVioletGlowTint,
            AcheronUltOrbTuning.UltCrimsonGlowTint,
            _ultBlend
        );
        float breathBase = MathHelper.Lerp(
            AcheronUltOrbTuning.ReadyGlowBreathBase,
            AcheronUltOrbTuning.UltGlowBreathBase,
            _ultBlend
        );
        float breathAmp = MathHelper.Lerp(
            AcheronUltOrbTuning.ReadyGlowBreathAmp,
            AcheronUltOrbTuning.UltGlowBreathAmp,
            _ultBlend
        );
        float maxGlowAlpha = MathHelper.Lerp(
            AcheronUltOrbTuning.ReadyGlowMaxAlpha,
            AcheronUltOrbTuning.UltGlowMaxAlpha,
            _ultBlend
        );
        float breath =
            breathBase
            + (breathAmp * (0.5f + (0.5f * MathF.Sin(time * AcheronUltOrbTuning.GlowBreathSpeed))));
        float glowAlpha = MathF.Min(maxGlowAlpha, ringEnergyWeight * breath * overflowBoost);
        float glowScale = ringDrawDim / MathF.Max(1f, ringGlow.Width);

        sb.End();
        sb.Begin(
            SpriteSortMode.Immediate,
            BlendState.Additive,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Main.UIScaleMatrix
        );
        sb.Draw(
            ringGlow,
            center,
            null,
            glowTint * glowAlpha,
            0f,
            ringGlow.Size() * 0.5f,
            glowScale,
            SpriteEffects.None,
            0f
        );
    }
}
