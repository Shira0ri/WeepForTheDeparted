using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static readonly Texture?[] CaptureTextures = new Texture?[4];
    private static readonly SamplerState[] CaptureSamplers = new SamplerState[4];
    private static ScreenBreakTexturePack? texturePack;
    private static EffectParameter? splitLineParameter,
        hdrScaleParameter,
        craterStartParameter,
        meltParameter,
        hotMixParameter,
        pulseParameter,
        tensionParameter,
        phase6Parameter,
        snapAdvanceParameter,
        texelSizeParameter;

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
        texelSizeParameter = effect.Parameters["uTexelSize"];
    }

    private static ScreenBreakTexturePack EnsureTexturePack()
    {
        if (texturePack is not null)
            return texturePack;
        Mod mod = ModContent.GetInstance<ScreenBreakFinisherSystem>().Mod;
        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            throw new InvalidOperationException(
                "GraphicsDevice unavailable when loading ScreenBreakTexturePack."
            );
        texturePack = ScreenBreakTexturePack.Load(mod, gd);
        return texturePack;
    }

    private static Texture2D LoadPackedTexture(string name) => EnsureTexturePack().Get(name);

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

    private static bool EnsureCaptureTargets(GraphicsDevice device, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return false;
        if (
            grabRt is { IsDisposed: false }
            && workRt is { IsDisposed: false }
            && origRt is { IsDisposed: false }
            && bloomHalfA is { IsDisposed: false }
            && bloomHalfB is { IsDisposed: false }
            && bloomQuarterA is { IsDisposed: false }
            && bloomQuarterB is { IsDisposed: false }
            && captureWidth == width
            && captureHeight == height
        )
            return true;
        DisposeCaptureTargets();
        try
        {
            SurfaceFormat hdrFormat = AllocateHdrPair(device, width, height);
            int halfW = Math.Max(4, width / 2);
            int halfH = Math.Max(4, height / 2);
            int quarterW = Math.Max(4, width / 4);
            int quarterH = Math.Max(4, height / 4);
            bloomHalfA = CreateCaptureTarget(device, halfW, halfH, hdrFormat);
            bloomHalfB = CreateCaptureTarget(device, halfW, halfH, hdrFormat);
            bloomQuarterA = CreateCaptureTarget(device, quarterW, quarterH, hdrFormat);
            bloomQuarterB = CreateCaptureTarget(device, quarterW, quarterH, hdrFormat);
            origRt = CreateCaptureTarget(device, width, height, SurfaceFormat.Color);
            captureWidth = width;
            captureHeight = height;
            return true;
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
                        or NotSupportedException
            )
        {
            DisposeCaptureTargets();
            return false;
        }
    }

    private static SurfaceFormat AllocateHdrPair(GraphicsDevice device, int width, int height)
    {
        try
        {
            grabRt = CreateCaptureTarget(device, width, height, SurfaceFormat.HalfVector4);
            workRt = CreateWorkTarget(device, width, height, SurfaceFormat.HalfVector4);
            return SurfaceFormat.HalfVector4;
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
                        or NotSupportedException
            )
        {
            grabRt?.Dispose();
            workRt?.Dispose();
            grabRt = CreateCaptureTarget(device, width, height, SurfaceFormat.Color);
            workRt = CreateWorkTarget(device, width, height, SurfaceFormat.Color);
            return SurfaceFormat.Color;
        }
    }

    private static RenderTarget2D CreateCaptureTarget(
        GraphicsDevice device,
        int width,
        int height,
        SurfaceFormat format
    ) =>
        new(
            device,
            width,
            height,
            false,
            format,
            DepthFormat.None,
            0,
            RenderTargetUsage.PreserveContents
        );

    private static void DisposeCaptureTargets()
    {
        grabRt?.Dispose();
        workRt?.Dispose();
        origRt?.Dispose();
        bloomHalfA?.Dispose();
        bloomHalfB?.Dispose();
        bloomQuarterA?.Dispose();
        bloomQuarterB?.Dispose();
        grabRt = null;
        workRt = null;
        origRt = null;
        bloomHalfA = bloomHalfB = bloomQuarterA = bloomQuarterB = null;
        captureWidth = captureHeight = 0;
    }

    private static void ResetCaptureCaches()
    {
        Array.Clear(CaptureTextures);
        Array.Clear(CaptureSamplers);
        splitLineParameter = hdrScaleParameter = craterStartParameter = null;
        meltParameter = hotMixParameter = pulseParameter = tensionParameter = null;
        phase6Parameter = snapAdvanceParameter = texelSizeParameter = null;
        focalParameter = screenParameter = progressParameter = null;
        timeParameter = softenParameter = audienceParameter = null;
        audienceCenterParameter = audienceRadiusParameter = null;
    }
}
