using System;
using ChrysosLib.Rendering;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class ScreenBreakFinisherSystem
{
    private static Effect? cachedEffect;
    private static EffectParameter? focalParameter,
        screenParameter,
        phaseParameter,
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
    )
    {
        if (
            !float.IsFinite(focal.X)
            || !float.IsFinite(focal.Y)
            || screenSize.X <= 0f
            || screenSize.Y <= 0f
        )
            return new Vector2(ScreenBreakFinisherTuning.FocalFallback);
        Vector2 projected = Vector2.Transform(focal - viewOrigin, transform) / screenSize;
        if (!float.IsFinite(projected.X) || !float.IsFinite(projected.Y))
            return new Vector2(ScreenBreakFinisherTuning.FocalFallback);
        return Vector2.Clamp(
            projected,
            new Vector2(ScreenBreakFinisherTuning.FocalMin),
            new Vector2(ScreenBreakFinisherTuning.FocalMax)
        );
    }

    internal static void DrawAfterDust(SpriteBatch batch, GraphicsDevice device)
    {
        if (!HasAnyDrawable() || aftermath)
            return;
        ValidateSnapshotCoverage();
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        if (effect == null)
            return;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (size.X <= 0f || size.Y <= 0f)
            return;
        Vector2 focus = ClampFocal(
            focalWorld,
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
        if (!aftermath)
        {
            if (!endCaptureRan)
            {
                DrawAfterDust(Main.spriteBatch, Main.graphics.GraphicsDevice);
                if (
                    progress >= ScreenBreakFinisherTuning.CraterStart
                    && progress < ScreenBreakFinisherTuning.CrimsonStart
                    && (
                        Main.netMode != NetmodeID.MultiplayerClient
                        || AudienceContainsScreen(new Vector2(Main.screenWidth, Main.screenHeight))
                    )
                )
                    shardRenderer?.DrawDirect(
                        ScreenBreakFinisherTuning.HdrEncodeScale,
                        CreateShardClipTransform(new Vector2(Main.screenWidth, Main.screenHeight))
                    );
            }
            return;
        }
        ValidateSnapshotCoverage();
        Effect? effect = ShaderLoader.ScreenBreakFinisherShader;
        Vector2 size = new(Main.screenWidth, Main.screenHeight);
        if (effect == null || size.X <= 0f || size.Y <= 0f)
            return;
        Vector2 focus = ClampFocal(
            focalWorld,
            Main.screenPosition,
            size,
            Main.GameViewMatrix.TransformationMatrix
        );
        SpriteBatch batch = Main.spriteBatch;
        if (Main.netMode != NetmodeID.MultiplayerClient || AudienceContainsScreen(size))
            DrawForeground(batch);
        DrawShader(batch, Main.graphics.GraphicsDevice, effect, focus, size);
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
            focalWorld - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix,
            fast,
            seamAngle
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

    private static bool AudienceContainsScreen(Vector2 size)
    {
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
        focalParameter = effect.Parameters["uFocal"];
        screenParameter = effect.Parameters["uScreenSize"];
        phaseParameter = effect.Parameters["uPhase"];
        progressParameter = effect.Parameters["uProgress"];
        timeParameter = effect.Parameters["uTime"];
        softenParameter = effect.Parameters["uSoften"];
        audienceParameter = effect.Parameters["uAudienceActive"];
        audienceCenterParameter = effect.Parameters["uAudienceCenter"];
        audienceRadiusParameter = effect.Parameters["uAudienceRadius"];
    }

    private static void SetParameters(Effect effect, Vector2 focus, Vector2 size)
    {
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
        focalParameter?.SetValue(focus);
        screenParameter?.SetValue(size);
        phaseParameter?.SetValue(aftermath ? 1f : 0f);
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
        string primaryName = "ScreenBreakCavity";
        if (aftermath)
            primaryName = "ScreenBreakVortex";
        else if (progress >= ScreenBreakFinisherTuning.CrimsonStart)
            primaryName = "ScreenBreakImpactAtlas";
        string secondaryName = aftermath ? "ScreenBreakSmoke" : "ScreenBreakCracks";
        Texture2D primary = ModContent
            .Request<Texture2D>($"WeepForTheDeparted/Assets/Textures/{primaryName}")
            .Value;
        Texture2D secondary = ModContent
            .Request<Texture2D>($"WeepForTheDeparted/Assets/Textures/{secondaryName}")
            .Value;
        SetParameters(effect, focus, size);
        string techniqueName = "Technique1";
        if (aftermath)
            techniqueName = "Aftermath";
        else if (progress >= ScreenBreakFinisherTuning.CrimsonStart)
            techniqueName = "ImpactAtlas";
        effect.CurrentTechnique = effect.Techniques[techniqueName];
        batch.Begin(
            SpriteSortMode.Immediate,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            effect,
            Matrix.Identity
        );
        try
        {
            device.Textures[1] = secondary;
            device.Textures[2] = DomainBreakMask;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            device.SamplerStates[2] = SamplerState.PointClamp;
            batch.Draw(primary, new Rectangle(0, 0, (int)size.X, (int)size.Y), Color.White);
        }
        finally
        {
            batch.End();
            for (int i = 1; i <= 3; i++)
            {
                device.Textures[i] = null;
                device.SamplerStates[i] = SamplerState.LinearClamp;
            }
        }
    }

    private static void DrawForeground(SpriteBatch batch)
    {
        if (!aftermath || ChrysosScreenFractureSystem.HasSnapshotFor(snapshotHandle))
            return;
        batch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            SamplerState.LinearClamp,
            DepthStencilState.None,
            RasterizerState.CullNone,
            null,
            Matrix.Identity
        );
        try
        {
            DrawShards(batch);
        }
        finally
        {
            batch.End();
        }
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
                var center = Vector2.Transform(
                    shard.Position - Main.screenPosition,
                    Main.GameViewMatrix.TransformationMatrix
                );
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
        Weep2DPrimitives.DrawLine(batch, tip, left, rim, ScreenBreakFinisherTuning.ShardRimWidth);
        Weep2DPrimitives.DrawLine(batch, left, right, rim, ScreenBreakFinisherTuning.ShardRimWidth);
        Weep2DPrimitives.DrawLine(batch, right, tip, rim, ScreenBreakFinisherTuning.ShardRimWidth);
    }

    private static void DrawFallbackAfterCapture(
        GraphicsDevice device,
        RenderTarget2D? finalTexture
    )
    {
        device.SetRenderTarget(finalTexture);
        DrawAfterDust(Main.spriteBatch, device);
        if (
            progress >= ScreenBreakFinisherTuning.CraterStart
            && (
                Main.netMode != NetmodeID.MultiplayerClient
                || AudienceContainsScreen(new Vector2(Main.screenWidth, Main.screenHeight))
            )
        )
            shardRenderer?.DrawDirect(
                ScreenBreakFinisherTuning.HdrEncodeScale,
                CreateShardClipTransform(new Vector2(Main.screenWidth, Main.screenHeight))
            );
    }

    private static bool CopyGrabFallback(GraphicsDevice device, RenderTarget2D? finalTexture)
    {
        CopyToTarget(device, origRt!, finalTexture);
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

    private static bool CaptureResourcesReady(Effect effect, bool preparedOffscreen)
    {
        if (
            effect.Techniques["RefractAndCavity"] is null
            || effect.Techniques["TrenchesAndBase"] is null
            || effect.Techniques["CracksAndFilmic"] is null
            || (preparedOffscreen && effect.Techniques["CompositeShards"] is null)
        )
            return false;
        _ = LoadTexture("ScreenBreakCavity");
        _ = LoadTexture("ScreenBreakInnerPanes");
        _ = LoadTexture("ScreenBreakOuterWarp");
        _ = LoadTexture("ScreenBreakOuterShade");
        _ = LoadTexture("ScreenBreakSnap1Emit");
        _ = LoadTexture(
            progress < ScreenBreakFinisherTuning.CraterStart
                ? "ScreenBreakMasks"
                : "ScreenBreakOuterTrench"
        );
        _ = LoadTexture("ScreenBreakCracks");
        if (
            preparedOffscreen
            && (shardRenderer?.ShardTexture is null || shardRenderer.BloomTexture is null)
        )
            return false;
        return true;
    }
}
