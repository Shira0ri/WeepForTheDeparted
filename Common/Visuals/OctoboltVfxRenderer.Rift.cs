using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static partial class OctoboltVfxRenderer
{
    internal static Vector2 ComputeRiftParallax(Vector2 worldCenter, float halfSize)
    {
        Vector2 camCenter =
            Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        float invHalf = 1f / MathF.Max(halfSize, 1f);
        Vector2 camDelta = (camCenter - worldCenter) * invHalf;
        float maxX = WeepOctoboltTuning.RiftParallaxMaxShiftX;
        float maxY = WeepOctoboltTuning.RiftParallaxMaxShiftY;
        float scaleX = WeepOctoboltTuning.RiftParallaxFactor / MathF.Max(maxX, 0.01f);
        float scaleY = WeepOctoboltTuning.RiftParallaxFactor / MathF.Max(maxY, 0.01f);
        return new Vector2(
            maxX * MathF.Tanh(camDelta.X * scaleX),
            maxY * MathF.Tanh(camDelta.Y * scaleY)
        );
    }

    private static Texture2D? GetRiftNoiseTexture() =>
        ChrysosShaderLoader.NoiseSoft01?.Value ?? ChrysosShaderLoader.RiftNoise?.Value;

    internal partial struct PassScope
    {
        public void DrawImpactShatter(
            Vector2 worldCenter,
            float halfSize,
            float tilt,
            float progress,
            float opacity,
            float seed
        )
        {
            Effect? fx = ShaderLoader.OctoboltRiftShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (!IsValid || device == null || fx == null || noise == null || opacity <= 0.01f)
                return;

            device.BlendState = BlendState.AlphaBlend;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            SetRiftCommon(
                fx,
                noise,
                ViewProjection,
                progress,
                opacity,
                seed,
                tilt,
                Vector4.Zero,
                Vector2.Zero
            );
            fx.CurrentTechnique = fx.Techniques["ImpactShatterTech"];
            DrawCenteredQuad(device, fx, worldCenter, halfSize);
        }

        public void DrawMiniDomainPortal(
            Vector2 worldCenter,
            float halfSize,
            float tilt,
            Vector4 phase,
            Vector2 parallax,
            float opacity,
            float seed
        )
        {
            Effect? fx = ShaderLoader.OctoboltRiftShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (!IsValid || device == null || fx == null || noise == null || opacity <= 0.01f)
                return;

            device.BlendState = opacity >= 0.99f ? BlendState.Opaque : BlendState.AlphaBlend;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase, parallax);
            fx.CurrentTechnique = fx.Techniques["MiniDomainPortalTech"];
            DrawCenteredQuad(device, fx, worldCenter, halfSize);
        }

        public void DrawPortalShards(
            VertexPositionColorTexture[] vertices,
            int triangleCount,
            float tilt,
            Vector4 phase,
            Vector2 parallax,
            float opacity,
            float seed,
            float shardPass
        )
        {
            Effect? fx = ShaderLoader.OctoboltRiftShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (
                !IsValid
                || device == null
                || fx == null
                || noise == null
                || opacity <= 0.01f
                || triangleCount <= 0
            )
                return;

            bool useOpaque =
                shardPass < 0.5f && opacity >= 0.99f && phase.W <= 0.01f && phase.Y < 0.45f;
            device.BlendState = useOpaque ? BlendState.Opaque : BlendState.AlphaBlend;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase, parallax);
            fx.CurrentTechnique = fx.Techniques[
                shardPass < 0.5f ? "PortalShardSkyTech" : "PortalShardCrystalTech"
            ];
            foreach (EffectPass pass in fx.CurrentTechnique.Passes)
            {
                pass.Apply();
                device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, triangleCount);
            }
        }

        public void DrawCrossRiftOverlay(
            Vector2 worldCenter,
            float halfSize,
            float tilt,
            Vector4 phase,
            float opacity,
            float seed
        )
        {
            Effect? fx = ShaderLoader.OctoboltRiftShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (!IsValid || device == null || fx == null || noise == null || opacity <= 0.01f)
                return;

            device.BlendState = BlendState.AlphaBlend;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase, Vector2.Zero);
            fx.CurrentTechnique = fx.Techniques["CrossRiftOverlayTech"];
            DrawCenteredQuad(device, fx, worldCenter, halfSize);
        }

        public void DrawDomainSingularity(
            Vector2 worldCenter,
            float halfSize,
            float angle,
            float progress,
            float coreNormRadius,
            float accretionBoost,
            float coreAlpha,
            float seed
        )
        {
            Effect? fx = ShaderLoader.OctoboltSlashShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (!IsValid || device == null || fx == null || noise == null || halfSize <= 2f)
                return;

            device.BlendState = BlendState.AlphaBlend;
            SetSlashCommon(
                fx,
                noise,
                progress,
                accretionBoost,
                coreAlpha,
                seed,
                angle,
                0f,
                coreNormRadius,
                1f,
                1f
            );
            fx.CurrentTechnique = fx.Techniques["DomainSingularityTech"];
            DrawCenteredQuad(device, fx, worldCenter, halfSize);
        }

        public void DrawImpactVignette(float opacity)
        {
            Effect? fx = ShaderLoader.OctoboltRiftShader;
            Texture2D? noise = GetRiftNoiseTexture();
            if (!IsValid || device == null || fx == null || noise == null || opacity <= 0.01f)
                return;

            device.BlendState = BlendState.AlphaBlend;
            device.Textures[0] = noise;
            device.SamplerStates[0] = SamplerState.LinearWrap;
            SetRiftCommon(
                fx,
                noise,
                Matrix.Identity,
                0f,
                opacity,
                0f,
                0f,
                Vector4.Zero,
                Vector2.Zero
            );
            fx.CurrentTechnique = fx.Techniques["VignetteTech"];

            quadScratch[0] = new VertexPositionColorTexture(
                new Vector3(-1f, 1f, 0f),
                Color.White,
                new Vector2(0f, 0f)
            );
            quadScratch[1] = new VertexPositionColorTexture(
                new Vector3(1f, 1f, 0f),
                Color.White,
                new Vector2(1f, 0f)
            );
            quadScratch[2] = new VertexPositionColorTexture(
                new Vector3(-1f, -1f, 0f),
                Color.White,
                new Vector2(0f, 1f)
            );
            quadScratch[3] = new VertexPositionColorTexture(
                new Vector3(1f, -1f, 0f),
                Color.White,
                new Vector2(1f, 1f)
            );
            ApplyAndDraw(device, fx);
        }

        private static void SetRiftCommon(
            Effect fx,
            Texture2D noise,
            Matrix vp,
            float progress,
            float opacity,
            float seed,
            float tilt,
            Vector4 phase,
            Vector2 parallax
        )
        {
            fx.Parameters["transformMatrix"]?.SetValue(vp);
            fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
            fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
            fx.Parameters["uSeed"]?.SetValue(seed);
            fx.Parameters["uOpacity"]?.SetValue(opacity);
            fx.Parameters["uTilt"]?.SetValue(tilt);
            fx.Parameters["uPhase"]?.SetValue(phase);
            fx.Parameters["uParallax"]?.SetValue(parallax);
            fx.Parameters["uColHot"]?.SetValue(WeepOctoboltTuning.ColHotVec);
            fx.Parameters["uColBright"]?.SetValue(WeepOctoboltTuning.ColBrightVec);
            fx.Parameters["uColDeep"]?.SetValue(WeepOctoboltTuning.ColDeepVec);
            fx.Parameters["uColAbyss"]?.SetValue(WeepOctoboltTuning.ColAbyssVec);
            fx.Parameters["uNoiseTex"]?.SetValue(noise);
        }
    }
}
