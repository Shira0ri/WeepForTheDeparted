using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Common.UI;

internal static partial class AcheronUltOrbRenderer
{
    private static void DrawAllPetalLayers(
        SpriteBatch sb,
        ref bool batchOpen,
        Effect? shader,
        Vector2 center,
        float ringDrawDim,
        int stacks,
        int overflow,
        bool recastLocked,
        float time
    )
    {
        DrawBasePetalsAndCrimsonRing(sb, ref batchOpen, center, ringDrawDim, stacks, recastLocked);
        DrawPetalFlashPass(sb, ref batchOpen, shader, TryGetTex(_petalMask), center, ringDrawDim);

        float ringEnergyWeight = MathF.Max(_readyBlend, _ultBlend);
        if (ringEnergyWeight <= 0.01f)
            return;

        DrawReadyEnergyShader(
            sb,
            ref batchOpen,
            shader,
            TryGetTex(_ringFullMask),
            TryGetTex(_coreNoise),
            center,
            ringDrawDim,
            ringEnergyWeight,
            overflow,
            time
        );
        DrawRingFullGlow(
            sb,
            ref batchOpen,
            TryGetTex(_ringFullGlow),
            center,
            ringDrawDim,
            ringEnergyWeight,
            overflow,
            time
        );
    }

    private static void DrawBasePetalsAndCrimsonRing(
        SpriteBatch sb,
        ref bool batchOpen,
        Vector2 center,
        float ringDrawDim,
        int stacks,
        bool recastLocked
    )
    {
        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null
        );

        float nonUltWeight = 1f - _ultBlend;
        Texture2D? petalEmpty = TryGetTex(_petalEmpty);
        Texture2D? petalFilled = TryGetTex(_petalFilled);
        if (nonUltWeight > 0.01f && petalEmpty is not null && petalFilled is not null)
        {
            float emptyScale = ringDrawDim / MathF.Max(1f, petalEmpty.Width);
            Vector2 emptyOrigin = petalEmpty.Size() * 0.5f;
            float filledScale = ringDrawDim / MathF.Max(1f, petalFilled.Width);
            Vector2 filledOrigin = petalFilled.Size() * 0.5f;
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
                    filled ? filledOrigin : emptyOrigin,
                    filled ? filledScale : emptyScale,
                    SpriteEffects.None,
                    0f
                );
            }
        }

        if (_ultBlend > 0.01f && TryGetTex(_ringFullBase) is { } ringBase)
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
        ref bool batchOpen,
        Effect? shader,
        Texture2D? petalMask,
        Vector2 center,
        float ringDrawDim
    )
    {
        if (petalMask is not { IsDisposed: false } || !HasActivePetalFlash())
            return;

        float scale = ringDrawDim / MathF.Max(1f, petalMask.Width);
        Vector2 origin = petalMask.Size() * 0.5f;

        if (shader is { IsDisposed: false })
            DrawPetalFlashShader(sb, ref batchOpen, shader, petalMask, center, origin, scale);
        else
            DrawPetalFlashFallback(sb, ref batchOpen, petalMask, center, origin, scale);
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
        ref bool batchOpen,
        Effect shader,
        Texture2D petalMask,
        Vector2 center,
        Vector2 origin,
        float scale
    )
    {
        using var techScope = new ChrysosEffectTechniqueScope(shader);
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
            SwitchUiBatch(
                sb,
                ref batchOpen,
                SpriteSortMode.Immediate,
                WeepBlendStates.PremultipliedAdditive,
                SamplerState.LinearClamp,
                shader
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
        ref bool batchOpen,
        Texture2D petalMask,
        Vector2 center,
        Vector2 origin,
        float scale
    )
    {
        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Immediate,
            WeepBlendStates.PremultipliedAdditive,
            SamplerState.LinearClamp,
            null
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
        ref bool batchOpen,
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
        if (
            shader is not { IsDisposed: false }
            || ringMask is not { IsDisposed: false }
            || coreNoise is not { IsDisposed: false }
        )
            return;

        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd) || gd.IsDisposed)
            return;

        using var techScope = new ChrysosEffectTechniqueScope(shader);
        BindReadyEnergyParameters(shader, ringEnergyWeight, overflow, time);

        Texture? prevTex1 = gd.Textures[1];
        SamplerState? prevSampler1 = gd.SamplerStates[1];
        try
        {
            gd.Textures[1] = coreNoise;
            gd.SamplerStates[1] = SamplerState.LinearWrap;

            SwitchUiBatch(
                sb,
                ref batchOpen,
                SpriteSortMode.Immediate,
                WeepBlendStates.PremultipliedAdditive,
                SamplerState.LinearClamp,
                shader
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
            if (!gd.IsDisposed)
            {
                gd.Textures[1] = prevTex1;
                if (prevSampler1 is not null)
                    gd.SamplerStates[1] = prevSampler1;
            }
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
        ref bool batchOpen,
        Texture2D? ringGlow,
        Vector2 center,
        float ringDrawDim,
        float ringEnergyWeight,
        int overflow,
        float time
    )
    {
        if (ringGlow is not { IsDisposed: false })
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

        SwitchUiBatch(
            sb,
            ref batchOpen,
            SpriteSortMode.Immediate,
            WeepBlendStates.PremultipliedAdditive,
            SamplerState.LinearClamp,
            null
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
