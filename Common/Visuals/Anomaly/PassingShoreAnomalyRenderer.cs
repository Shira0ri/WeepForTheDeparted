using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class PassingShoreAnomalyRenderer
{
    internal enum RenderQuality : byte
    {
        Full = 0,
        Reduced = 1,
        Minimal = 2,
    }

    internal static bool HasWork() =>
        !Main.dedServ && !Main.gameMenu && PassingShorePresentation.Current.IsVisible;

    internal static RenderQuality ResolveRenderQuality(
        DomainVfxQuality domainQuality,
        bool hasShader
    )
    {
        if (!hasShader)
            return RenderQuality.Minimal;

        return domainQuality == DomainVfxQuality.Full ? RenderQuality.Full : RenderQuality.Reduced;
    }

    internal static float ResolveSunTintScale(RenderQuality quality) =>
        quality switch
        {
            RenderQuality.Full => 1f,
            RenderQuality.Reduced => PassingShoreAnomalyTuning.ReducedSunScale,
            _ => 0f,
        };

    internal static void Reset()
    {
        PassingShoreAnomalyOverlays.Reset();
        PassingShorePresentation.Clear();
    }

    internal static void Unload()
    {
        PassingShoreAnomalyOverlays.Unload();
        PassingShorePresentation.Clear();
    }

    internal static void DrawMapMarker(SpriteBatch spriteBatch, Vector2 screenPos, bool hovered) =>
        PassingShoreAnomalyOverlays.DrawMapMarker(spriteBatch, screenPos, hovered);

    internal static void Draw(SpriteBatch spriteBatch, GraphicsDevice device)
    {
        if (
            Main.dedServ
            || Main.gameMenu
            || spriteBatch is not { IsDisposed: false }
            || device is not { IsDisposed: false }
        )
            return;

        PassingShorePresentation.VisualSnapshot snapshot = PassingShorePresentation.Current;
        if (!snapshot.IsVisible)
            return;

        Vector2 screenCenter = snapshot.WorldAnchor - Main.screenPosition;
        float cullMargin = PassingShoreAnomalyTuning.RainAreaHalfWidthPx + 240f;
        if (
            screenCenter.X < -cullMargin
            || screenCenter.X > Main.screenWidth + cullMargin
            || screenCenter.Y < -cullMargin
            || screenCenter.Y > Main.screenHeight + cullMargin
        )
            return;

        Effect? shader = ShaderLoader.PassingShoreAnomalyShader;
        DomainVfxQuality domainQuality = WeepClientConfig.Instance?.DomainVfxQuality
            ?? DomainVfxQuality.Full;
        RenderQuality quality = ResolveRenderQuality(
            domainQuality,
            shader is { IsDisposed: false }
        );
        bool reducedFlash =
            ChrysosJuice.ReducedFlash
            || (WeepClientConfig.Instance?.SoftenScreenBreakFlashes ?? false);

        if (quality != RenderQuality.Minimal && snapshot.DissolveProgress < 0.96f)
            PassingShoreAnomalyOverlays.DrawLocalRainNeedles(
                spriteBatch,
                screenCenter,
                in snapshot,
                quality == RenderQuality.Full
                    ? PassingShoreAnomalyTuning.FullRainCount
                    : PassingShoreAnomalyTuning.ReducedRainCount
            );

        if (quality != RenderQuality.Minimal && shader is { IsDisposed: false } activeShader)
            DrawSingularityShader(
                spriteBatch,
                activeShader,
                screenCenter,
                in snapshot,
                reducedFlash
            );
        else
            DrawMinimalSingularity(spriteBatch, screenCenter, in snapshot);

        if (snapshot.ItemEmergeProgress > 0.01f)
            PassingShoreAnomalyOverlays.DrawEmergingRewards(
                spriteBatch,
                screenCenter,
                in snapshot,
                reducedFlash
            );

        if (snapshot.DispersionProgress is > 0.001f and < 0.999f)
            PassingShoreAnomalyOverlays.DrawDispersionShards(
                spriteBatch,
                screenCenter,
                in snapshot,
                reducedFlash
            );

        if (snapshot.ShowPrompt)
            PassingShoreAnomalyOverlays.DrawInteractPrompt(spriteBatch, screenCenter, in snapshot);
    }

    private static void DrawSingularityShader(
        SpriteBatch spriteBatch,
        Effect shader,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot,
        bool reducedFlash
    )
    {
        Texture2D? noise = ChrysosShaders.NoiseSoft01
            is { IsLoaded: true, Value: { IsDisposed: false } soft }
            ? soft
            : TextureAssets.MagicPixel?.Value;
        if (noise is not { IsDisposed: false })
            return;

        float halfSize = PassingShoreAnomalyTuning.AnomalyQuadHalfSizePx * snapshot.SwellScale;
        if (!float.IsFinite(halfSize) || halfSize <= 2f)
            return;

        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uOpen"]?.SetValue(Math.Clamp(snapshot.OpenEnvelope, 0f, 1f));
        shader.Parameters["uDissolve"]?.SetValue(Math.Clamp(snapshot.DissolveProgress, 0f, 1f));
        shader.Parameters["uPull"]?.SetValue(Math.Clamp(snapshot.PullIntensity, 0f, 1f));
        shader.Parameters["uFlare"]?.SetValue(Math.Clamp(snapshot.FlareIntensity, 0f, 1f));
        shader.Parameters["uReducedFlash"]?.SetValue(reducedFlash ? 1f : 0f);
        shader.Parameters["uCrimson"]?.SetValue(PassingShoreAnomalyTuning.ShaderCrimson);
        shader.Parameters["uViolet"]?.SetValue(PassingShoreAnomalyTuning.ShaderViolet);

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearWrap,
            shader,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        Rectangle destination = new(
            (int)MathF.Round(screenCenter.X - halfSize),
            (int)MathF.Round(screenCenter.Y - halfSize),
            (int)MathF.Round(halfSize * 2f),
            (int)MathF.Round(halfSize * 2f)
        );
        spriteBatch.Draw(noise, destination, Color.White);
    }

    private static void DrawMinimalSingularity(
        SpriteBatch spriteBatch,
        Vector2 screenCenter,
        in PassingShorePresentation.VisualSnapshot snapshot
    )
    {
        if (TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel)
            return;

        float alpha = Math.Clamp(snapshot.OpenEnvelope * (1f - snapshot.DissolveProgress), 0f, 1f);
        if (alpha <= 0.01f)
            return;

        float radius = 28f * snapshot.SwellScale * (1f - snapshot.DissolveProgress * 0.75f);
        Vector2 diskHalf = new Vector2(0.99f, -0.14f) * (radius * 2.5f);

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (!scope.IsValid)
            return;

        Weep2DPrimitives.DrawGlowLine(
            spriteBatch,
            screenCenter - diskHalf,
            screenCenter + diskHalf,
            new Color(235, 224, 248) * (0.85f * alpha),
            new Color(148, 72, 210) * (0.45f * alpha),
            2f,
            8f
        );
        spriteBatch.Draw(
            pixel,
            screenCenter,
            new Rectangle(0, 0, 1, 1),
            new Color(6, 4, 12) * (0.95f * alpha),
            0f,
            new Vector2(0.5f),
            new Vector2(radius * 1.6f),
            SpriteEffects.None,
            0f
        );
        Weep2DPrimitives.DrawCircle(
            spriteBatch,
            screenCenter,
            radius,
            new Color(240, 232, 255) * (0.92f * alpha),
            2f,
            32
        );
    }
}
