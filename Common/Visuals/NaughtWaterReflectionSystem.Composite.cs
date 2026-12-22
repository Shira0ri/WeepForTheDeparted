using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
    internal static void CompositeAfterTerrain()
    {
        if (!CanReflect || !_captured || _source == null || _source.IsDisposed)
            return;
        if (
            Vector2.DistanceSquared(Main.screenPosition, _captureScreenPosition)
            > NihilityDomainVisualTuning.CameraCutDistance
                * NihilityDomainVisualTuning.CameraCutDistance
        )
            return;
        Effect? shader = ShaderLoader.WaterReflectionShader;
        if (shader == null || shader.IsDisposed)
            return;

        BindWaterParameters(shader);
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            shader,
            Matrix.Identity
        );
        try
        {
            BindWaterTextures();
            batch.Draw(
                _source,
                new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
                Color.White
            );
        }
        finally
        {
            batch.End();
            ClearWaterTextures();
            ChrysosRenderState.JanitorAfterPrimitives(Main.instance.GraphicsDevice);
        }
    }

    internal static void BindWakeState(Effect shader) =>
        shader
            .Parameters["uWakeActive"]
            ?.SetValue(DomainWaterWakeSystem.ActiveWakeTarget is null ? 0f : 1f);

    internal static void BindWaterTextures()
    {
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        device.Textures[NihilityDomainVisualTuning.CapillarySamplerSlot] = ChrysosShaderLoader
            .WaterCapillaryPack
            ?.Value
            ?? TextureAssets.MagicPixel.Value;
        device.Textures[NihilityDomainVisualTuning.WakeSamplerSlot] =
            DomainWaterWakeSystem.ActiveWakeTarget ?? TextureAssets.MagicPixel.Value;
        device.SamplerStates[NihilityDomainVisualTuning.CapillarySamplerSlot] =
            SamplerState.LinearWrap;
        device.SamplerStates[NihilityDomainVisualTuning.WakeSamplerSlot] = SamplerState.LinearClamp;
    }

    internal static void ClearWaterTextures()
    {
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        device.Textures[NihilityDomainVisualTuning.CapillarySamplerSlot] = null;
        device.Textures[NihilityDomainVisualTuning.WakeSamplerSlot] = null;
        device.SamplerStates[NihilityDomainVisualTuning.CapillarySamplerSlot] =
            SamplerState.LinearClamp;
        device.SamplerStates[NihilityDomainVisualTuning.WakeSamplerSlot] = SamplerState.LinearClamp;
    }

    private static void BindWaterParameters(Effect shader)
    {
        BindWakeState(shader);
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        float surfaceY = NihilityDomainSystem.ProjectWaterlineUV(Main.screenPosition, size, matrix);
        float playerScreenX =
            Vector2.Transform(Main.LocalPlayer.Bottom - Main.screenPosition, matrix).X / size.X;
        shader.Parameters["uResolution"]?.SetValue(size);
        shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
        shader.Parameters["uSurfaceY"]?.SetValue(surfaceY);
        shader
            .Parameters["uOpacity"]
            ?.SetValue(
                NihilityDomainSystem.DomainIntensity * NihilityDomainVisualTuning.ReflectionOpacity
            );
        shader.Parameters["uFade"]?.SetValue(NihilityDomainVisualTuning.ReflectionFade);
        shader.Parameters["uWaterSurface"]?.SetValue(NihilityDomainVisualTuning.WaterSurface);
        shader.Parameters["uWaterUndulation"]?.SetValue(NihilityDomainVisualTuning.WaterUndulation);
        shader.Parameters["uWaterRipple"]?.SetValue(NihilityDomainVisualTuning.WaterRipple);
        shader.Parameters["uEdgeFade"]?.SetValue(NihilityDomainVisualTuning.EdgeFade);
        shader.Parameters["uLightCenter"]?.SetValue(new Vector2(playerScreenX, surfaceY));
        float light =
            Math.Abs(NihilityDomainSystem.NegativeFlash)
            + Math.Abs(NihilityDomainSystem.AnomalyPulse);
        if (Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var naught))
            light += naught.UltCameraVignetteIntensity + naught.OctoboltVignetteAlpha;
        shader
            .Parameters["uCinematicLight"]
            ?.SetValue(MathHelper.Clamp(light, 0f, 1f) * NihilityDomainVisualTuning.CinematicLight);

        BindDomainMasks(shader, size, matrix);
        UltWaterImpulse.BindToShader(shader, size, matrix);
    }

    private static void BindDomainMasks(Effect shader, Vector2 size, Matrix matrix)
    {
        bool revealActive =
            NihilityDomainSystem.DomainRevealActive
            || NihilityDomainSystem.DomainClosingActive
            || NihilityDomainSystem.IsPartialDomain;
        var (revealCenter, revealRadius) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.DomainRevealRadius,
            Main.screenPosition,
            size,
            matrix
        );
        shader.Parameters["uRippleActive"]?.SetValue(revealActive ? 1f : 0f);
        shader.Parameters["uRippleCenter"]?.SetValue(revealCenter);
        shader.Parameters["uRippleRadius"]?.SetValue(revealRadius);
        shader.Parameters["uPurpleResonance"]?.SetValue(0f);
        shader.Parameters["uResWaveActive"]?.SetValue(0f);
        bool audienceActive = Main.netMode == NetmodeID.MultiplayerClient;
        var (audienceCenter, audienceRadius) = NihilityDomainSystem.ProjectMask(
            NihilityDomainSystem.DomainRevealOrigin,
            NihilityDomainSystem.ActiveAudienceMaxRadius,
            Main.screenPosition,
            size,
            matrix
        );
        shader.Parameters["uAudienceActive"]?.SetValue(audienceActive ? 1f : 0f);
        shader.Parameters["uAudienceCenter"]?.SetValue(audienceCenter);
        shader.Parameters["uAudienceRadius"]?.SetValue(audienceRadius);
    }
}
