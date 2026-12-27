using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.Graphics.Shaders;
using Terraria.ID;

namespace WeepForTheDeparted.Common.Visuals;

public class NihilityDomainShaderData : ScreenShaderData
{
    private ChrysosTextureSlotSnapshot? auxiliaryState;
    private bool auxiliaryStatePending;

    internal bool AuxiliaryStatePending => auxiliaryStatePending;

    internal void RestoreAuxiliaryState()
    {
        if (!auxiliaryStatePending)
            return;
        ChrysosTextureSlotSnapshot? snapshot = auxiliaryState;
        auxiliaryStatePending = false;
        auxiliaryState = null;
        if (
            snapshot is { } captured
            && ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
        )
            captured.Restore(gd, 1, 2);
    }

    public NihilityDomainShaderData(Asset<Effect> shader, string passName)
        : base(shader, passName) { }

    public override void Apply()
    {
        if (
            !auxiliaryStatePending
            && ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd)
        )
        {
            auxiliaryState = ChrysosGraphicsDeviceScope.CaptureTextureSlots(gd);
            auxiliaryStatePending = true;
        }
        try
        {
            ApplyDomainShader();
        }
        catch
        {
            RestoreAuxiliaryState();
            throw;
        }
    }

    private void ApplyDomainShader()
    {
        Effect effect = Shader;
        if (effect is { IsDisposed: false })
        {
            var screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
            DomainPresentationFrame frame = DomainPresentation.ResolveFrame();
            DomainPresentation.BindSharedDomainParams(effect, screenSize, in frame);
            if (ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            {
                DomainPresentation.BindBreakMaskTexture(gd);
                gd.Textures[2] = ChrysosShaderLoader.WaterCapillaryPack
                    is { IsLoaded: true, Value: { IsDisposed: false } capillary }
                    ? capillary
                    : TextureAssets.MagicPixel?.Value;
                gd.SamplerStates[2] = SamplerState.LinearWrap;
            }
            effect.Parameters["uNegativeFlash"]?.SetValue(frame.NegativeFlash);
            effect.Parameters["uAnomalyPulse"]?.SetValue(frame.AnomalyPulse);
            effect
                .Parameters["uFallbackGrade"]
                ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
            effect.Parameters["uMaskAmbient"]?.SetValue(ComputeMaskAmbient(in frame));
        }

        base.Apply();
    }

    private static float ComputeMaskAmbient(in DomainPresentationFrame frame)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return 0f;
        if (WeepVisualHost.Domain?.ViewportInside(frame.RevealOrigin) == true)
            return 0f;
        return WeepCompatibility.HasNotQuiteNitrate ? 0.50f : 0.28f;
    }
}
