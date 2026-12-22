using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NihilityDomainBloom
{
    internal const string ScratchOwner = "WeepForTheDeparted.NihilityDomain.BloomScene";

    internal static void Apply(in ChrysosPostProcessContext context)
    {
        if (!IsEnabled(WeepClientConfig.Instance.DomainVfxQuality))
            return;
        Effect? effect = ShaderLoader.NihilityDomainShaderAsset?.Value;
        if (effect == null || ChrysosShaderLoader.ThresholdBloomShader?.Value == null)
            return;

        GraphicsDevice device = context.Device;
        var state = new DeviceState(device);
        EffectTechnique previousTechnique = effect.CurrentTechnique;
        RenderTarget2D? scene = null;
        bool composited = false;
        try
        {
            device.Textures[0] = null;
            scene = context.ScratchCopy(ScratchOwner, context.FinalTarget);
            if (scene == null)
                return;
            ChrysosThresholdBloomParams parameters = NihilityDomainVisualTuning.CoreBloom;
            RenderTarget2D bloom = ChrysosThresholdBloom.BuildBloomMap(
                device,
                Main.spriteBatch,
                scene,
                in parameters
            );
            Composite(in context, effect, scene, bloom, parameters.Intensity);
            composited = true;
        }
        finally
        {
            try
            {
                // Once switched away, a discard target must be rebuilt from the finalized copy.
                if (scene != null && !composited)
                    context.Blit(scene, context.FinalTarget);
            }
            finally
            {
                effect.CurrentTechnique = previousTechnique;
                state.Restore(device);
            }
        }
    }

    internal static bool IsEnabled(DomainVfxQuality quality) => quality == DomainVfxQuality.Full;

    private static void Composite(
        in ChrysosPostProcessContext context,
        Effect effect,
        RenderTarget2D scene,
        RenderTarget2D bloom,
        float intensity
    )
    {
        GraphicsDevice device = context.Device;
        var size = new Vector2(scene.Width, scene.Height);
        float horizon = NihilityDomainSystem.ProjectWaterlineUV(
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        effect
            .Parameters["uVoidCenter"]
            .SetValue(new Vector2(NihilityDomainVisualTuning.BlackHoleCenter.X, horizon));
        effect.Parameters["uVoidRadius"].SetValue(NihilityDomainVisualTuning.HorizonShape.X);
        effect.Parameters["uBloomIntensity"].SetValue(intensity);
        effect.CurrentTechnique = effect.Techniques["BloomComposite"];
        device.Textures[0] = null;
        device.Textures[1] = null;
        device.Textures[3] = null;
        device.SetRenderTarget(context.FinalTarget);
        SpriteBatch batch = Main.spriteBatch;
        batch.Begin(
            SpriteSortMode.Immediate,
            BlendState.Opaque,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            effect
        );
        try
        {
            device.Textures[1] = ScreenBreakFinisherSystem.DomainBreakMask;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            device.Textures[3] = bloom;
            device.SamplerStates[3] = SamplerState.LinearClamp;
            batch.Draw(
                scene,
                new Rectangle(0, 0, context.FinalTarget.Width, context.FinalTarget.Height),
                Color.White
            );
        }
        finally
        {
            batch.End();
        }
    }

    private readonly struct DeviceState
    {
        private readonly BlendState blend;
        private readonly DepthStencilState depth;
        private readonly RasterizerState rasterizer;
        private readonly SamplerState sampler0;
        private readonly SamplerState sampler1;
        private readonly SamplerState sampler2;
        private readonly SamplerState sampler3;
        private readonly Viewport viewport;
        private readonly Rectangle scissor;

        internal DeviceState(GraphicsDevice device)
        {
            blend = device.BlendState;
            depth = device.DepthStencilState;
            rasterizer = device.RasterizerState;
            sampler0 = device.SamplerStates[0];
            sampler1 = device.SamplerStates[1];
            sampler2 = device.SamplerStates[2];
            sampler3 = device.SamplerStates[3];
            viewport = device.Viewport;
            scissor = device.ScissorRectangle;
        }

        internal void Restore(GraphicsDevice device)
        {
            device.Textures[1] = null;
            device.Textures[2] = null;
            device.Textures[3] = null;
            device.SamplerStates[0] = sampler0;
            device.SamplerStates[1] = sampler1;
            device.SamplerStates[2] = sampler2;
            device.SamplerStates[3] = sampler3;
            device.BlendState = blend;
            device.DepthStencilState = depth;
            device.RasterizerState = rasterizer;
            device.Viewport = viewport;
            device.ScissorRectangle = scissor;
        }
    }
}
