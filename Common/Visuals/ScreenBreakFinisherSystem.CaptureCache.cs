using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static readonly Texture?[] CaptureTextures = new Texture?[4];
    private static readonly SamplerState[] CaptureSamplers = new SamplerState[4];
    private static readonly Dictionary<string, Asset<Texture2D>> CaptureAssets = new(
        StringComparer.Ordinal
    );
    private static EffectParameter? splitLineParameter,
        hdrScaleParameter,
        craterStartParameter,
        meltParameter,
        hotMixParameter,
        pulseParameter,
        tensionParameter,
        phase6Parameter,
        snapAdvanceParameter;

    private static void CacheCaptureParameters(Effect effect)
    {
        splitLineParameter = effect.Parameters["uSplitLine"];
        hdrScaleParameter = effect.Parameters["uHdrEncodeScale"];
        craterStartParameter = effect.Parameters["uCraterStart"];
        meltParameter = effect.Parameters["uMelt"];
        hotMixParameter = effect.Parameters["uHotMix"];
        pulseParameter = effect.Parameters["uPulse"];
        tensionParameter = effect.Parameters["uTension"];
        phase6Parameter = effect.Parameters["uPhase6"];
        snapAdvanceParameter = effect.Parameters["uSnap1Advance"];
    }

    private static Texture2D LoadTexture(string name)
    {
        if (!CaptureAssets.TryGetValue(name, out Asset<Texture2D>? asset))
        {
            asset = ModContent.Request<Texture2D>($"WeepForTheDeparted/Assets/Textures/{name}");
            CaptureAssets.Add(name, asset);
        }
        return asset.Value;
    }

    private static RenderTarget2D CreateWorkTarget(
        GraphicsDevice device,
        int width,
        int height,
        SurfaceFormat format
    )
    {
        try
        {
            return new RenderTarget2D(
                device,
                width,
                height,
                false,
                format,
                DepthFormat.Depth24,
                0,
                RenderTargetUsage.PreserveContents
            );
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
                        or NotSupportedException
            )
        {
            return CreateCaptureTarget(device, width, height, format);
        }
    }

    private static void ResetCaptureCaches()
    {
        CaptureAssets.Clear();
        Array.Clear(CaptureTextures);
        Array.Clear(CaptureSamplers);
        splitLineParameter = hdrScaleParameter = craterStartParameter = null;
        meltParameter = hotMixParameter = pulseParameter = tensionParameter = null;
        phase6Parameter = snapAdvanceParameter = null;
        focalParameter = screenParameter = progressParameter = null;
        timeParameter = softenParameter = audienceParameter = null;
        audienceCenterParameter = audienceRadiusParameter = null;
    }
}
