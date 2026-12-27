using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals.Water;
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
        Effect? bloomShader = ChrysosShaderLoader.ThresholdBloomShader?.Value;
        if (
            effect is not { IsDisposed: false }
            || bloomShader is not { IsDisposed: false }
            || context.FinalTarget is not { IsDisposed: false }
            || context.Device.IsDisposed
        )
            return;

        GraphicsDevice device = context.Device;
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            device,
            restoreScissorRectangle: true,
            restoreRenderTargets: true
        );
        using var techniqueScope = new ChrysosEffectTechniqueScope(effect);
        RenderTarget2D? scene = null;
        bool composited = false;
        try
        {
            device.Textures[0] = null;
            scene = context.ScratchCopy(ScratchOwner, context.FinalTarget);
            if (scene is not { IsDisposed: false })
                return;
            ChrysosThresholdBloomParams parameters = NihilityDomainVisualTuning.CoreBloom;
            RenderTarget2D? bloom = ChrysosThresholdBloom.BuildBloomMap(
                device,
                Main.spriteBatch,
                scene,
                in parameters
            );
            if (bloom is not { IsDisposed: false })
                return;
            composited = Composite(in context, effect, scene, bloom, parameters.Intensity);
        }
        finally
        {
            // Once switched away, a discard target must be rebuilt from the finalized copy.
            if (scene is { IsDisposed: false } && !composited && !device.IsDisposed)
                context.Blit(scene, context.FinalTarget);
        }
    }

    internal static bool IsEnabled(DomainVfxQuality quality) => quality == DomainVfxQuality.Full;

    private static bool Composite(
        in ChrysosPostProcessContext context,
        Effect effect,
        RenderTarget2D scene,
        RenderTarget2D bloom,
        float intensity
    )
    {
        EffectTechnique? bloomTechnique = effect.Techniques["BloomComposite"];
        if (bloomTechnique is null)
            return false;

        GraphicsDevice device = context.Device;
        var size = new Vector2(scene.Width, scene.Height);
        DomainPresentationFrame frame = DomainPresentation.ResolveFrame();
        // Bind all PS_CoreBloom uniforms explicitly so bloom remains correct even if Apply() did not run.
        NihilityDomainShaderData.BindSharedParams(effect, size, in frame);
        float horizon = DomainWater.ProjectWaterlineUV(
            in frame,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        effect
            .Parameters["uVoidCenter"]
            ?.SetValue(new Vector2(NihilityDomainVisualTuning.BlackHoleCenter.X, horizon));
        effect.Parameters["uVoidRadius"]?.SetValue(NihilityDomainVisualTuning.HorizonShape.X);
        effect.Parameters["uBloomIntensity"]?.SetValue(intensity);
        effect.CurrentTechnique = bloomTechnique;
        device.Textures[0] = null;
        device.Textures[1] = null;
        device.Textures[3] = null;
        device.SetRenderTarget(context.FinalTarget);
        SpriteBatch batch = Main.spriteBatch;
        bool began = false;
        try
        {
            batch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                effect
            );
            began = true;
            DomainPresentation.BindBreakMaskTexture(device);
            device.Textures[3] = bloom;
            device.SamplerStates[3] = SamplerState.LinearClamp;
            batch.Draw(
                scene,
                new Rectangle(0, 0, context.FinalTarget.Width, context.FinalTarget.Height),
                Color.White
            );
            return true;
        }
        finally
        {
            if (began && !batch.IsDisposed)
                batch.End();
        }
    }
}
