using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static RenderTarget2D? grabRt;
    private static RenderTarget2D? workRt;
    private static RenderTarget2D? origRt;
    private static int captureWidth;
    private static int captureHeight;
    private static bool offscreenReady;

    private readonly record struct CaptureGraphicsState(
        BlendState Blend,
        DepthStencilState Depth,
        RasterizerState Rasterizer,
        Texture?[] Textures,
        SamplerState[] Samplers
    )
    {
        internal static CaptureGraphicsState Capture(GraphicsDevice device)
        {
            var textures = new Texture?[4];
            var samplers = new SamplerState[4];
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
                samplers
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
        endCaptureRan = true;
        if (!HasAnyDrawable())
        {
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            return;
        }
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        var previousState = CaptureGraphicsState.Capture(device);
        bool origInvoked = false;
        try
        {
            if (aftermath || progress >= ScreenBreakFinisherTuning.CrimsonStart)
            {
                origInvoked = true;
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
                if (aftermath || progress >= ScreenBreakFinisherTuning.CrimsonStart)
                {
                    device.SetRenderTarget(finalTexture);
                    DrawAfterDust(Main.spriteBatch, device);
                }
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
                offscreenReady,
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
        int width = Main.screenWidth;
        int height = Main.screenHeight;
        if (
            effect is null
            || !EnsureCaptureTargets(device, width, height)
            || !CaptureResourcesReady(effect, preparedOffscreen)
        )
            return false;
        origInvoked = true;
        orig(self, grabRt!, screenTarget1, screenTarget2, clearColor);
        try
        {
            SetCaptureParameters(effect, new Vector2(width, height));
            if (RunGrabPasses(effect, finalTexture, device, preparedOffscreen))
                return true;
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            return CopyGrabFallback(device, finalTexture);
        }
        return CopyGrabFallback(device, finalTexture);
    }

    private static bool RunGrabPasses(
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen
    )
    {
        Texture2D cavity = LoadTexture("ScreenBreakCavity");
        if (Main.netMode == NetmodeID.MultiplayerClient)
            CopyToTarget(device, grabRt!, origRt!);
        if (!RunRefractPass(effect, device) || !RunBasePass(effect, device, cavity))
            return false;
        if (preparedOffscreen)
        {
            if (!RunCompositePass(effect, device, cavity))
                return false;
        }
        else
        {
            CopyToTarget(device, grabRt!, workRt!);
            if (progress >= ScreenBreakFinisherTuning.CraterStart)
                shardRenderer?.DrawDirect(
                    ScreenBreakFinisherTuning.HdrEncodeScale,
                    CreateShardClipTransform(new Vector2(Main.screenWidth, Main.screenHeight))
                );
        }
        return RunFinishPass(effect, device, finalTexture);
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
        RenderTarget2D? finalTexture
    ) =>
        RunPass(
            device,
            effect,
            workRt!,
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
            && (Main.netMode != NetmodeID.MultiplayerClient || origRt is { IsDisposed: false })
            && captureWidth == width
            && captureHeight == height
        )
            return true;
        DisposeCaptureTargets();
        try
        {
            grabRt = new RenderTarget2D(
                device,
                width,
                height,
                false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents
            );
            workRt = new RenderTarget2D(
                device,
                width,
                height,
                false,
                SurfaceFormat.Color,
                DepthFormat.None,
                0,
                RenderTargetUsage.PreserveContents
            );
            if (Main.netMode == NetmodeID.MultiplayerClient)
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
            )
        {
            DisposeCaptureTargets();
            return false;
        }
    }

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
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        effect.CurrentTechnique = effect.Techniques[technique];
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
        effect.Parameters["uSplitLine"]?.SetValue(splitLine);
        effect.Parameters["uScreenSize"]?.SetValue(size);
        effect.Parameters["uHdrEncodeScale"]?.SetValue(ScreenBreakFinisherTuning.HdrEncodeScale);
        effect.Parameters["uProgress"]?.SetValue(progress);
        effect.Parameters["uCraterStart"]?.SetValue(ScreenBreakFinisherTuning.CraterStart);
        effect
            .Parameters["uTime"]
            ?.SetValue(
                12.562f
                    + MathHelper.Clamp(
                        (progress - ScreenBreakFinisherTuning.CraterStart)
                            / (
                                ScreenBreakFinisherTuning.CrimsonStart
                                - ScreenBreakFinisherTuning.CraterStart
                            ),
                        0f,
                        1f
                    ) * 1.138f
            );
        effect
            .Parameters["uMelt"]
            ?.SetValue(
                MathHelper.SmoothStep(
                    0f,
                    0.82f,
                    MathHelper.Clamp((progress - 0.84f) / 0.06f, 0f, 1f)
                )
            );
        effect.Parameters["uHotMix"]?.SetValue(EvaluateHotMix(GetSnapSeconds(progress)));
        effect.Parameters["uPulse"]?.SetValue(1f);
        effect.Parameters["uTension"]?.SetValue(1f);
        effect
            .Parameters["uPhase6"]
            ?.SetValue(MathHelper.Clamp((progress - 0.82f) / 0.08f, 0f, 1f));
        effect.Parameters["uSnap1Advance"]?.SetValue(MathHelper.Clamp(progress * 2f, 0f, 1f));
        effect.Parameters["uSoften"]?.SetValue(IsSoftenFlashesEnabled() ? 1f : 0f);
        effect
            .Parameters["uAudienceActive"]
            ?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        effect.Parameters["uAudienceCenter"]?.SetValue(center);
        effect.Parameters["uAudienceRadius"]?.SetValue(radius);
    }

    private static Texture2D LoadTexture(string name) =>
        ModContent.Request<Texture2D>($"WeepForTheDeparted/Assets/Textures/{name}").Value;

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
