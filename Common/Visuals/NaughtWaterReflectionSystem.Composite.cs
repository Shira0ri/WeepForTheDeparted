using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
    private static void CompositeAfterTerrain()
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
            batch.Draw(
                _source,
                new Rectangle(0, 0, Main.screenWidth, Main.screenHeight),
                Color.White
            );
        }
        finally
        {
            batch.End();
            ChrysosRenderState.JanitorAfterPrimitives(Main.instance.GraphicsDevice);
        }
    }

    private static void BindWaterParameters(Effect shader)
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        Vector2 surfacePosition =
            Vector2.Transform(
                new Vector2(Main.LocalPlayer.Bottom.X, Surface.Height) - Main.screenPosition,
                matrix
            ) / size;
        shader.Parameters["uResolution"]?.SetValue(size);
        shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        shader.Parameters["uSurfaceY"]?.SetValue(surfacePosition.Y);
        shader
            .Parameters["uOpacity"]
            ?.SetValue(
                NihilityDomainSystem.DomainIntensity * NihilityDomainVisualTuning.ReflectionOpacity
            );
        shader.Parameters["uFade"]?.SetValue(NihilityDomainVisualTuning.ReflectionFade);
        shader.Parameters["uRipple"]?.SetValue(NihilityDomainVisualTuning.ReflectionRipple);
        shader.Parameters["uFrequency"]?.SetValue(NihilityDomainVisualTuning.ReflectionFrequency);
        shader.Parameters["uSpeed"]?.SetValue(NihilityDomainVisualTuning.ReflectionSpeed);
        shader.Parameters["uEdgeFade"]?.SetValue(NihilityDomainVisualTuning.EdgeFade);
        shader.Parameters["uLightCenter"]?.SetValue(surfacePosition);
        float light =
            Math.Abs(NihilityDomainSystem.NegativeFlash)
            + Math.Abs(NihilityDomainSystem.AnomalyPulse);
        if (Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var naught))
            light += naught.UltCameraVignetteIntensity + naught.OctoboltVignetteAlpha;
        shader
            .Parameters["uCinematicLight"]
            ?.SetValue(MathHelper.Clamp(light, 0f, 1f) * NihilityDomainVisualTuning.CinematicLight);

        BindDomainMasks(shader, size, matrix);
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
        var (resCenter, resRadius) = NihilityDomainSystem.ProjectResonanceMask(
            NihilityDomainSystem.ResonanceOrigin,
            NihilityDomainSystem.ResonanceWaveRadius,
            Main.screenPosition,
            size,
            matrix
        );
        shader.Parameters["uPurpleResonance"]?.SetValue(NihilityDomainSystem.ResonanceIntensity);
        shader
            .Parameters["uResWaveActive"]
            ?.SetValue(NihilityDomainSystem.ResonanceWaveActive ? 1f : 0f);
        shader.Parameters["uResWaveCenter"]?.SetValue(resCenter);
        shader.Parameters["uResWaveRadius"]?.SetValue(resRadius);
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
