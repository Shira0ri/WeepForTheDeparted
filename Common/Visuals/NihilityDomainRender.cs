using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

/// <summary>
/// Client world render passes for the giant Black Hole domain background.
/// Driven by WeepWorldRenderHub in BeforeTiles and NPCsOverTiles.
/// </summary>
public static class NihilityDomainRender
{
    internal static void DrawBeforeTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice) =>
        DrawDomainRevealLayer(
            spriteBatch,
            foregroundWaterAlpha: 0f,
            drawSkyStars: true,
            drawReflectedStars: false
        );

    internal static void DrawForegroundWater(SpriteBatch spriteBatch)
    {
        if (NihilityDomainSystem.WorldDarkenAmount >= 0.995f)
            return;

        DrawDomainRevealLayer(
            spriteBatch,
            foregroundWaterAlpha: NihilityDomainVisualTuning.ForegroundWaterOpacity,
            drawSkyStars: false,
            drawReflectedStars: true
        );
    }

    private static void DrawDomainRevealLayer(
        SpriteBatch spriteBatch,
        float foregroundWaterAlpha,
        bool drawSkyStars,
        bool drawReflectedStars
    )
    {
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        if (
            Main.dedServ
            || (
                !held
                && (
                    !NihilityDomainSystem.IsDomainActive
                    || NihilityDomainSystem.DomainIntensity
                        <= NihilityDomainVisualTuning.VisibilityThreshold
                )
            )
        )
            return;

        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;

        bool revealActive = held
            ? ScreenBreakFinisherSystem.HeldPartialDomain
            : NihilityDomainSystem.DomainRevealActive
                || NihilityDomainSystem.DomainClosingActive
                || NihilityDomainSystem.IsPartialDomain;
        var (revealUV, revealRadiusNorm) = NihilityDomainSystem.ProjectMask(
            held
                ? ScreenBreakFinisherSystem.HeldDomainOrigin
                : NihilityDomainSystem.DomainRevealOrigin,
            held
                ? ScreenBreakFinisherSystem.HeldDomainRadius
                : NihilityDomainSystem.DomainRevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );

        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            held ? 1f : NihilityDomainSystem.DomainIntensity,
            revealUV,
            revealRadiusNorm,
            revealActive,
            foregroundWaterAlpha,
            drawSkyStars,
            drawReflectedStars
        );
    }

    internal static void DrawNPCsOverTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        if (Main.dedServ || (!held && NihilityDomainSystem.WorldDarkenAmount <= 0.005f))
            return;

        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;

        bool ultWaveActive = held
            ? ScreenBreakFinisherSystem.HeldPartialDomain
            : NihilityDomainSystem.IsPartialDomain
                || (
                    NihilityDomainSystem.UltWaveActive
                    && NihilityDomainSystem.UltWaveProgress < 0.98f
                )
                || NihilityDomainSystem.UltWaveClosingActive;
        var (ultUV, ultRadiusNorm) = NihilityDomainSystem.ProjectMask(
            held ? ScreenBreakFinisherSystem.HeldWaveOrigin : NihilityDomainSystem.UltWaveOrigin,
            held ? ScreenBreakFinisherSystem.HeldWaveRadius : NihilityDomainSystem.UltWaveRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );

        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            held ? 1f : NihilityDomainSystem.WorldDarkenAmount,
            ultUV,
            ultRadiusNorm,
            ultWaveActive,
            foregroundWaterAlpha: 0f,
            drawSkyStars: true,
            drawReflectedStars: true
        );
        NaughtWaterReflectionSystem.CompositeAfterTerrain();
    }

    private static void DrawDomainVoidLayer(
        SpriteBatch spriteBatch,
        Vector2 screenSize,
        Matrix matrix,
        float opacity,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        float foregroundWaterAlpha,
        bool drawSkyStars,
        bool drawReflectedStars
    )
    {
        var audience = AudienceMask(Main.screenPosition, screenSize, matrix);
        float horizonY = NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            screenSize,
            matrix
        );

        spriteBatch.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearWrap,
            DepthStencilState.None,
            RasterizerState.CullNone,
            ShaderLoader.BlackHoleSkyShader,
            Matrix.Identity
        );
        DrawBlackHole(
            spriteBatch,
            screenSize,
            opacity,
            horizonY,
            foregroundWaterAlpha,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience
        );
        spriteBatch.End();

        if (!drawSkyStars && !drawReflectedStars)
            return;

        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.Additive,
            SamplerState.PointClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        DomainStarSystem.Draw(
            spriteBatch,
            screenSize,
            opacity,
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience,
            horizonY,
            drawSkyStars,
            drawReflectedStars
        );
        spriteBatch.End();
    }

    private static (Vector2 Center, float Radius)? AudienceMask(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    )
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return null;
        bool held = ScreenBreakFinisherSystem.IsHoldingDomainFull();
        Vector2 origin = held
            ? ScreenBreakFinisherSystem.HeldDomainOrigin
            : NihilityDomainSystem.DomainRevealOrigin;
        float radius = held
            ? ScreenBreakFinisherSystem.HeldAudienceRadius
            : NihilityDomainSystem.ActiveAudienceMaxRadius;
        return NihilityDomainSystem.ProjectMask(origin, radius, screenPosition, screenSize, matrix);
    }

    private static void DrawBlackHole(
        SpriteBatch sb,
        Vector2 screenSize,
        float opacity,
        float horizonY,
        float foregroundWaterAlpha,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        (Vector2 Center, float Radius)? audience
    )
    {
        Effect? shader = ShaderLoader.BlackHoleSkyShader;
        if (shader == null)
            return;

        Texture2D? noiseTex = ChrysosShaderLoader.NoiseSoft01?.Value;

        shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
        shader.Parameters["uResolution"]?.SetValue(screenSize);
        shader
            .Parameters["uCenter"]
            ?.SetValue(new Vector2(NihilityDomainVisualTuning.BlackHoleCenter.X, horizonY));
        shader.Parameters["uHorizonY"]?.SetValue(horizonY);
        shader.Parameters["uHorizonShape"]?.SetValue(NihilityDomainVisualTuning.HorizonShape);
        shader.Parameters["uWaterSurface"]?.SetValue(NihilityDomainVisualTuning.WaterSurface);
        shader.Parameters["uWaterUndulation"]?.SetValue(NihilityDomainVisualTuning.WaterUndulation);
        shader.Parameters["uWaterRipple"]?.SetValue(NihilityDomainVisualTuning.WaterRipple);
        shader.Parameters["uForegroundWaterAlpha"]?.SetValue(foregroundWaterAlpha);
        shader.Parameters["uDiskShape"]?.SetValue(NihilityDomainVisualTuning.DiskShape);
        shader.Parameters["uCrimson"]?.SetValue(NihilityDomainVisualTuning.Crimson);
        shader.Parameters["uAccentShare"]?.SetValue(NihilityDomainVisualTuning.AccentShare);
        shader.Parameters["uDiskOcclusion"]?.SetValue(NihilityDomainVisualTuning.DiskOcclusion);
        shader.Parameters["uOpacity"]?.SetValue(opacity);
        shader
            .Parameters["uFallbackGrade"]
            ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
        shader.Parameters["uAudienceActive"]?.SetValue(audience.HasValue ? 1f : 0f);
        shader.Parameters["uAudienceCenter"]?.SetValue(audience?.Center ?? Vector2.Zero);
        shader.Parameters["uAudienceRadius"]?.SetValue(audience?.Radius ?? 0f);
        shader.Parameters["uRippleCenter"]?.SetValue(rippleCenter);
        shader.Parameters["uRippleRadius"]?.SetValue(rippleRadius);
        shader.Parameters["uRippleActive"]?.SetValue(rippleActive ? 1.0f : 0.0f);
        shader.Parameters["uPurpleResonance"]?.SetValue(0f);
        shader.Parameters["uResWaveActive"]?.SetValue(0f);

        shader.CurrentTechnique.Passes[0].Apply();
        Texture2D canvas = noiseTex ?? TextureAssets.MagicPixel.Value;
        sb.Draw(canvas, new Rectangle(0, 0, (int)screenSize.X, (int)screenSize.Y), Color.White);
    }
}
