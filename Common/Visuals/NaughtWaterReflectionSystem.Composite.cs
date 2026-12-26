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
        if (!CanReflect || !_captured || _source is not { IsDisposed: false, IsContentLost: false })
            return;
        if (Main.screenWidth <= 0 || Main.screenHeight <= 0)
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
        if (
            !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device)
            || device.IsDisposed
            || Main.spriteBatch is not { IsDisposed: false } batch
        )
            return;
        var auxiliaryState = ChrysosGraphicsDeviceScope.CaptureTextureSlots(device);
        try
        {
            using var scope = WeepSpriteBatchScope.Begin(
                batch,
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                shader,
                Matrix.Identity
            );
            if (!scope.IsValid)
                return;

            BindWaterTextures();
            batch.Draw(
                _source,
                new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
                Color.White
            );
        }
        finally
        {
            if (!device.IsDisposed)
            {
                ChrysosRenderState.JanitorAfterPrimitives(device);
                auxiliaryState.Restore(device, 1, 2, 3);
            }
        }
    }

    internal static void BindWakeState(Effect shader) =>
        shader
            .Parameters["uWakeActive"]
            ?.SetValue(DomainWaterWakeSystem.ActiveWakeTarget is { IsDisposed: false } ? 1f : 0f);

    internal static void BindWaterTextures()
    {
        if (
            !ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device)
            || device.IsDisposed
        )
            return;
        Texture2D? fallback = TextureAssets.MagicPixel?.Value;
        if (fallback is not { IsDisposed: false })
            fallback = null;
        Texture2D? capillary = WeepRenderScope.TryGetLoaded(
            ChrysosShaderLoader.WaterCapillaryPack,
            out Texture2D? loadedCapillary
        )
            ? loadedCapillary
            : null;
        Texture2D? wake = DomainWaterWakeSystem.ActiveWakeTarget;
        device.Textures[NihilityDomainVisualTuning.CapillarySamplerSlot] = capillary ?? fallback;
        device.Textures[NihilityDomainVisualTuning.WakeSamplerSlot] = wake is { IsDisposed: false }
            ? wake
            : fallback;
        device.SamplerStates[NihilityDomainVisualTuning.CapillarySamplerSlot] =
            SamplerState.LinearWrap;
        device.SamplerStates[NihilityDomainVisualTuning.WakeSamplerSlot] = SamplerState.LinearClamp;
    }

    private static void BindWaterParameters(Effect shader)
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (size.X <= 0f || size.Y <= 0f)
            return;
        BindWakeState(shader);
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
