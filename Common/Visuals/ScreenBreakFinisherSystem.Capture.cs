using System;
using System.IO;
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
    private static RenderTarget2D? bloomHalfA;
    private static RenderTarget2D? bloomHalfB;
    private static RenderTarget2D? bloomQuarterA;
    private static RenderTarget2D? bloomQuarterB;
    private static int captureWidth;
    private static int captureHeight;
    internal static bool OffscreenReady { get; set; }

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
            screenTarget1 is not { IsDisposed: false, IsContentLost: false }
            || screenTarget1 != Main.screenTarget
            || Terraria.Graphics.Capture.CaptureManager.Instance.IsCapturing
            || !HasAnyDrawable()
        )
        {
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            return;
        }
        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? device))
        {
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            return;
        }
        endCaptureRan = true;
        using var previousState = new ChrysosGraphicsDeviceScope(
            device,
            restoreScissorRectangle: true,
            restoreRenderTargets: false
        );
        bool origInvoked = false;
        try
        {
            if (!Envelope.UseGrabPass)
            {
                origInvoked = true;
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
                if (finalTexture is null || !finalTexture.IsDisposed)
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
                        or ObjectDisposedException
                        or ArgumentException
                        or InvalidDataException
                        or IOException
            )
        {
            if (!origInvoked)
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            TryDrawFallbackAfterDust(device, finalTexture);
        }
        finally
        {
            if (!device.IsDisposed && (finalTexture is null || !finalTexture.IsDisposed))
            {
                device.SetRenderTarget(finalTexture);
                device.Viewport = previousState.Viewport;
                device.ScissorRectangle = previousState.ScissorRectangle;
            }
        }
    }

    private static void TryDrawFallbackAfterDust(
        GraphicsDevice device,
        RenderTarget2D? finalTexture
    )
    {
        if (device.IsDisposed || (finalTexture is not null && finalTexture.IsDisposed))
            return;
        try
        {
            device.SetRenderTarget(finalTexture);
            DrawAfterDust(Main.spriteBatch, device);
        }
        catch (Exception ex)
            when (ex
                    is InvalidOperationException
                        or ObjectDisposedException
                        or ArgumentException
                        or InvalidDataException
                        or IOException
            )
        {
            // Swallow fallback failure so FilterManager capture restores cleanly.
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
            effect is not { IsDisposed: false }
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
        CopyToTarget(device, grabRt!, origRt!);
        originalPopulated = true;
        if (progress < ScreenBreakFinisherTuning.CraterStart)
        {
            if (!RunPreBreakPasses(effect, finalTexture, device))
                return false;
            DrawBreakKinetics(device, finalTexture);
            return true;
        }
        Texture2D cavity = LoadPackedTexture("ScreenBreakCavity");
        if (!RunRefractPass(effect, device) || !RunBasePass(effect, device, cavity))
            return false;
        bool renderedOffscreen =
            preparedOffscreen
            && RenderPreparedShards(origRt, new Vector2(captureWidth, captureHeight));
        if (renderedOffscreen)
        {
            if (!RunCompositePass(effect, device))
                return false;
        }
        else
            DrawDirectShardFallback(device);
        if (
            !RunCracksAndCollapsePass(effect, device, workRt!, cavity)
            || !RunHdrBloomPasses(effect, device, grabRt!)
            || !RunFilmicPass(effect, device, grabRt!, finalTexture)
        )
            return false;
        DrawBreakKinetics(device, finalTexture);
        return true;
    }

    private static bool RunPreBreakPasses(
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device
    ) =>
        RunPass(
            device,
            effect,
            grabRt!,
            workRt!,
            "Snap1PreBreak",
            LoadPackedTexture("ScreenBreakSnap1Emit"),
            LoadPackedTexture("ScreenBreakMasks"),
            LoadPackedTexture("ScreenBreakCavity")
        )
        && RunHdrBloomPasses(effect, device, workRt!)
        && RunFilmicPass(effect, device, workRt!, finalTexture);

    private static bool RunRefractPass(Effect effect, GraphicsDevice device) =>
        RunPass(
            device,
            effect,
            grabRt!,
            workRt!,
            "RefractAndCavity",
            LoadPackedTexture("ScreenBreakInnerPanes"),
            LoadPackedTexture("ScreenBreakOuterWarp"),
            LoadPackedTexture("ScreenBreakOuterShade")
        );

    private static bool RunBasePass(Effect effect, GraphicsDevice device, Texture2D cavity) =>
        RunPass(
            device,
            effect,
            workRt!,
            grabRt!,
            "TrenchesAndBase",
            cavity,
            LoadPackedTexture("ScreenBreakSnap1Emit"),
            LoadPackedTexture("ScreenBreakOuterTrench")
        );

    private static bool RunCompositePass(Effect effect, GraphicsDevice device)
    {
        ChrysosPrismShardRenderer? renderer = shardRenderer;
        Texture2D? shards = renderer?.ShardTexture;
        Texture2D? bloom = renderer?.BloomTexture;
        return shards is not null
            && bloom is not null
            && RunPass(device, effect, grabRt!, workRt!, "CompositeShards", shards, bloom, null);
    }

    private static bool RunCracksAndCollapsePass(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D current,
        Texture2D cavity
    ) =>
        RunPass(
            device,
            effect,
            current,
            grabRt!,
            "CracksAndCollapse",
            LoadPackedTexture("ScreenBreakCracks"),
            LoadPackedTexture("ScreenBreakSnap1Emit"),
            cavity
        );

    private static bool RunHdrBloomPasses(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D source
    )
    {
        if (
            bloomHalfA is null
            || bloomHalfB is null
            || bloomQuarterA is null
            || bloomQuarterB is null
        )
            return false;
        texelSizeParameter?.SetValue(new Vector2(1f / bloomHalfA.Width, 1f / bloomHalfA.Height));
        if (
            !RunPass(device, effect, source, bloomHalfA, "HdrBloomExtract", null, null, null)
            || !RunPass(device, effect, bloomHalfA, bloomHalfB, "HdrBloomBlurH", null, null, null)
            || !RunPass(device, effect, bloomHalfB, bloomHalfA, "HdrBloomBlurV", null, null, null)
        )
            return false;
        texelSizeParameter?.SetValue(
            new Vector2(1f / bloomQuarterA.Width, 1f / bloomQuarterA.Height)
        );
        return RunPass(device, effect, bloomHalfA, bloomQuarterB, "HdrBloomBlurH", null, null, null)
            && RunPass(
                device,
                effect,
                bloomQuarterB,
                bloomQuarterA,
                "HdrBloomBlurV",
                null,
                null,
                null
            );
    }

    private static bool RunFilmicPass(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D source,
        RenderTarget2D? finalTexture
    ) =>
        RunPass(
            device,
            effect,
            source,
            finalTexture,
            "FilmicTonemap",
            bloomHalfA,
            bloomQuarterA,
            Main.netMode == NetmodeID.MultiplayerClient ? origRt : null
        );

    private static Rectangle GetTargetBounds(GraphicsDevice device, RenderTarget2D? target) =>
        target is not null
            ? new Rectangle(0, 0, target.Width, target.Height)
            : new Rectangle(
                0,
                0,
                Math.Max(1, device.PresentationParameters.BackBufferWidth),
                Math.Max(1, device.PresentationParameters.BackBufferHeight)
            );

    private static void CopyToTarget(
        GraphicsDevice device,
        Texture2D source,
        RenderTarget2D? target
    )
    {
        if (device.IsDisposed || source.IsDisposed || (target is not null && target.IsDisposed))
            return;
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        bool began = false;
        try
        {
            Main.spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                null,
                Matrix.Identity
            );
            began = true;
            Main.spriteBatch.Draw(source, GetTargetBounds(device, target), Color.White);
        }
        finally
        {
            if (began && !Main.spriteBatch.IsDisposed)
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
        if (
            device.IsDisposed
            || effect.IsDisposed
            || source.IsDisposed
            || (target is not null && target.IsDisposed)
        )
            return false;
        EffectTechnique? selected = effect.Techniques[technique];
        if (selected is null)
            return false;
        using var techniqueScope = new ChrysosEffectTechniqueScope(effect);
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        effect.CurrentTechnique = selected;
        bool began = false;
        try
        {
            Main.spriteBatch.Begin(
                SpriteSortMode.Immediate,
                BlendState.Opaque,
                SamplerState.LinearClamp,
                DepthStencilState.None,
                RasterizerState.CullNone,
                effect,
                Matrix.Identity
            );
            began = true;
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
            Main.spriteBatch.Draw(source, GetTargetBounds(device, target), Color.White);
            return true;
        }
        finally
        {
            if (began && !Main.spriteBatch.IsDisposed)
                Main.spriteBatch.End();
        }
    }

    private static void SetCaptureParameters(Effect effect, Vector2 size)
    {
        CacheParameters(effect);
        var (splitLine, _) = GetDomainSplit(size);
        var (center, radius) = DomainPresentation.ProjectMask(
            aftermath ? aftermathAudienceOrigin : DomainPresentation.CurrentLive.DomainRevealOrigin,
            aftermath
                ? aftermathAudienceRadius
                : DomainPresentation.CurrentLive.ActiveAudienceMaxRadius,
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
            ScreenBreakMeshTuning.MeltScale
                * SmoothStep(
                    ScreenBreakMeshTuning.MeltStartSec,
                    ScreenBreakMeshTuning.MeltEndSec,
                    seconds
                )
        );
        hotMixParameter?.SetValue(EvaluateHotMix(seconds));
        pulseParameter?.SetValue(EvaluateImpactPulse(seconds));
        snapAdvanceParameter?.SetValue(
            MathHelper.Clamp(progress / ScreenBreakFinisherTuning.CraterStart, 0f, 1f)
        );
        softenParameter?.SetValue(envelope.SoftenFlashes ? 1f : 0f);
        audienceParameter?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        audienceCenterParameter?.SetValue(center);
        audienceRadiusParameter?.SetValue(radius);
    }
}
