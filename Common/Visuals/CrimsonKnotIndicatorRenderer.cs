using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class CrimsonKnotIndicatorRenderer
{
    internal static void DrawIndicators(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        if (snapshot.HasWitheredRiver)
            DrawWitheredRiverIndicator(spriteBatch, screenPos, in snapshot);
        if (snapshot.MarionetteTetherCount > 0)
            DrawMarionetteBindIndicator(spriteBatch, screenPos, in snapshot);
        if (snapshot.HasCrucible)
            DrawCrucibleBrandIndicator(spriteBatch, screenPos, in snapshot);
    }

    private static void DrawMarionetteBindIndicator(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        int stacks = Math.Clamp(snapshot.MarionetteTetherCount, 1, WeepBalance.MaxMarionetteClones);
        float stackProgress = (stacks - 1f) / 3f;
        Vector2 center = snapshot.Center - screenPos;
        float radius = MathHelper.Clamp(
            Math.Max(snapshot.Width, snapshot.Height) * 0.42f,
            16f,
            34f
        );

        Color ringColor =
            Color.Lerp(new Color(220, 24, 54), new Color(255, 130, 160), stackProgress)
            * (0.45f + 0.35f * stackProgress);
        Weep2DPrimitives.DrawCircle(
            spriteBatch,
            center,
            radius,
            ringColor,
            1.3f + 0.4f * stackProgress,
            20
        );

        float baseRot = Main.GlobalTimeWrappedHourly * (1.2f + 0.6f * stackProgress);
        Color pipGlow = new Color(238, 26, 56) * (0.55f + 0.35f * stackProgress);
        Color pipCore = new Color(255, 205, 220) * (0.75f + 0.25f * stackProgress);

        for (int i = 0; i < stacks; i++)
        {
            float ang = baseRot + MathHelper.TwoPi * i / stacks;
            Vector2 nodePos = center + ang.ToRotationVector2() * radius;
            Weep2DPrimitives.DrawFilledCircle(
                spriteBatch,
                nodePos,
                3.6f + stackProgress * 1.4f,
                pipGlow,
                8
            );
            Weep2DPrimitives.DrawFilledCircle(spriteBatch, nodePos, 1.8f, pipCore, 6);
        }
    }

    private static void DrawCrucibleBrandIndicator(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        int overlap = Math.Clamp(snapshot.CrucibleOverlapCount, 0, WeepBalance.MaxCrucibleClones);
        float chargeRatio = MathHelper.Clamp(snapshot.CrucibleDisplayedChargeRatio, 0f, 1f);
        bool isHeating = overlap > 0;
        float pulse =
            0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (isHeating ? 7.5f : 3.2f));
        Vector2 center = snapshot.Center - screenPos;
        float radius = MathHelper.Clamp(
            Math.Max(snapshot.Width, snapshot.Height) * 0.48f,
            20f,
            44f
        );
        Color hotCrimson = WeepPalette.AcheronScarlet;
        var ringColor = Color.Lerp(
            WeepPalette.NihilityViolet,
            hotCrimson,
            Math.Max(chargeRatio, isHeating ? 0.25f + 0.2f * overlap : 0f)
        );
        float visibility = isHeating ? (0.62f + 0.24f * pulse) : (0.40f + 0.14f * pulse);

        Weep2DPrimitives.DrawCircle(
            spriteBatch,
            center,
            radius,
            ringColor * (visibility * 0.45f),
            3.6f,
            28
        );
        Weep2DPrimitives.DrawCircle(spriteBatch, center, radius, ringColor * visibility, 1.4f, 28);

        if (chargeRatio > 0.02f)
            DrawCrucibleChargeArc(spriteBatch, center, radius, chargeRatio, pulse, hotCrimson);

        DrawCrucibleBrandMarkers(
            spriteBatch,
            center,
            radius,
            overlap,
            isHeating,
            ringColor,
            hotCrimson,
            visibility
        );
    }

    private static void DrawCrucibleChargeArc(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        float chargeRatio,
        float pulse,
        Color hotCrimson
    )
    {
        const int totalSegs = 24;
        int filledSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * chargeRatio));
        float startAngle = -MathHelper.PiOver2;
        float step = MathHelper.TwoPi / totalSegs;
        Color chargeCore =
            Color.Lerp(new Color(225, 110, 255), WeepPalette.HotWhite, chargeRatio * 0.65f)
            * (0.72f + 0.25f * pulse);
        Color chargeGlow = hotCrimson * (0.35f + 0.35f * chargeRatio);

        Vector2 prev = center + startAngle.ToRotationVector2() * (radius + 4f);
        for (int s = 1; s <= filledSegs; s++)
        {
            float a = startAngle + s * step;
            Vector2 curr = center + a.ToRotationVector2() * (radius + 4f);
            Weep2DPrimitives.DrawGlowLine(
                spriteBatch,
                prev,
                curr,
                chargeCore,
                chargeGlow,
                1.8f,
                4.2f
            );
            prev = curr;
        }
    }

    private static void DrawCrucibleBrandMarkers(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        int overlap,
        bool isHeating,
        Color ringColor,
        Color hotCrimson,
        float visibility
    )
    {
        float rot = Main.GlobalTimeWrappedHourly * (isHeating ? 2.1f : 0.7f);
        if (overlap > 0)
        {
            Color pipGlow = hotCrimson * 0.78f;
            Color pipCore = WeepPalette.HotWhite * 0.92f;
            for (int i = 0; i < overlap; i++)
            {
                float ang = rot + MathHelper.TwoPi * i / overlap;
                Vector2 pipPos = center + ang.ToRotationVector2() * (radius + 4f);
                Weep2DPrimitives.DrawFilledCircle(spriteBatch, pipPos, 4.0f, pipGlow, 8);
                Weep2DPrimitives.DrawFilledCircle(spriteBatch, pipPos, 2.0f, pipCore, 6);
            }
            return;
        }

        for (int i = 0; i < 4; i++)
        {
            float ang = rot + MathHelper.PiOver2 * i;
            Vector2 dir = ang.ToRotationVector2();
            Weep2DPrimitives.DrawLine(
                spriteBatch,
                center + dir * (radius - 3f),
                center + dir * (radius + 3f),
                ringColor * visibility,
                1.6f
            );
        }
    }

    internal const float WitheredRiverFlashThreshold = 0.02f;

    internal static float ComputeWitheredRiverFlashAlpha(float flash)
    {
        float clamped = MathHelper.Clamp(flash, 0f, 1f);
        return clamped <= WitheredRiverFlashThreshold ? 0f : clamped;
    }

    private static void DrawWitheredRiverIndicator(
        SpriteBatch spriteBatch,
        Vector2 screenPos,
        in CrimsonKnotVisualSnapshot snapshot
    )
    {
        float flash = ComputeWitheredRiverFlashAlpha(snapshot.WitheredRiverFlash);
        if (flash <= 0f)
            return;

        float seed = (snapshot.WhoAmI * 0.618f) % 1f;
        Vector2 center = snapshot.Center - screenPos;
        float radius = MathHelper.Clamp(
            Math.Max(snapshot.Width, snapshot.Height) * 0.56f,
            24f,
            62f
        );

        if (TryDrawWitheredSealShader(spriteBatch, center, radius, flash, flash, seed))
            return;

        DrawWitheredSealFallback(spriteBatch, center, radius, flash, seed);
    }

    private static bool TryDrawWitheredSealShader(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        float fade,
        float flash,
        float seed
    )
    {
        Effect? witherShader = ShaderLoader.WitheredRiverShader;
        if (
            witherShader is not { IsDisposed: false }
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
            || witherShader.Techniques["TechWitherSeal"] is not { } sealTech
        )
            return false;

        using var techniqueScope = new ChrysosEffectTechniqueScope(witherShader);
        witherShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        witherShader.Parameters["uFade"]?.SetValue(fade);
        witherShader.Parameters["uFlash"]?.SetValue(flash);
        witherShader.Parameters["uSeed"]?.SetValue(seed);

        float quadSize = radius * 2.55f;
        var pixelScale = new Vector2(quadSize / pixel.Width, quadSize / pixel.Height);
        Vector2 origin = pixel.Size() * 0.5f;

        witherShader.CurrentTechnique = sealTech;
        using (
            var baseScope = WeepSpriteBatchScope.Begin(
                spriteBatch,
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                witherShader
            )
        )
        {
            if (!baseScope.IsValid)
                return false;
            spriteBatch.Draw(
                pixel,
                center,
                null,
                Color.White,
                0f,
                origin,
                pixelScale,
                SpriteEffects.None,
                0f
            );
        }

        if (witherShader.Techniques["TechWitherSealEmissive"] is { } emissiveTech)
        {
            witherShader.CurrentTechnique = emissiveTech;
            using var glowScope = WeepSpriteBatchScope.Begin(
                spriteBatch,
                SpriteSortMode.Immediate,
                ChrysosRenderState.PremultipliedAdditive,
                SamplerState.LinearClamp,
                witherShader
            );
            if (glowScope.IsValid)
                spriteBatch.Draw(
                    pixel,
                    center,
                    null,
                    Color.White,
                    0f,
                    origin,
                    pixelScale,
                    SpriteEffects.None,
                    0f
                );
        }

        return true;
    }

    private static void DrawWitheredSealFallback(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        float fade,
        float seed
    )
    {
        float rot = Main.GlobalTimeWrappedHourly * 0.85f + seed * MathHelper.TwoPi;
        Color red = new Color(215, 32, 60) * (0.68f * fade);
        Color ash = new Color(210, 192, 198) * (0.55f * fade);
        for (int arc = 0; arc < 3; arc++)
        {
            float start = rot + MathHelper.TwoPi * arc / 3f;
            const int segs = 6;
            Vector2 prev = center + start.ToRotationVector2() * radius;
            for (int s = 1; s <= segs; s++)
            {
                float ang = start + 1.05f * (s / (float)segs);
                Vector2 curr = center + ang.ToRotationVector2() * radius;
                Weep2DPrimitives.DrawGlowLine(spriteBatch, prev, curr, ash, red, 1.4f, 3.6f);
                prev = curr;
            }
        }
    }
}
