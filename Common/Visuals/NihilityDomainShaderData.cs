using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.Effects;
using Terraria.Graphics.Shaders;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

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
            BindSharedParams(effect, screenSize, in frame);
            if (ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            {
                DomainPresentation.BindBreakMaskTexture(gd);
                gd.Textures[2] = ChrysosShaderLoader.WaterCapillaryPack
                    is { IsLoaded: true, Value: { IsDisposed: false } capillary }
                    ? capillary
                    : TextureAssets.MagicPixel?.Value;
                gd.SamplerStates[2] = SamplerState.LinearWrap;
            }
            effect.Parameters["uNegativeFlash"]?.SetValue(NihilityDomainSystem.NegativeFlash);
            effect.Parameters["uAnomalyPulse"]?.SetValue(NihilityDomainSystem.AnomalyPulse);
            effect
                .Parameters["uFallbackGrade"]
                ?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
            effect.Parameters["uMaskAmbient"]?.SetValue(ComputeMaskAmbient(in frame));
        }

        base.Apply();
    }

    internal static void BindSharedParams(Effect effect, Vector2 screenSize)
    {
        DomainPresentationFrame frame = DomainPresentation.ResolveFrame();
        BindSharedParams(effect, screenSize, in frame);
    }

    internal static void BindSharedParams(
        Effect effect,
        Vector2 screenSize,
        in DomainPresentationFrame frame
    )
    {
        DomainPresentation.BindBreakShaderParams(effect, screenSize);
        effect.Parameters["uScreenSize"]?.SetValue(screenSize);
        effect.Parameters["uOpacity"]?.SetValue(frame.FilterOpacity);
        ApplyDomainMasks(effect, screenSize, in frame);
    }

    private static float ComputeMaskAmbient(in DomainPresentationFrame frame)
    {
        if (Main.netMode != NetmodeID.MultiplayerClient)
            return 0f;
        if (DomainNet.ViewportInside(frame.RevealOrigin))
            return 0f;
        return WeepCompatibility.HasNotQuiteNitrate ? 0.50f : 0.28f;
    }

    private static void ApplyDomainMasks(
        Effect effect,
        Vector2 screenSize,
        in DomainPresentationFrame frame
    )
    {
        Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
        var (rippleUV, rippleRadiusNorm) = NihilityDomainSystem.ProjectMask(
            frame.RevealOrigin,
            frame.RevealRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        var (audienceUV, audienceRadius) = NihilityDomainSystem.ProjectMask(
            frame.AudienceOrigin,
            frame.AudienceRadius,
            Main.screenPosition,
            screenSize,
            matrix
        );
        bool multiplayer = Main.netMode == NetmodeID.MultiplayerClient;
        effect.Parameters["uAudienceActive"]?.SetValue(multiplayer ? 1f : 0f);
        effect.Parameters["uAudienceCenter"]?.SetValue(audienceUV);
        effect.Parameters["uAudienceRadius"]?.SetValue(audienceRadius);
        effect.Parameters["uRippleCenter"]?.SetValue(rippleUV);
        effect.Parameters["uRippleRadius"]?.SetValue(rippleRadiusNorm);
        effect.Parameters["uRippleActive"]?.SetValue(frame.RevealMaskActive ? 1.0f : 0.0f);
    }
}
