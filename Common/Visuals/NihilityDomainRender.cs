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
    internal static void DrawBeforeTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (
            Main.dedServ
            || !NihilityDomainSystem.IsDomainActive
            || NihilityDomainSystem.DomainIntensity <= 0.005f
        )
            return;

        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;

        bool revealActive =
            NihilityDomainSystem.DomainRevealActive
            || NihilityDomainSystem.DomainClosingActive
            || NihilityDomainSystem.IsPartialDomain;
        var (revealUV, revealRadiusNorm) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.DomainRevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );

        float resIntensity = NihilityDomainSystem.ResonanceIntensity;
        bool resWaveActive = resIntensity > 0.005f && NihilityDomainSystem.ResonanceWaveActive;
        var (resUV, resRadiusNorm) = NihilityDomainSystem.ProjectResonanceMask(
            NihilityDomainSystem.ResonanceOrigin,
            NihilityDomainSystem.ResonanceWaveRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );

        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            NihilityDomainSystem.DomainIntensity,
            revealUV,
            revealRadiusNorm,
            revealActive,
            resIntensity,
            resUV,
            resRadiusNorm,
            resWaveActive
        );
    }

    internal static void DrawNPCsOverTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.dedServ || NihilityDomainSystem.WorldDarkenAmount <= 0.005f)
            return;

        var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;

        bool ultWaveActive =
            NihilityDomainSystem.IsPartialDomain
            || (NihilityDomainSystem.UltWaveActive && NihilityDomainSystem.UltWaveProgress < 0.98f)
            || NihilityDomainSystem.UltWaveClosingActive;
        var (ultUV, ultRadiusNorm) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.UltWaveOrigin,
            NihilityDomainSystem.UltWaveRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );

        DrawDomainVoidLayer(
            spriteBatch,
            screenSize,
            matrix,
            NihilityDomainSystem.WorldDarkenAmount,
            ultUV,
            ultRadiusNorm,
            ultWaveActive,
            0f,
            Vector2.Zero,
            0f,
            false
        );
    }

    private static void DrawDomainVoidLayer(
        SpriteBatch spriteBatch,
        Vector2 screenSize,
        Matrix matrix,
        float opacity,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        float purpleResonance,
        Vector2 resWaveCenter,
        float resWaveRadius,
        bool resWaveActive
    )
    {
        var audience = AudienceMask(Main.screenPosition, screenSize, matrix);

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
            rippleCenter,
            rippleRadius,
            rippleActive,
            audience,
            purpleResonance,
            resWaveCenter,
            resWaveRadius,
            resWaveActive
        );
        spriteBatch.End();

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
            purpleResonance,
            resWaveCenter,
            resWaveRadius,
            resWaveActive
        );
        spriteBatch.End();
    }

    private static (Vector2 Center, float Radius)? AudienceMask(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix matrix
    ) =>
        Main.netMode == NetmodeID.MultiplayerClient
            ? NihilityDomainSystem.ProjectMask(
                NihilityDomainSystem.DomainRevealOrigin,
                NihilityDomainSystem.ActiveAudienceMaxRadius,
                screenPosition,
                screenSize,
                matrix
            )
            : null;

    private static void DrawBlackHole(
        SpriteBatch sb,
        Vector2 screenSize,
        float opacity,
        Vector2 rippleCenter,
        float rippleRadius,
        bool rippleActive,
        (Vector2 Center, float Radius)? audience,
        float purpleResonance,
        Vector2 resWaveCenter,
        float resWaveRadius,
        bool resWaveActive
    )
    {
        Effect? shader = ShaderLoader.BlackHoleSkyShader;
        if (shader == null)
            return;

        Texture2D? noiseTex = ChrysosShaderLoader.NoiseSoft01?.Value;

        shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
        shader.Parameters["uResolution"]?.SetValue(screenSize);
        shader.Parameters["uCenter"]?.SetValue(NihilityDomainVisualTuning.BlackHoleCenter);
        shader.Parameters["uHorizonShape"]?.SetValue(NihilityDomainVisualTuning.HorizonShape);
        shader.Parameters["uRingGlow"]?.SetValue(NihilityDomainVisualTuning.RingGlow);
        shader.Parameters["uOuterRing"]?.SetValue(NihilityDomainVisualTuning.OuterRing);
        shader.Parameters["uRingDetail"]?.SetValue(NihilityDomainVisualTuning.RingDetail);
        shader.Parameters["uRingMotion"]?.SetValue(NihilityDomainVisualTuning.RingMotion);
        shader.Parameters["uWaterSurface"]?.SetValue(NihilityDomainVisualTuning.WaterSurface);
        shader.Parameters["uWaterUndulation"]?.SetValue(NihilityDomainVisualTuning.WaterUndulation);
        shader.Parameters["uWaterRipple"]?.SetValue(NihilityDomainVisualTuning.WaterRipple);
        shader.Parameters["uDiskShape"]?.SetValue(NihilityDomainVisualTuning.DiskShape);
        shader.Parameters["uDiskOrbit"]?.SetValue(NihilityDomainVisualTuning.DiskOrbit);
        shader.Parameters["uDiskPlasma"]?.SetValue(NihilityDomainVisualTuning.DiskPlasma);
        shader.Parameters["uDiskMaterial"]?.SetValue(NihilityDomainVisualTuning.DiskMaterial);
        shader.Parameters["uCrimson"]?.SetValue(NihilityDomainVisualTuning.Crimson);
        shader.Parameters["uAccentShare"]?.SetValue(NihilityDomainVisualTuning.AccentShare);
        shader.Parameters["uDiskRedShare"]?.SetValue(NihilityDomainVisualTuning.DiskRedShare);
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
        shader.Parameters["uPurpleResonance"]?.SetValue(purpleResonance);
        shader.Parameters["uResWaveCenter"]?.SetValue(resWaveCenter);
        shader.Parameters["uResWaveRadius"]?.SetValue(resWaveRadius);
        shader.Parameters["uResWaveActive"]?.SetValue(resWaveActive ? 1.0f : 0.0f);

        shader.CurrentTechnique.Passes[0].Apply();
        Texture2D canvas = noiseTex ?? TextureAssets.MagicPixel.Value;
        sb.Draw(canvas, new Rectangle(0, 0, (int)screenSize.X, (int)screenSize.Y), Color.White);
    }
}
