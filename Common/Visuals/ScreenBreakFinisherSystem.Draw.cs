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
            DrawForeground(batch, focus * size, size);
    }

    private static void DrawAfterShards(GameTime time)
    {
        if (!HasAnyDrawable() || !aftermath)
            return;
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
            DrawForeground(batch, focus * size, size);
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
            fast
        );
    }

    internal static ChrysosScreenFractureParams CreateFractureSettings(
        Vector2 focal,
        Matrix transform,
        bool isFast
    )
    {
        var origin = Vector2.Transform(focal, transform);
        var direction = Vector2.TransformNormal(
            new Vector2(
                MathF.Cos(MathHelper.ToRadians(ScreenBreakFinisherTuning.SlashAngleDegrees)),
                MathF.Sin(MathHelper.ToRadians(ScreenBreakFinisherTuning.SlashAngleDegrees))
            ),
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
        Texture2D cracks = ModContent
            .Request<Texture2D>("WeepForTheDeparted/Assets/Textures/ScreenBreakCracks")
            .Value;
        Texture2D voronoi = ModContent
            .Request<Texture2D>("WeepForTheDeparted/Assets/Textures/ScreenBreakVoronoi")
            .Value;
        Texture2D smoke = ModContent
            .Request<Texture2D>("WeepForTheDeparted/Assets/Textures/ScreenBreakSmoke")
            .Value;
        SetParameters(effect, focus, size);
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
            device.Textures[1] = voronoi;
            device.Textures[2] = smoke;
            device.SamplerStates[1] = SamplerState.LinearClamp;
            device.SamplerStates[2] = SamplerState.LinearWrap;
            batch.Draw(cracks, new Rectangle(0, 0, (int)size.X, (int)size.Y), Color.White);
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

    private static void DrawForeground(SpriteBatch batch, Vector2 focus, Vector2 size)
    {
        if (!aftermath && progress < ScreenBreakFinisherTuning.CrimsonStart)
        {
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
                var settings = CreateFractureSettings();
                ChrysosScreenFractureSystem.DrawPreviewCracks(
                    batch,
                    settings,
                    (int)size.X,
                    (int)size.Y,
                    MathHelper.Clamp(progress / ScreenBreakFinisherTuning.CrimsonStart, 0f, 1f),
                    ScreenBreakFinisherTuning.PreviewGlow,
                    ScreenBreakFinisherTuning.PreviewCore,
                    size.Y * ScreenBreakFinisherTuning.PreviewInnerRadiusScale
                );
                if (progress >= ScreenBreakFinisherTuning.CollapseStart)
                    DrawCollapse(batch, focus, size);
            }
            finally
            {
                batch.End();
            }
            return;
        }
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

    private static void DrawCollapse(SpriteBatch batch, Vector2 focus, Vector2 size)
    {
        float t =
            (progress - ScreenBreakFinisherTuning.CollapseStart)
            / (ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CollapseStart);
        float cubic = t * t * t;
        float radius = size.Y * ScreenBreakFinisherTuning.RingRadiusScale * (1f - cubic);
        Weep2DPrimitives.DrawCircle(
            batch,
            focus,
            radius,
            ScreenBreakFinisherTuning.Ring,
            ScreenBreakFinisherTuning.RingWidth,
            ScreenBreakFinisherTuning.RingSegments
        );
        for (int i = 0; i < ScreenBreakFinisherTuning.CollapseSpokes; i++)
        {
            float angle = MathHelper.TwoPi * i / ScreenBreakFinisherTuning.CollapseSpokes;
            Vector2 end = focus + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            Weep2DPrimitives.DrawLine(
                batch,
                focus,
                end,
                ScreenBreakFinisherTuning.Spoke * t,
                ScreenBreakFinisherTuning.SpokeWidth
            );
        }
        Weep2DPrimitives.DrawFilledCircle(
            batch,
            focus,
            ScreenBreakFinisherTuning.SingularityRadius * cubic,
            Color.White * cubic
        );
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
}
