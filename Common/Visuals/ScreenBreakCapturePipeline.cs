using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Graphics.Effects;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class ScreenBreakCapturePipeline
{
    internal static bool TryDrawGrabPass(
        Mod mod,
        On_FilterManager.orig_EndCapture orig,
        FilterManager self,
        RenderTarget2D screenTarget1,
        RenderTarget2D screenTarget2,
        Color clearColor,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen,
        ScreenBreakRenderContext context,
        out bool origInvoked
    )
    {
        origInvoked = false;
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        int width = screenTarget1.Width;
        int height = screenTarget1.Height;
        if (
            effect is not { IsDisposed: false }
            || !ScreenBreakCaptureCache.EnsureCaptureTargets(device, width, height)
            || !ScreenBreakCaptureCache.CaptureResourcesReady(mod, effect, preparedOffscreen)
        )
            return false;
        origInvoked = true;
        orig(self, ScreenBreakCaptureCache.GrabRt!, screenTarget1, screenTarget2, clearColor);
        bool originalPopulated = false;
        try
        {
            ScreenBreakCaptureCache.SetCaptureParameters(
                effect,
                new Vector2(width, height),
                context
            );
            if (
                RunGrabPasses(
                    mod,
                    effect,
                    finalTexture,
                    device,
                    preparedOffscreen,
                    context,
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

    internal static void DrawShader(
        Mod mod,
        SpriteBatch batch,
        GraphicsDevice device,
        Effect effect,
        Vector2 size,
        ScreenBreakRenderContext context
    )
    {
        if (batch is not { IsDisposed: false } || device is not { IsDisposed: false })
            return;
        ScreenBreakEnvelope envelope = context.Envelope;
        string primaryName = "ScreenBreakCavity";
        if (envelope.Aftermath)
            primaryName = "ScreenBreakVortex";
        else if (envelope.Progress >= ScreenBreakFinisherTuning.CrimsonStart)
            primaryName = "ScreenBreakImpactAtlas";
        string secondaryName = envelope.Aftermath ? "ScreenBreakSmoke" : "ScreenBreakCracks";
        Texture2D? primary =
            envelope.Aftermath || envelope.Progress >= ScreenBreakFinisherTuning.CrimsonStart
                ? ScreenBreakCaptureCache.TryRequestShaderTexture(primaryName)
                : ScreenBreakCaptureCache.LoadPackedTexture(mod, primaryName);
        Texture2D? secondary = envelope.Aftermath
            ? ScreenBreakCaptureCache.TryRequestShaderTexture(secondaryName)
            : ScreenBreakCaptureCache.LoadPackedTexture(mod, secondaryName);
        if (primary is not { IsDisposed: false } || secondary is not { IsDisposed: false })
            return;
        ScreenBreakCaptureCache.SetOverlayParameters(effect, size, context);
        string techniqueName = "Technique1";
        if (envelope.Aftermath)
            techniqueName = "Aftermath";
        else if (envelope.Progress >= ScreenBreakFinisherTuning.CrimsonStart)
            techniqueName = "ImpactAtlas";
        EffectTechnique? technique = effect.Techniques[techniqueName];
        if (technique is null)
            return;
        using var techniqueScope = new ChrysosEffectTechniqueScope(effect);
        effect.CurrentTechnique = technique;
        var textureSlots = ChrysosGraphicsDeviceScope.CaptureTextureSlots(device);
        try
        {
            using var scope = WeepSpriteBatchScope.Begin(
                batch,
                SpriteSortMode.Immediate,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                effect,
                Matrix.Identity
            );
            if (!scope.IsValid)
                return;
            device.Textures[1] = secondary;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            batch.Draw(primary, new Rectangle(0, 0, (int)size.X, (int)size.Y), Color.White);
        }
        finally
        {
            if (!device.IsDisposed)
                textureSlots.Restore(device, 1);
        }
    }

    private static bool RunGrabPasses(
        Mod mod,
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        bool preparedOffscreen,
        ScreenBreakRenderContext context,
        ref bool originalPopulated
    )
    {
        RenderTarget2D grabRt = ScreenBreakCaptureCache.GrabRt!;
        RenderTarget2D workRt = ScreenBreakCaptureCache.WorkRt!;
        RenderTarget2D origRt = ScreenBreakCaptureCache.OrigRt!;
        CopyToTarget(device, grabRt, origRt);
        originalPopulated = true;
        ScreenBreakEnvelope envelope = context.Envelope;
        if (envelope.Progress < ScreenBreakFinisherTuning.CraterStart)
        {
            if (!RunPreBreakPasses(mod, effect, finalTexture, device, grabRt, workRt))
                return false;
            ScreenBreakKinetics.DrawBreakKinetics(
                device,
                finalTexture,
                envelope.Progress,
                context.FacingDir,
                envelope.SoftenFlashes,
                context.AudienceAllowsScreen
            );
            return true;
        }
        Texture2D cavity = ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakCavity");
        if (
            !RunRefractPass(mod, effect, device, grabRt, workRt)
            || !RunBasePass(mod, effect, device, workRt, grabRt, cavity)
        )
            return false;
        Vector2 captureSize = new(
            ScreenBreakCaptureCache.CaptureWidth,
            ScreenBreakCaptureCache.CaptureHeight
        );
        bool renderedOffscreen =
            preparedOffscreen
            && ScreenBreakShardMesh.RenderPrepared(
                envelope.Aftermath,
                origRt,
                captureSize,
                context.SplitLine
            );
        if (renderedOffscreen)
        {
            if (!RunCompositePass(effect, device, grabRt, workRt))
                return false;
        }
        else
            DrawDirectShardFallback(device, grabRt, workRt, origRt, context);
        if (
            !RunCracksAndCollapsePass(mod, effect, device, workRt, grabRt, cavity)
            || !RunHdrBloomPasses(effect, device, grabRt)
            || !RunFilmicPass(effect, device, grabRt, finalTexture, origRt)
        )
            return false;
        ScreenBreakKinetics.DrawBreakKinetics(
            device,
            finalTexture,
            envelope.Progress,
            context.FacingDir,
            envelope.SoftenFlashes,
            context.AudienceAllowsScreen
        );
        return true;
    }

    private static void DrawDirectShardFallback(
        GraphicsDevice device,
        RenderTarget2D grabRt,
        RenderTarget2D workRt,
        RenderTarget2D origRt,
        ScreenBreakRenderContext context
    )
    {
        CopyToTarget(device, grabRt, workRt);
        int width = ScreenBreakCaptureCache.CaptureWidth;
        int height = ScreenBreakCaptureCache.CaptureHeight;
        if (context.AudienceAllowsScreen && width > 0 && height > 0)
            ScreenBreakShardMesh.DrawDirect(
                new Vector2(width, height),
                context.SplitLine,
                width,
                height,
                origRt
            );
    }

    private static bool RunPreBreakPasses(
        Mod mod,
        Effect effect,
        RenderTarget2D? finalTexture,
        GraphicsDevice device,
        RenderTarget2D grabRt,
        RenderTarget2D workRt
    ) =>
        RunPass(
            device,
            effect,
            grabRt,
            workRt,
            "Snap1PreBreak",
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakSnap1Emit"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakMasks"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakCavity")
        )
        && RunHdrBloomPasses(effect, device, workRt)
        && RunFilmicPass(effect, device, workRt, finalTexture, ScreenBreakCaptureCache.OrigRt);

    private static bool RunRefractPass(
        Mod mod,
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D grabRt,
        RenderTarget2D workRt
    ) =>
        RunPass(
            device,
            effect,
            grabRt,
            workRt,
            "RefractAndCavity",
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakInnerPanes"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakOuterWarp"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakOuterShade")
        );

    private static bool RunBasePass(
        Mod mod,
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D workRt,
        RenderTarget2D grabRt,
        Texture2D cavity
    ) =>
        RunPass(
            device,
            effect,
            workRt,
            grabRt,
            "TrenchesAndBase",
            cavity,
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakSnap1Emit"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakOuterTrench")
        );

    private static bool RunCompositePass(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D grabRt,
        RenderTarget2D workRt
    ) =>
        ScreenBreakShardMesh.TryGetOffscreenTextures(out Texture2D? shards, out Texture2D? bloom)
        && RunPass(device, effect, grabRt, workRt, "CompositeShards", shards, bloom, null);

    private static bool RunCracksAndCollapsePass(
        Mod mod,
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D current,
        RenderTarget2D grabRt,
        Texture2D cavity
    ) =>
        RunPass(
            device,
            effect,
            current,
            grabRt,
            "CracksAndCollapse",
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakCracks"),
            ScreenBreakCaptureCache.LoadPackedTexture(mod, "ScreenBreakSnap1Emit"),
            cavity
        );

    private static bool RunHdrBloomPasses(
        Effect effect,
        GraphicsDevice device,
        RenderTarget2D source
    )
    {
        RenderTarget2D? bloomHalfA = ScreenBreakCaptureCache.BloomHalfA;
        RenderTarget2D? bloomHalfB = ScreenBreakCaptureCache.BloomHalfB;
        RenderTarget2D? bloomQuarterA = ScreenBreakCaptureCache.BloomQuarterA;
        RenderTarget2D? bloomQuarterB = ScreenBreakCaptureCache.BloomQuarterB;
        if (
            bloomHalfA is null
            || bloomHalfB is null
            || bloomQuarterA is null
            || bloomQuarterB is null
        )
            return false;
        ScreenBreakCaptureCache.SetTexelSize(
            new Vector2(1f / bloomHalfA.Width, 1f / bloomHalfA.Height)
        );
        if (
            !RunPass(device, effect, source, bloomHalfA, "HdrBloomExtract", null, null, null)
            || !RunPass(device, effect, bloomHalfA, bloomHalfB, "HdrBloomBlurH", null, null, null)
            || !RunPass(device, effect, bloomHalfB, bloomHalfA, "HdrBloomBlurV", null, null, null)
        )
            return false;
        ScreenBreakCaptureCache.SetTexelSize(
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
        RenderTarget2D? finalTexture,
        RenderTarget2D? origRt
    ) =>
        RunPass(
            device,
            effect,
            source,
            finalTexture,
            "FilmicTonemap",
            ScreenBreakCaptureCache.BloomHalfA,
            ScreenBreakCaptureCache.BloomQuarterA,
            Main.netMode == NetmodeID.MultiplayerClient ? origRt : null
        );

    private static bool CopyGrabFallback(
        GraphicsDevice device,
        RenderTarget2D? finalTexture,
        bool originalPopulated
    )
    {
        CopyToTarget(
            device,
            originalPopulated ? ScreenBreakCaptureCache.OrigRt! : ScreenBreakCaptureCache.GrabRt!,
            finalTexture
        );
        device.SetRenderTarget(finalTexture);
        return false;
    }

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
}
