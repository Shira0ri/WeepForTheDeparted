using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static RenderTarget2D? grabRt;
    private static RenderTarget2D? workRt;
    private static RenderTarget2D? origRt;
    private static int captureWidth;
    private static int captureHeight;
    internal static bool OffscreenReady { get; set; }

    private readonly record struct CaptureGraphicsState(
        BlendState Blend,
        DepthStencilState Depth,
        RasterizerState Rasterizer,
        Texture?[] Textures,
        SamplerState[] Samplers,
        Viewport Viewport,
        Rectangle Scissor
    )
    {
        internal static CaptureGraphicsState Capture(GraphicsDevice device)
        {
            var textures = CaptureTextures;
            var samplers = CaptureSamplers;
            for (int i = 0; i < 4; i++)
            {
                textures[i] = device.Textures[i];
                samplers[i] = device.SamplerStates[i];
            }
            return new CaptureGraphicsState(
                device.BlendState,
                device.DepthStencilState,
                device.RasterizerState,
                textures,
                samplers,
                device.Viewport,
                device.ScissorRectangle
            );
        }

        internal void Restore(GraphicsDevice device)
        {
            device.BlendState = Blend;
            device.DepthStencilState = Depth;
            device.RasterizerState = Rasterizer;
            for (int i = 0; i < 4; i++)
            {
                device.Textures[i] = Textures[i];
                device.SamplerStates[i] = Samplers[i];
                Textures[i] = null;
            }
        }
    }

    private static void EndCaptureScreenBreak(
        On_FilterManager.orig_EndCapture orig,
        FilterManager self,
        RenderTarget2D? finalTexture,
        RenderTarget2D screenTarget1,
        RenderTarget2D screenTarget2,
        Color clearColor
    )
    {
        if (
            screenTarget1 != Main.screenTarget
            || Terraria.Graphics.Capture.CaptureManager.Instance.IsCapturing
            || !HasAnyDrawable()
        )
        {
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            return;
        }
        endCaptureRan = true;
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        var previousState = CaptureGraphicsState.Capture(device);
        bool origInvoked = false;
        try
        {
            if (!Envelope.UseGrabPass)
            {
                origInvoked = true;
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
                device.SetRenderTarget(finalTexture);
                DrawAfterDust(Main.spriteBatch, device);
                return;
            }
            bool completed = TryDrawGrabPass(
                orig,
                self,
                screenTarget1,
                screenTarget2,
                clearColor,
                finalTexture,
                device,
                OffscreenReady,
                out origInvoked
            );
            if (completed)
                return;
            if (!origInvoked)
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            DrawFallbackAfterCapture(device, finalTexture);
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            if (!origInvoked)
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            device.SetRenderTarget(finalTexture);
            DrawAfterDust(Main.spriteBatch, device);
        }
        finally
        {
            previousState.Restore(device);
            device.SetRenderTarget(finalTexture);
            device.Viewport = previousState.Viewport;
            device.ScissorRectangle = previousState.Scissor;
        }
    }

    private static bool TryDrawGrabPass(
        On_FilterManager.orig_EndCapture orig,
        FilterManager self,
        RenderTarget2D screenTarget1,
        RenderTarget2D screenTarget2,
        Color clearColor,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen,
        out bool origInvoked
    )
    {
        origInvoked = false;
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        int width = screenTarget1.Width;
        int height = screenTarget1.Height;
        if (
            effect is null
            || !EnsureCaptureTargets(device, width, height)
            || !CaptureResourcesReady(effect, preparedOffscreen)
        )
            return false;
        origInvoked = true;
        orig(self, grabRt!, screenTarget1, screenTarget2, clearColor);
        bool originalPopulated = false;
        try
        {
            SetCaptureParameters(effect, new Vector2(width, height));
            if (
                RunGrabPasses(
                    effect,
                    finalTexture,
                    device,
                    preparedOffscreen,
                    ref originalPopulated
                )
            )
                return true;
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            return CopyGrabFallback(device, finalTexture, originalPopulated);
        }
        return CopyGrabFallback(device, finalTexture, originalPopulated);
    }

    private static bool RunGrabPasses(
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen,
        ref bool originalPopulated
    )
    {
        Texture2D cavity = LoadTexture("ScreenBreakCavity");
        CopyToTarget(device, grabRt!, origRt!);
        originalPopulated = true;
        if (!RunRefractPass(effect, device) || !RunBasePass(effect, device, cavity))
            return false;
        RenderTarget2D current = grabRt!;
        if (preparedOffscreen)
        {
            if (!RunCompositePass(effect, device, cavity))
                return false;
            current = workRt!;
        }
        else if (progress >= ScreenBreakFinisherTuning.CraterStart)
        {
            CopyToTarget(device, grabRt!, workRt!);
            current = workRt!;
            if (
                (
                    Main.netMode != NetmodeID.MultiplayerClient
                    || AudienceContainsScreen(new Vector2(captureWidth, captureHeight))
                )
            )
                shardRenderer?.DrawDirect(
                    ScreenBreakFinisherTuning.HdrEncodeScale,
                    CreateShardClipTransform(new Vector2(Main.screenWidth, Main.screenHeight))
                );
        }
        return RunFinishPass(effect, device, current, finalTexture);
    }

    private static bool RunRefractPass(Effect effect, GraphicsDevice device) =>
        RunPass(
            device,
            effect,
            grabRt!,
            workRt!,
            "RefractAndCavity",
            LoadTexture("ScreenBreakInnerPanes"),
            LoadTexture("ScreenBreakOuterWarp"),
            LoadTexture("ScreenBreakOuterShade")
        );

    private static bool RunBasePass(Effect effect, GraphicsDevice device, Texture2D cavity) =>
        RunPass(
            device,
            effect,
            workRt!,
            grabRt!,
            "TrenchesAndBase",
            cavity,
            LoadTexture("ScreenBreakSnap1Emit"),
            LoadTexture(
                progress < ScreenBreakFinisherTuning.CraterStart
                    ? "ScreenBreakMasks"
                    : "ScreenBreakOuterTrench"
            )
        );

    private static bool RunCompositePass(Effect effect, GraphicsDevice device, Texture2D cavity)
    {
        ChrysosPrismShardRenderer? renderer = shardRenderer;
        Texture2D? shards = renderer?.ShardTexture;
        Texture2D? bloom = renderer?.BloomTexture;
        return shards is not null
            && bloom is not null
            && RunPass(device, effect, grabRt!, workRt!, "CompositeShards", shards, bloom, cavity);
    }

    private static bool RunFinishPass(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D current,
        RenderTarget2D? finalTexture
    ) =>
        RunPass(
            device,
            effect,
            current,
            finalTexture,
            "CracksAndFilmic",
            LoadTexture("ScreenBreakCracks"),
            Main.netMode == NetmodeID.MultiplayerClient ? origRt : null,
            null
        );

    private static bool EnsureCaptureTargets(GraphicsDevice device, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return false;
        if (
            grabRt is { IsDisposed: false }
            && workRt is { IsDisposed: false }
            && origRt is { IsDisposed: false }
            && captureWidth == width
            && captureHeight == height
        )
            return true;
        DisposeCaptureTargets();
        try
        {
            try
            {
                grabRt = CreateCaptureTarget(device, width, height, SurfaceFormat.HalfVector4);
                workRt = CreateWorkTarget(device, width, height, SurfaceFormat.HalfVector4);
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
            }
            origRt = new RenderTarget2D(
                device,
                width,
                height,
                false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents
            );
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

    private static void CopyToTarget(
        GraphicsDevice device,
        Texture2D source,
        RenderTarget2D? target
    )
    {
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        Main.spriteBatch.Begin(
            SpriteSortMode.Immediate,
            BlendState.Opaque,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        try
        {
            Main.spriteBatch.Draw(
                source,
                new Rectangle(
                    0,
                    0,
                    target?.Width ?? Main.screenWidth,
                    target?.Height ?? Main.screenHeight
                ),
                Color.White
            );
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    private static bool RunPass(
        GraphicsDevice device,
        Effect effect,
        Texture2D source,
        RenderTarget2D? target,
        string technique,
        Texture2D? second,
        Texture2D? third,
        Texture2D? fourth
    )
    {
        EffectTechnique? selected = effect.Techniques[technique];
        if (selected is null)
            return false;
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        effect.CurrentTechnique = selected;
        Main.spriteBatch.Begin(
            SpriteSortMode.Immediate,
            BlendState.Opaque,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            effect,
            Matrix.Identity
        );
        try
        {
            device.Textures[1] = second;
            device.Textures[2] = third;
            device.Textures[3] = fourth;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            device.SamplerStates[2] = string.Equals(
                technique,
                "RefractAndCavity",
                StringComparison.Ordinal
            )
                ? SamplerState.PointClamp
                : SamplerState.LinearClamp;
            device.SamplerStates[3] = SamplerState.LinearClamp;
            Main.spriteBatch.Draw(
                source,
                new Rectangle(
                    0,
                    0,
                    target?.Width ?? Main.screenWidth,
                    target?.Height ?? Main.screenHeight
                ),
                Color.White
            );
            return true;
        }
        finally
        {
            Main.spriteBatch.End();
        }
    }

    private static void SetCaptureParameters(Effect effect, Vector2 size)
    {
        CacheParameters(effect);
        var (splitLine, _) = GetDomainSplit(size);
        var (center, radius) = NihilityDomainSystem.ProjectMask(
            aftermath ? aftermathAudienceOrigin : NihilityDomainSystem.DomainRevealOrigin,
            aftermath ? aftermathAudienceRadius : NihilityDomainSystem.ActiveAudienceMaxRadius,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        splitLineParameter?.SetValue(splitLine);
        screenParameter?.SetValue(size);
        hdrScaleParameter?.SetValue(ScreenBreakFinisherTuning.HdrEncodeScale);
        ScreenBreakEnvelope envelope = Envelope;
        progressParameter?.SetValue(envelope.Progress);
        craterStartParameter?.SetValue(ScreenBreakEnvelope.CraterStart);
        float seconds = GetSnapSeconds(progress);
        timeParameter?.SetValue(seconds);
        meltParameter?.SetValue(
            SmoothStep(
                ScreenBreakMeshTuning.MeltStartSec,
                ScreenBreakMeshTuning.MeltEndSec,
                seconds
            )
        );
        hotMixParameter?.SetValue(EvaluateHotMix(seconds));
        pulseParameter?.SetValue(EvaluateImpactPulse(seconds));
        tensionParameter?.SetValue(EvaluateBreath(seconds));
        phase6Parameter?.SetValue(MathHelper.Clamp((progress - 0.82f) / 0.08f, 0f, 1f));
        snapAdvanceParameter?.SetValue(MathHelper.Clamp(progress * 2f, 0f, 1f));
        softenParameter?.SetValue(envelope.SoftenFlashes ? 1f : 0f);
        audienceParameter?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        audienceCenterParameter?.SetValue(center);
        audienceRadiusParameter?.SetValue(radius);
    }

    private static void DisposeCaptureTargets()
    {
        grabRt?.Dispose();
        workRt?.Dispose();
        origRt?.Dispose();
        grabRt = null;
        workRt = null;
        origRt = null;
        captureWidth = captureHeight = 0;
    }
}
