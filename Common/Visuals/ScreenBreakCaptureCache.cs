using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Common.Visuals;

internal static class ScreenBreakCaptureCache
{
    private static RenderTarget2D? grabRt;
    private static RenderTarget2D? workRt;
    private static RenderTarget2D? origRt;
    private static RenderTarget2D? bloomHalfA;
    private static RenderTarget2D? bloomHalfB;
    private static RenderTarget2D? bloomQuarterA;
    private static RenderTarget2D? bloomQuarterB;
    private static int captureWidth;
    private static int captureHeight;
    private static ScreenBreakTexturePack? texturePack;
    private static Color[]? maskPixels;
    private static int maskWidth;
    private static int maskHeight;
    private static Effect? cachedEffect;
    private static EffectParameter? splitLineParameter,
        breakParamsParameter,
        crimsonStartParameter,
        hdrScaleParameter,
        craterStartParameter,
        meltParameter,
        hotMixParameter,
        pulseParameter,
        snapAdvanceParameter,
        texelSizeParameter,
        screenParameter,
        progressParameter,
        timeParameter,
        softenParameter,
        audienceParameter,
        audienceCenterParameter,
        audienceRadiusParameter;

    internal static RenderTarget2D? GrabRt => grabRt;
    internal static RenderTarget2D? WorkRt => workRt;
    internal static RenderTarget2D? OrigRt => origRt;
    internal static RenderTarget2D? BloomHalfA => bloomHalfA;
    internal static RenderTarget2D? BloomHalfB => bloomHalfB;
    internal static RenderTarget2D? BloomQuarterA => bloomQuarterA;
    internal static RenderTarget2D? BloomQuarterB => bloomQuarterB;
    internal static int CaptureWidth => captureWidth;
    internal static int CaptureHeight => captureHeight;

    internal static ScreenBreakTexturePack EnsureTexturePack(Mod mod)
    {
        if (texturePack is not null)
            return texturePack;
        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd))
            throw new InvalidOperationException(
                "GraphicsDevice unavailable when loading ScreenBreakTexturePack."
            );
        texturePack = ScreenBreakTexturePack.Load(mod, gd);
        return texturePack;
    }

    internal static Texture2D LoadPackedTexture(Mod mod, string name) =>
        EnsureTexturePack(mod).Get(name);

    internal static void GetMaskData(Mod mod, out Color[] pixels, out int width, out int height)
    {
        if (maskPixels is null)
        {
            ScreenBreakTexturePack pack = EnsureTexturePack(mod);
            maskWidth = pack.Width;
            maskHeight = pack.Height;
            maskPixels = pack.MaskPixels;
        }
        pixels = maskPixels;
        width = maskWidth;
        height = maskHeight;
    }

    internal static bool EnsureCaptureTargets(GraphicsDevice device, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return false;
        if (
            IsTargetReady(grabRt)
            && IsTargetReady(workRt)
            && IsTargetReady(origRt)
            && IsTargetReady(bloomHalfA)
            && IsTargetReady(bloomHalfB)
            && IsTargetReady(bloomQuarterA)
            && IsTargetReady(bloomQuarterB)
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

    internal static void SetTexelSize(Vector2 texelSize) => texelSizeParameter?.SetValue(texelSize);

    internal static void SetCaptureParameters(
        Effect effect,
        Vector2 size,
        ScreenBreakRenderContext context
    )
    {
        CacheParameters(effect);
        var (center, radius) = DomainPresentation.ProjectMask(
            context.AudienceOrigin,
            context.AudienceRadius,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        splitLineParameter?.SetValue(context.SplitLine);
        screenParameter?.SetValue(size);
        hdrScaleParameter?.SetValue(ScreenBreakFinisherTuning.HdrEncodeScale);
        ScreenBreakEnvelope envelope = context.Envelope;
        progressParameter?.SetValue(envelope.Progress);
        craterStartParameter?.SetValue(ScreenBreakEnvelope.CraterStart);
        float seconds = ScreenBreakShardMesh.GetSnapSeconds(envelope.Progress);
        timeParameter?.SetValue(seconds);
        meltParameter?.SetValue(
            ScreenBreakMeshTuning.MeltScale
                * ScreenBreakKinetics.SmoothStep(
                    ScreenBreakMeshTuning.MeltStartSec,
                    ScreenBreakMeshTuning.MeltEndSec,
                    seconds
                )
        );
        hotMixParameter?.SetValue(ScreenBreakShardMesh.EvaluateHotMix(seconds));
        pulseParameter?.SetValue(ScreenBreakShardMesh.EvaluateImpactPulse(seconds));
        snapAdvanceParameter?.SetValue(
            MathHelper.Clamp(envelope.Progress / ScreenBreakFinisherTuning.CraterStart, 0f, 1f)
        );
        softenParameter?.SetValue(envelope.SoftenFlashes ? 1f : 0f);
        audienceParameter?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        audienceCenterParameter?.SetValue(center);
        audienceRadiusParameter?.SetValue(radius);
    }

    internal static void SetOverlayParameters(
        Effect effect,
        Vector2 size,
        ScreenBreakRenderContext context
    )
    {
        CacheParameters(effect);
        var (center, radius) = DomainPresentation.ProjectMask(
            context.AudienceOrigin,
            context.AudienceRadius,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        splitLineParameter?.SetValue(context.SplitLine);
        breakParamsParameter?.SetValue(context.BreakWeights);
        crimsonStartParameter?.SetValue(ScreenBreakFinisherTuning.CrimsonStart);
        screenParameter?.SetValue(size);
        ScreenBreakEnvelope envelope = context.Envelope;
        int duration = envelope.Fast
            ? ScreenBreakFinisherTuning.FastAftermathTicks
            : ScreenBreakFinisherTuning.AftermathTicks;
        progressParameter?.SetValue(
            envelope.Aftermath ? context.AftermathAge / (float)duration : envelope.Progress
        );
        timeParameter?.SetValue(Main.GlobalTimeWrappedHourly);
        softenParameter?.SetValue(envelope.SoftenFlashes ? 1f : 0f);
        audienceParameter?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        audienceCenterParameter?.SetValue(center);
        audienceRadiusParameter?.SetValue(radius);
    }

    internal static void ReleaseTargets()
    {
        cachedEffect = null;
        ResetParameterCaches();
        IDisposable?[] oldResources =
        [
            grabRt,
            workRt,
            origRt,
            bloomHalfA,
            bloomHalfB,
            bloomQuarterA,
            bloomQuarterB,
            texturePack,
        ];
        grabRt = workRt = origRt = null;
        bloomHalfA = bloomHalfB = bloomQuarterA = bloomQuarterB = null;
        texturePack = null;
        captureWidth = captureHeight = 0;
        maskPixels = null;
        maskWidth = maskHeight = 0;
        bool hasAny = false;
        for (int i = 0; i < oldResources.Length; i++)
            hasAny |= oldResources[i] is not null;
        if (!hasAny)
            return;
        void DisposeOldResources()
        {
            for (int i = 0; i < oldResources.Length; i++)
                oldResources[i]?.Dispose();
        }
        if (!Main.dedServ)
            Main.QueueMainThreadAction(DisposeOldResources);
        else
            DisposeOldResources();
    }

    internal static bool CaptureResourcesReady(Mod mod, Effect effect, bool preparedOffscreen)
    {
        if (
            effect.Techniques["Snap1PreBreak"] is null
            || effect.Techniques["RefractAndCavity"] is null
            || effect.Techniques["TrenchesAndBase"] is null
            || effect.Techniques["CracksAndCollapse"] is null
            || effect.Techniques["HdrBloomExtract"] is null
            || effect.Techniques["HdrBloomBlurH"] is null
            || effect.Techniques["HdrBloomBlurV"] is null
            || effect.Techniques["FilmicTonemap"] is null
            || (preparedOffscreen && effect.Techniques["CompositeShards"] is null)
        )
            return false;
        _ = EnsureTexturePack(mod);
        return !preparedOffscreen || ScreenBreakShardMesh.HasRenderer;
    }

    internal static Texture2D? TryRequestShaderTexture(string name)
    {
        string path = $"WeepForTheDeparted/Assets/Textures/{name}";
        if (!ModContent.HasAsset(path))
            return null;
        ReLogic.Content.Asset<Texture2D> asset = ModContent.Request<Texture2D>(
            path,
            ReLogic.Content.AssetRequestMode.ImmediateLoad
        );
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    private static void CacheParameters(Effect effect)
    {
        if (ReferenceEquals(cachedEffect, effect))
            return;
        cachedEffect = effect;
        splitLineParameter = effect.Parameters["uSplitLine"];
        breakParamsParameter = effect.Parameters["uBreakParams"];
        crimsonStartParameter = effect.Parameters["uCrimsonStart"];
        hdrScaleParameter = effect.Parameters["uHdrEncodeScale"];
        craterStartParameter = effect.Parameters["uCraterStart"];
        meltParameter = effect.Parameters["uMelt"];
        hotMixParameter = effect.Parameters["uHotMix"];
        pulseParameter = effect.Parameters["uPulse"];
        snapAdvanceParameter = effect.Parameters["uSnap1Advance"];
        texelSizeParameter = effect.Parameters["uTexelSize"];
        screenParameter = effect.Parameters["uScreenSize"];
        progressParameter = effect.Parameters["uProgress"];
        timeParameter = effect.Parameters["uTime"];
        softenParameter = effect.Parameters["uSoften"];
        audienceParameter = effect.Parameters["uAudienceActive"];
        audienceCenterParameter = effect.Parameters["uAudienceCenter"];
        audienceRadiusParameter = effect.Parameters["uAudienceRadius"];
    }

    private static void ResetParameterCaches()
    {
        splitLineParameter = breakParamsParameter = crimsonStartParameter = null;
        hdrScaleParameter = craterStartParameter = null;
        meltParameter = hotMixParameter = pulseParameter = null;
        snapAdvanceParameter = texelSizeParameter = null;
        screenParameter = progressParameter = null;
        timeParameter = softenParameter = audienceParameter = null;
        audienceCenterParameter = audienceRadiusParameter = null;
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

    private static bool IsTargetReady(RenderTarget2D? target) =>
        target is { IsDisposed: false, IsContentLost: false };
}
