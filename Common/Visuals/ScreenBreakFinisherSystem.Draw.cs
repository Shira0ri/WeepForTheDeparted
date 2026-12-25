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

    internal static Vector2 ClampFocal(
        Vector2 focal,
        Vector2 viewOrigin,
        Vector2 screenSize,
        Matrix transform
    ) => new(ScreenBreakFinisherTuning.FocalFallback);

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
        Vector2 focus = ClampFocal(
            Envelope.FocalWorld,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        DrawShader(batch, device, effect, focus, size);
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
        Vector2 focus = ClampFocal(
            Envelope.FocalWorld,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        if (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
            DrawForeground(batch);
        DrawShader(batch, gd, effect, focus, size);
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
        return CreateFractureSettings(
            new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f),
            Matrix.Identity,
            fast,
            0f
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
        var (center, radius) = NihilityDomainSystem.ProjectMask(
            aftermath ? aftermathAudienceOrigin : NihilityDomainSystem.DomainRevealOrigin,
            aftermath ? aftermathAudienceRadius : NihilityDomainSystem.ActiveAudienceMaxRadius,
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

    private static void SetParameters(Effect effect, Vector2 focus, Vector2 size)
    {
        _ = focus;
        CacheParameters(effect);
        var (center, radius) = NihilityDomainSystem.ProjectMask(
            aftermath ? aftermathAudienceOrigin : NihilityDomainSystem.DomainRevealOrigin,
            aftermath ? aftermathAudienceRadius : NihilityDomainSystem.ActiveAudienceMaxRadius,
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
        Vector2 focus,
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
        SetParameters(effect, focus, size);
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
        using var scope = WeepSpriteBatchScope.Begin(
            batch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            transform: Matrix.Identity
        );
        if (!scope.IsValid)
            return;
        DrawShards(batch);
    }

    private static void DrawShards(SpriteBatch batch)
    {
        float fade =
            1f
            - age
                / (float)(
                    fast
                        ? ScreenBreakFinisherTuning.FastAftermathTicks
                        : ScreenBreakFinisherTuning.AftermathTicks
                );
        for (int layer = 0; layer < 2; layer++)
        {
            for (int i = 0; i < Shards.Length; i++)
            {
                Shard shard = Shards[i];
                if (shard.Foreground != (layer == 1))
                    continue;
                var center =
                    new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f) + shard.Position;
                Vector2 axis = new(MathF.Cos(shard.Rotation), MathF.Sin(shard.Rotation));
                Vector2 side = new(-axis.Y, axis.X);
                Vector2 tip = center + axis * shard.Size;
                Vector2 left =
                    center
                    - axis * shard.Size * ScreenBreakFinisherTuning.ShardBaseOffset
                    + side * shard.Size * ScreenBreakFinisherTuning.ShardHalfWidth;
                Vector2 right =
                    center
                    - axis * shard.Size * ScreenBreakFinisherTuning.ShardBaseOffset
                    - side * shard.Size * ScreenBreakFinisherTuning.ShardHalfWidth;
                Color fill =
                    (
                        shard.Foreground
                            ? ScreenBreakFinisherTuning.ForegroundFill
                            : ScreenBreakFinisherTuning.MidgroundFill
                    ) * fade;
                Color rim =
                    (
                        shard.Foreground
                            ? ScreenBreakFinisherTuning.ForegroundRim
                            : ScreenBreakFinisherTuning.MidgroundRim
                    ) * fade;
                DrawFacet(batch, tip, left, right, fill, rim);
            }
        }
    }

    private static void DrawFacet(
        SpriteBatch batch,
        Vector2 tip,
        Vector2 left,
        Vector2 right,
        Color fill,
        Color rim
    )
    {
        for (int i = 0; i < ScreenBreakFinisherTuning.ShardFillLines; i++)
        {
            float t = i / (float)ScreenBreakFinisherTuning.ShardFillLines;
            Weep2DPrimitives.DrawLine(
                batch,
                Vector2.Lerp(tip, left, t),
                Vector2.Lerp(tip, right, t),
                fill,
                ScreenBreakFinisherTuning.ShardRimWidth
            );
        }
        DrawGlassEdge(batch, tip, left, right, rim);
        DrawGlassEdge(batch, left, right, tip, rim);
        DrawGlassEdge(batch, right, tip, left, rim);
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
        float aspect = MathF.Max(size.X / size.Y, 0.001f);
        float coverScale = ComputeCoverScale(size);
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
