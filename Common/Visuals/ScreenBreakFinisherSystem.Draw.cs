using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static Effect? cachedEffect;
    private static EffectParameter? screenParameter,
        progressParameter;
    private static EffectParameter? timeParameter,
        softenParameter,
        audienceParameter,
        audienceCenterParameter,
        audienceRadiusParameter;

    internal static Vector2 ClampFocal() => new(ScreenBreakFinisherTuning.FocalFallback);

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
        DrawShader(batch, device, effect, size);
        if (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
            DrawForeground(batch);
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
                    shardRenderer?.DrawDirect(
                        ScreenBreakFinisherTuning.HdrEncodeScale,
                        CreateShardClipTransform(preSize),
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
        DrawShader(batch, gd, effect, size);
    }

    internal static bool ShouldUseSnapshot(ChrysosVfxQuality quality, bool fullCoverage) =>
        quality != ChrysosVfxQuality.Low && fullCoverage;

    private static void TryTriggerSnapshotFracture()
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (Main.dedServ || Main.gameMenu || size.X <= 0f || size.Y <= 0f)
            return;
        bool fullCoverage =
            Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size);
        if (!ShouldUseSnapshot(ModContent.GetInstance<ChrysosHudConfig>().VfxQuality, fullCoverage))
            return;
        var settings = CreateFractureSettings();
        snapshotHandle = ChrysosScreenFractureSystem.TriggerFracture(settings);
    }

    private static ChrysosScreenFractureParams CreateFractureSettings()
    {
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        Vector2 epicenter =
            size.X > 0f && size.Y > 0f
                ? GetEpicenterScreenPos(size, activeFacingDir)
                : new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
        return CreateFractureSettings(
            epicenter,
            Matrix.Identity,
            fast,
            GetSeamAngle(activeFacingDir)
        );
    }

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

    private static void ValidateSnapshotCoverage()
    {
        if (snapshotHandle == 0)
            return;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (!ChrysosScreenFractureSystem.IsActiveFor(snapshotHandle))
            snapshotHandle = 0;
        else if (
            size.X <= 0f
            || size.Y <= 0f
            || (Main.netMode == NetmodeID.MultiplayerClient && !AudienceContainsScreen(size))
        )
        {
            ChrysosScreenFractureSystem.Clear(snapshotHandle);
            snapshotHandle = 0;
        }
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

    private static void CacheParameters(Effect effect)
    {
        if (ReferenceEquals(cachedEffect, effect))
            return;
        cachedEffect = effect;
        CacheCaptureParameters(effect);
        screenParameter = effect.Parameters["uScreenSize"];
        progressParameter = effect.Parameters["uProgress"];
        timeParameter = effect.Parameters["uTime"];
        softenParameter = effect.Parameters["uSoften"];
        audienceParameter = effect.Parameters["uAudienceActive"];
        audienceCenterParameter = effect.Parameters["uAudienceCenter"];
        audienceRadiusParameter = effect.Parameters["uAudienceRadius"];
    }

    private static void SetParameters(Effect effect, Vector2 size)
    {
        CacheParameters(effect);
        var (center, radius) = DomainPresentation.ProjectMask(
            aftermath ? aftermathAudienceOrigin : DomainPresentation.CurrentLive.DomainRevealOrigin,
            aftermath
                ? aftermathAudienceRadius
                : DomainPresentation.CurrentLive.ActiveAudienceMaxRadius,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        var (splitLine, _) = GetDomainSplit(size);
        effect.Parameters["uSplitLine"]?.SetValue(splitLine);
        effect.Parameters["uBreakParams"]?.SetValue(GetDomainBreakWeights());
        effect.Parameters["uCrimsonStart"]?.SetValue(ScreenBreakFinisherTuning.CrimsonStart);
        screenParameter?.SetValue(size);
        int duration = fast
            ? ScreenBreakFinisherTuning.FastAftermathTicks
            : ScreenBreakFinisherTuning.AftermathTicks;
        progressParameter?.SetValue(aftermath ? age / (float)duration : progress);
        timeParameter?.SetValue(Main.GlobalTimeWrappedHourly);
        softenParameter?.SetValue(IsSoftenFlashesEnabled() ? 1f : 0f);
        audienceParameter?.SetValue(Main.netMode == NetmodeID.MultiplayerClient ? 1f : 0f);
        audienceCenterParameter?.SetValue(center);
        audienceRadiusParameter?.SetValue(radius);
    }

    private static void DrawShader(
        SpriteBatch batch,
        GraphicsDevice device,
        Effect effect,
        Vector2 size
    )
    {
        if (batch is not { IsDisposed: false } || device is not { IsDisposed: false })
            return;
        string primaryName = "ScreenBreakCavity";
        if (aftermath)
            primaryName = "ScreenBreakVortex";
        else if (progress >= ScreenBreakFinisherTuning.CrimsonStart)
            primaryName = "ScreenBreakImpactAtlas";
        string secondaryName = aftermath ? "ScreenBreakSmoke" : "ScreenBreakCracks";
        Texture2D? primary =
            aftermath || progress >= ScreenBreakFinisherTuning.CrimsonStart
                ? TryRequestShaderTexture(primaryName)
                : LoadPackedTexture(primaryName);
        Texture2D? secondary = aftermath
            ? TryRequestShaderTexture(secondaryName)
            : LoadPackedTexture(secondaryName);
        if (primary is not { IsDisposed: false } || secondary is not { IsDisposed: false })
            return;
        SetParameters(effect, size);
        string techniqueName = "Technique1";
        if (aftermath)
            techniqueName = "Aftermath";
        else if (progress >= ScreenBreakFinisherTuning.CrimsonStart)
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

    private static Texture2D? TryRequestShaderTexture(string name)
    {
        string path = $"WeepForTheDeparted/Assets/Textures/{name}";
        if (!ModContent.HasAsset(path))
            return null;
        Asset<Texture2D> asset = ModContent.Request<Texture2D>(
            path,
            AssetRequestMode.ImmediateLoad
        );
        return asset is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;
    }

    private static void DrawForeground(SpriteBatch batch)
    {
        if (
            !aftermath
            || batch is not { IsDisposed: false }
            || ChrysosScreenFractureSystem.HasSnapshotFor(snapshotHandle)
        )
            return;
        DrawShards(batch);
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
            shardRenderer?.DrawDirect(
                ScreenBreakFinisherTuning.HdrEncodeScale,
                CreateShardClipTransform(size),
                Main.screenWidth,
                Main.screenHeight
            );
    }

    private static bool CopyGrabFallback(
        GraphicsDevice device,
        RenderTarget2D? finalTexture,
        bool originalPopulated
    )
    {
        CopyToTarget(device, originalPopulated ? origRt! : grabRt!, finalTexture);
        device.SetRenderTarget(finalTexture);
        return false;
    }

    internal static Matrix CreateShardClipTransform(Vector2 size)
    {
        if (size.X <= 0f || size.Y <= 0f)
            return Matrix.Identity;
        var (line, _) = GetDomainSplit(size);
        return CreateShardClipTransform(size, line);
    }

    internal static Matrix CreateShardClipTransform(Vector2 size, Vector4 line)
    {
        if (size.X <= 0f || size.Y <= 0f)
            return Matrix.Identity;
        float coverScale = ComputeCoverScale(size);
        float inverseCover = 1f / MathF.Max(coverScale, 0.001f);
        float flipX = line.Z < 0f ? -1f : 1f;
        return new Matrix(
            flipX * inverseCover,
            0f,
            0f,
            0f,
            0f,
            inverseCover,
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

    private static bool CaptureResourcesReady(Effect effect, bool preparedOffscreen)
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
        _ = EnsureTexturePack();
        if (preparedOffscreen && shardRenderer is null)
            return false;
        return true;
    }
}
