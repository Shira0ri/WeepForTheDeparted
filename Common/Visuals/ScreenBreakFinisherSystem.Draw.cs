using System;
using System.IO;
using ChrysosLib;
using ChrysosLib.Rendering;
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
    internal static Vector2 ClampFocal() => new(ScreenBreakFinisherTuning.FocalFallback);

    internal static (Vector4 Line, Vector2 Params) GetDomainSplit(Vector2 size) =>
        ScreenBreakKinetics.ComputeDomainSplit(
            HasAnyDrawable(),
            aftermath,
            progress,
            activeFacingDir,
            size
        );

    internal static Vector4 GetDomainBreakWeights() =>
        ScreenBreakKinetics.ComputeDomainBreakWeights(HasAnyDrawable(), aftermath, progress);

    internal static float GetSeamAngle(int facingDir) =>
        ScreenBreakKinetics.GetSeamAngle(facingDir);

    internal static Vector2 GetSeamScreenPos(
        float canonicalArtX,
        Vector2 screenSize,
        int facingDir
    ) => ScreenBreakKinetics.GetSeamScreenPos(canonicalArtX, screenSize, facingDir);

    internal static Vector2 GetEpicenterScreenPos(Vector2 screenSize, int facingDir) =>
        ScreenBreakKinetics.GetEpicenterScreenPos(screenSize, facingDir);

    internal static Matrix AdjustViewTransformZoom(
        Matrix viewTransform,
        Vector2 screenSize,
        float currentUltZoom,
        float targetUltZoom
    ) =>
        ScreenBreakKinetics.AdjustViewTransformZoom(
            viewTransform,
            screenSize,
            currentUltZoom,
            targetUltZoom
        );

    internal static Vector2 ScreenPosToWorld(
        Vector2 screenPos,
        Vector2 screenPosition,
        Matrix viewTransform
    ) => ScreenBreakKinetics.ScreenPosToWorld(screenPos, screenPosition, viewTransform);

    internal static (Vector2 WorldCenter, float WorldAngle) GetResurgeSeamWorld(
        Vector2 screenPosition,
        Vector2 screenSize,
        Matrix viewTransform,
        int facingDir,
        Vector2 fallbackWorld
    ) =>
        ScreenBreakKinetics.GetResurgeSeamWorld(
            screenPosition,
            screenSize,
            viewTransform,
            facingDir,
            fallbackWorld
        );

    internal static (Vector2 WorldCenter, float WorldAngle) GetResurgeSeamWorld(
        int facingDir,
        Vector2 fallbackWorld
    ) => ScreenBreakKinetics.GetResurgeSeamWorld(facingDir, fallbackWorld);

    internal static bool IsPointInDomainTear(Vector2 screenPos, Vector2 screenSize)
    {
        var weights = GetDomainBreakWeights();
        if (
            weights.W <= 0f
            || screenSize.X <= 0f
            || screenSize.Y <= 0f
            || !float.IsFinite(screenSize.X)
            || !float.IsFinite(screenSize.Y)
            || !float.IsFinite(screenPos.X)
            || !float.IsFinite(screenPos.Y)
        )
            return false;
        Vector2 uv = ScreenBreakKinetics.ScreenUvToArtUv(
            screenPos / screenSize,
            screenSize,
            activeFacingDir
        );
        if (
            !float.IsFinite(uv.X)
            || !float.IsFinite(uv.Y)
            || uv.X < 0f
            || uv.X >= 1f
            || uv.Y < 0f
            || uv.Y >= 1f
        )
            return false;
        ScreenBreakCaptureCache.GetMaskData(
            OwnerMod,
            out Color[] pixels,
            out int width,
            out int height
        );
        return ScreenBreakKinetics.SampleMaskTear(pixels, width, height, uv, weights);
    }

    internal static bool ShouldUseSnapshot(ChrysosVfxQuality quality, bool fullCoverage) =>
        quality != ChrysosVfxQuality.Low && fullCoverage;

    internal static ChrysosScreenFractureParams CreateFractureSettings(
        Vector2 focal,
        Matrix transform,
        bool isFast,
        float angle = 0f
    )
    {
        var origin = Vector2.Transform(focal, transform);
        var direction = Vector2.TransformNormal(
            new Vector2(MathF.Cos(angle), MathF.Sin(angle)),
            transform
        );
        return new ChrysosScreenFractureParams(
            ChrysosScreenFractureParams.FracturePattern.SlashRadial,
            origin,
            direction,
            isFast
                ? ScreenBreakFinisherTuning.FastAftermathTicks
                : ScreenBreakFinisherTuning.AftermathTicks,
            ScreenBreakFinisherTuning.SnapshotOutwardSpeed,
            ScreenBreakFinisherTuning.SnapshotAngularSpeed,
            ScreenBreakFinisherTuning.SnapshotEdgeTint,
            HoldTicks: 0,
            Gravity: 0f,
            Drag: ScreenBreakFinisherTuning.SnapshotDrag,
            StylizedGlass: true
        );
    }

    internal static bool AudienceContainsScreen(Vector2 size)
    {
        if (size.X <= 0f || size.Y <= 0f || !float.IsFinite(size.X) || !float.IsFinite(size.Y))
            return false;
        var (center, radius) = DomainPresentation.ProjectMask(
            aftermath ? aftermathAudienceOrigin : DomainPresentation.CurrentLive.DomainRevealOrigin,
            aftermath
                ? aftermathAudienceRadius
                : DomainPresentation.CurrentLive.ActiveAudienceMaxRadius,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        float farX = MathF.Max(MathF.Abs(center.X), MathF.Abs(1f - center.X)) * size.X / size.Y;
        float farY = MathF.Max(MathF.Abs(center.Y), MathF.Abs(1f - center.Y));
        return farX * farX + farY * farY <= radius * radius;
    }

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (!HasAnyDrawable() || aftermath)
            return;
        ValidateSnapshotCoverage();
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        if (effect is not { IsDisposed: false })
            return;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (size.X <= 0f || size.Y <= 0f)
            return;
        ScreenBreakCapturePipeline.DrawShader(
            OwnerMod,
            batch,
            device,
            effect,
            size,
            BuildRenderContext(size)
        );
        if (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
            DrawForeground(batch);
    }

    private static void PrepareShardFrame(GameTime time)
    {
        endCaptureRan = false;
        ScreenBreakShardMesh.PrepareFrame(OwnerMod, HasAnyDrawable(), aftermath, progress);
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
            Vector2 targetSize = new(screenTarget1.Width, screenTarget1.Height);
            bool completed = ScreenBreakCapturePipeline.TryDrawGrabPass(
                OwnerMod,
                orig,
                self,
                screenTarget1,
                screenTarget2,
                clearColor,
                finalTexture,
                device,
                ScreenBreakShardMesh.OffscreenReady,
                BuildRenderContext(targetSize),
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

    private static void DrawAfterShards(GameTime time)
    {
        if (!HasAnyDrawable())
            return;
        if (!ChrysosRenderState.TryGetGraphicsDevice(out GraphicsDevice? gd) || gd.IsDisposed)
            return;
        using var deviceScope = new ChrysosGraphicsDeviceScope(
            gd,
            restoreScissorRectangle: true,
            restoreRenderTargets: false
        );
        if (!aftermath)
        {
            if (!endCaptureRan)
            {
                if (Main.spriteBatch is { IsDisposed: false } preBatch)
                    DrawAfterDust(preBatch, gd);
                Vector2 preSize = new(Main.screenWidth, Main.screenHeight);
                if (
                    Envelope.ShowCrater
                    && preSize.X > 0f
                    && preSize.Y > 0f
                    && (
                        Main.netMode != NetmodeID.MultiplayerClient
                        || AudienceContainsScreen(preSize)
                    )
                )
                    ScreenBreakShardMesh.DrawDirect(
                        preSize,
                        GetDomainSplit(preSize).Line,
                        Main.screenWidth,
                        Main.screenHeight
                    );
            }
            return;
        }
        ValidateSnapshotCoverage();
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (
            effect is not { IsDisposed: false }
            || Main.spriteBatch is not { IsDisposed: false } batch
            || size.X <= 0f
            || size.Y <= 0f
        )
            return;
        if (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
            DrawForeground(batch);
        ScreenBreakCapturePipeline.DrawShader(
            OwnerMod,
            batch,
            gd,
            effect,
            size,
            BuildRenderContext(size)
        );
    }

    private static void DrawFallbackAfterCapture(
        GraphicsDevice device,
        RenderTarget2D? finalTexture
    )
    {
        if (device is not { IsDisposed: false })
            return;
        device.SetRenderTarget(finalTexture);
        if (Main.spriteBatch is { IsDisposed: false } batch)
            DrawAfterDust(batch, device);
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (
            progress >= ScreenBreakFinisherTuning.CraterStart
            && size.X > 0f
            && size.Y > 0f
            && (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
        )
            ScreenBreakShardMesh.DrawDirect(
                size,
                GetDomainSplit(size).Line,
                Main.screenWidth,
                Main.screenHeight
            );
    }

    private static void DrawForeground(SpriteBatch batch)
    {
        if (
            !aftermath
            || batch is not { IsDisposed: false }
            || ChrysosScreenFracture.HasSnapshotFor(snapshotHandle)
        )
            return;
        ScreenBreakGlassShards.DrawShards(batch, age, fast);
    }

    private static ScreenBreakRenderContext BuildRenderContext(Vector2 size)
    {
        var (splitLine, _) = GetDomainSplit(size);
        Vector2 audienceOrigin = aftermath
            ? aftermathAudienceOrigin
            : DomainPresentation.CurrentLive.DomainRevealOrigin;
        float audienceRadius = aftermath
            ? aftermathAudienceRadius
            : DomainPresentation.CurrentLive.ActiveAudienceMaxRadius;
        bool allowsScreen =
            Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size);
        return new ScreenBreakRenderContext(
            Envelope,
            activeFacingDir,
            age,
            splitLine,
            GetDomainBreakWeights(),
            audienceOrigin,
            audienceRadius,
            allowsScreen
        );
    }

    private static void TryTriggerSnapshotFracture()
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (Main.dedServ || Main.gameMenu || size.X <= 0f || size.Y <= 0f)
            return;
        bool fullCoverage =
            Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size);
        if (!ShouldUseSnapshot(ModContent.GetInstance<ChrysosHudConfig>().VfxQuality, fullCoverage))
            return;
        Vector2 epicenter =
            size.X > 0f && size.Y > 0f
                ? GetEpicenterScreenPos(size, activeFacingDir)
                : new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        var settings = CreateFractureSettings(
            epicenter,
            Matrix.Identity,
            fast,
            GetSeamAngle(activeFacingDir)
        );
        snapshotHandle = ChrysosScreenFracture.TriggerFracture(settings);
    }

    private static void ValidateSnapshotCoverage()
    {
        if (snapshotHandle == 0)
            return;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (!ChrysosScreenFracture.IsActiveFor(snapshotHandle))
            snapshotHandle = 0;
        else if (
            size.X <= 0f
            || size.Y <= 0f
            || (Main.netMode == NetmodeID.MultiplayerClient && !AudienceContainsScreen(size))
        )
        {
            ChrysosScreenFracture.Clear(snapshotHandle);
            snapshotHandle = 0;
        }
    }
}
