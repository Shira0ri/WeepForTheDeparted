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

    private static void EndCaptureScreenBreak(
        On_FilterManager.orig_EndCapture orig,
        FilterManager self,
        RenderTarget2D finalTexture,
        RenderTarget2D screenTarget1,
        RenderTarget2D screenTarget2,
        Color clearColor
    )
    {
        orig(self, finalTexture, screenTarget1, screenTarget2, clearColor);
        if (!HasAnyDrawable())
            return;
        GraphicsDevice device = Main.graphics.GraphicsDevice;
        try
        {
            bool offscreenReady = !aftermath && RenderPreparedShards();
            if (!aftermath && TryDrawGrabPass(finalTexture, device, offscreenReady))
                return;
            DrawAfterDust(Main.spriteBatch, device);
            if (!aftermath && !offscreenReady)
                shardRenderer?.DrawDirect();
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
            for (int slot = 0; slot < 4; slot++)
            {
                device.Textures[slot] = null;
                device.SamplerStates[slot] = SamplerState.LinearClamp;
            }
        }
    }

    private static bool TryDrawGrabPass(
        RenderTarget2D finalTexture,
        GraphicsDevice device,
        bool offscreenReady
    )
    {
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        if (
            effect is null
            || !offscreenReady
            || !EnsureCaptureTargets(device, finalTexture.Width, finalTexture.Height)
        )
            return false;
        RenderTargetBinding[] previous = device.GetRenderTargets();
        BlendState previousBlend = device.BlendState;
        DepthStencilState previousDepth = device.DepthStencilState;
        try
        {
            PrepareGrabSource(effect, finalTexture, device);
            return RunGrabPasses(effect, finalTexture, device);
        }
        finally
        {
            RestoreTargets(device, previous);
            CleanCaptureState(device, previousBlend, previousDepth);
        }
    }

    private static void PrepareGrabSource(
        Effect effect,
        RenderTarget2D finalTexture,
        GraphicsDevice device
    )
    {
        CopyToTarget(device, finalTexture, grabRt!);
        SetCaptureParameters(effect, new Vector2(finalTexture.Width, finalTexture.Height));
    }

    private static bool RunGrabPasses(
        Effect effect,
        RenderTarget2D finalTexture,
        GraphicsDevice device
    )
    {
        Texture2D cavity = LoadTexture("ScreenBreakCavity");
        if (!RunRefractPass(effect, device))
            return false;
        if (!RunBasePass(effect, device, cavity))
            return false;
        return RunFinishPass(effect, device, finalTexture, cavity);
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
            LoadTexture("ScreenBreakOuterTrench")
        );

    private static bool RunFinishPass(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D finalTexture,
        Texture2D cavity
    )
    {
        ChrysosPrismShardRenderer? renderer = shardRenderer;
        Texture2D? shards = renderer?.ShardTexture;
        Texture2D? bloom = renderer?.BloomTexture;
        if (shards is null || bloom is null)
            return false;
        if (!RunPass(device, effect, grabRt!, workRt!, "CompositeShards", shards, bloom, cavity))
            return false;
        return RunPass(
            device,
            effect,
            workRt!,
            finalTexture,
            "CracksAndFilmic",
            LoadTexture("ScreenBreakCracks"),
            null,
            null
        );
    }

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
        RenderTarget2D target,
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
                new Rectangle(0, 0, target.Width, target.Height),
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
        effect.Parameters["uProgress"]?.SetValue(progress);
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
        effect
            .Parameters["uHotMix"]
            ?.SetValue(
                EvaluateHotMix(
                    12.562f + MathHelper.Clamp((progress - 0.45f) / 0.45f, 0f, 1f) * 1.138f
                )
            );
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

    private static void RestoreTargets(GraphicsDevice device, RenderTargetBinding[] previous)
    {
        if (previous.Length == 0)
            device.SetRenderTarget(null);
        else
            device.SetRenderTargets(previous);
    }

    private static void CleanCaptureState(
        GraphicsDevice device,
        BlendState blendState,
        DepthStencilState depthState
    )
    {
        for (int i = 0; i < 4; i++)
        {
            device.Textures[i] = null;
            device.SamplerStates[i] = SamplerState.LinearClamp;
        }
        device.BlendState = blendState;
        device.DepthStencilState = depthState;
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
