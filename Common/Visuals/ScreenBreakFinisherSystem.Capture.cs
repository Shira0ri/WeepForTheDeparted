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
    private static int captureWidth;
    private static int captureHeight;
    private static bool offscreenReady;

    private readonly record struct CaptureGraphicsState(
        RenderTargetBinding[] Targets,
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
                device.GetRenderTargets(),
                device.BlendState,
                device.DepthStencilState,
                device.RasterizerState,
                textures,
                samplers
            );
        }

        internal void Restore(GraphicsDevice device)
        {
            RestoreTargets(device, Targets);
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
        if (!HasAnyDrawable())
        {
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            return;
        }
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        var previousState = CaptureGraphicsState.Capture(device);
        try
        {
            if (aftermath)
            {
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
                return;
            }
            if (progress >= ScreenBreakFinisherTuning.CrimsonStart)
            {
                orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
                DrawAfterDust(Main.spriteBatch, device);
                return;
            }
            if (
                TryDrawGrabPass(
                    orig,
                    self,
                    screenTarget1,
                    screenTarget2,
                    clearColor,
                    finalTexture,
                    device,
                    offscreenReady
                )
            )
                return;
            orig(self, finalTexture!, screenTarget1, screenTarget2, clearColor);
            DrawAfterDust(Main.spriteBatch, device);
            if (!offscreenReady && progress >= ScreenBreakFinisherTuning.CraterStart)
                shardRenderer?.DrawDirect(
                    ScreenBreakFinisherTuning.HdrEncodeScale,
                    CreateShardClipTransform(new Vector2(Main.screenWidth, Main.screenHeight))
                );
        }
        catch (Exception exception)
            when (exception
                    is OutOfMemoryException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            DrawAfterDust(Main.spriteBatch, device);
        }
        finally
        {
            previousState.Restore(device);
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
        bool preparedOffscreen
    )
    {
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        int width = Main.screenWidth;
        int height = Main.screenHeight;
        if (effect is null || !EnsureCaptureTargets(device, width, height))
            return false;
        RenderTargetBinding[] previous = device.GetRenderTargets();
        try
        {
            orig(self, grabRt!, screenTarget1, screenTarget2, clearColor);
            SetCaptureParameters(effect, new Vector2(width, height));
            return RunGrabPasses(effect, finalTexture, device, preparedOffscreen);
        }
        finally
        {
            RestoreTargets(device, previous);
        }
    }

    private static bool RunGrabPasses(
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen
    )
    {
        Texture2D cavity = LoadTexture("ScreenBreakCavity");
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
            null,
            null
        );

    private static bool EnsureCaptureTargets(GraphicsDevice device, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return false;
        if (
            grabRt is { IsDisposed: false }
            && workRt is { IsDisposed: false }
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

    private static void CopyToTarget(GraphicsDevice device, Texture2D source, RenderTarget2D target)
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
                new Rectangle(0, 0, target.Width, target.Height),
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

    internal static Matrix CreateShardClipTransform(Vector2 size)
    {
        if (size.X <= 0f || size.Y <= 0f)
            return Matrix.Identity;
        var (line, _) = GetDomainSplit(size);
        float aspect = size.X / size.Y;
        float coverScale = MathF.Min(1f, (16f / 9f) / MathF.Max(aspect, 0.001f));
        float inverseCover = 1f / MathF.Max(coverScale, 0.001f);
        return new Matrix(
            line.Z * inverseCover,
            -aspect * line.W * inverseCover,
            0f,
            0f,
            line.W * inverseCover / aspect,
            line.Z * inverseCover,
            0f,
            0f,
            0f,
            0f,
            1f,
            0f,
            2f * line.X - 1f,
            1f - 2f * line.Y,
            0f,
            1f
        );
    }

    private static Texture2D LoadTexture(string name) =>
        ModContent.Request<Texture2D>($"WeepForTheDeparted/Assets/Textures/{name}").Value;

    private static void RestoreTargets(GraphicsDevice device, RenderTargetBinding[] previous)
    {
        if (previous.Length == 0)
            device.SetRenderTarget(null);
        else
            device.SetRenderTargets(previous);
    }

    private static void DisposeCaptureTargets()
    {
        grabRt?.Dispose();
        workRt?.Dispose();
        grabRt = null;
        workRt = null;
        captureWidth = captureHeight = 0;
    }
}
