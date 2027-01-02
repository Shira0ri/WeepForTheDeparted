using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Visuals.Ult3D;

namespace WeepForTheDeparted.Common.Visuals;

internal static class WeepDualFieldDistortionSystem
{
    internal static void Update()
    {
        if (Main.dedServ || Main.gameMenu)
            return;
        bool queued = QueueScreenBreak();
        queued |= QueuePassingShoreAnomaly();
        foreach (Projectile projectile in Main.ActiveProjectiles)
            queued |= QueueProjectile(projectile);
        if (queued)
            QueueExclusions();
    }

    private static bool QueueProjectile(Projectile projectile) =>
        projectile.ModProjectile is IDistortionEmitter emitter
        && emitter.TryGetDistortionRing(out Vector2 worldCenter, out float radius)
        && QueueRing(worldCenter, radius);

    internal static bool TryBuildScreenBreakRing(
        int screenWidth,
        int screenHeight,
        float progress,
        out Vector2 center,
        out float radius,
        out float thickness,
        out float strength
    )
    {
        center = default;
        radius = 0f;
        thickness = WeepDistortionTuning.ScreenBreakThickness;
        strength = 0f;
        if (
            screenWidth <= 0
            || screenHeight <= 0
            || !float.IsFinite(progress)
            || progress <= 0f
            || !float.IsFinite(thickness)
            || thickness <= 0f
        )
            return false;

        center = ScreenBreakKinetics.GetEpicenterScreenPos(
            new Vector2(screenWidth, screenHeight),
            ScreenBreakFinisherSystem.ActiveFacingDir
        );
        float collapseSpan =
            ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CollapseStart;
        float collapse =
            collapseSpan > 0f
                ? MathHelper.Clamp(
                    (progress - ScreenBreakFinisherTuning.CollapseStart) / collapseSpan,
                    0f,
                    1f
                )
                : 1f;
        radius =
            screenHeight
            * WeepDistortionTuning.ScreenBreakRadiusScale
            * (1f - collapse * collapse * collapse);
        strength = WeepDistortionTuning.Strength * progress;
        return WeepVolumetricMist.IsValidCircle(center, radius)
            && float.IsFinite(strength)
            && strength > 0f;
    }

    internal static bool ShouldQueueScreenBreak(
        bool isMultiplayer,
        bool audienceContainsScreen,
        bool hasDrawable,
        bool inAftermath
    ) => hasDrawable && !inAftermath && (!isMultiplayer || audienceContainsScreen);

    internal static bool QueueScreenBreak()
    {
        bool isMp = Main.netMode == NetmodeID.MultiplayerClient;
        bool inAudience =
            !isMp
            || ScreenBreakFinisherSystem.AudienceContainsScreen(
                new Vector2(Main.screenWidth, Main.screenHeight)
            );
        if (
            !ShouldQueueScreenBreak(
                isMp,
                inAudience,
                ScreenBreakFinisherSystem.HasAnyDrawable(),
                ScreenBreakFinisherSystem.InAftermath
            )
        )
            return false;
        if (
            !TryBuildScreenBreakRing(
                Main.screenWidth,
                Main.screenHeight,
                ScreenBreakFinisherSystem.Progress,
                out Vector2 center,
                out float radius,
                out float thickness,
                out float strength
            )
        )
            return false;
        ChrysosDualFieldDistortion.EnqueueDistortion(batch =>
            DrawRing(batch, center, radius, thickness, strength)
        );
        return true;
    }

    private static bool QueuePassingShoreAnomaly()
    {
        if (
            (WeepClientConfig.Instance?.DomainVfxQuality ?? DomainVfxQuality.Full)
            != DomainVfxQuality.Full
        )
            return false;

        PassingShorePresentation.VisualSnapshot anomaly = PassingShorePresentation.Current;
        if (
            !anomaly.IsVisible
            || anomaly.LensingRadiusPx <= 1f
            || anomaly.LensingStrength <= 0.001f
        )
            return false;

        return QueueRing(
            anomaly.WorldAnchor,
            anomaly.LensingRadiusPx,
            WeepDistortionTuning.Strength * anomaly.LensingStrength
        );
    }

    private static bool QueueRing(Vector2 world, float radius) =>
        QueueRing(world, radius, WeepDistortionTuning.Strength);

    private static bool QueueRing(Vector2 world, float radius, float strength)
    {
        if (
            !WeepVolumetricMist.IsValidCircle(world, radius)
            || !float.IsFinite(strength)
            || strength <= 0f
        )
            return false;
        ChrysosDualFieldDistortion.EnqueueDistortion(batch =>
            DrawWorldRing(batch, world, radius, strength)
        );
        return true;
    }

    private static void DrawWorldRing(
        SpriteBatch batch,
        Vector2 world,
        float radius,
        float strength
    )
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(world - Main.screenPosition, transform);
        float scale = Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        DrawRing(
            batch,
            center,
            radius * scale,
            WeepDistortionTuning.RingThickness * scale,
            strength
        );
    }

    private static void DrawRing(
        SpriteBatch batch,
        Vector2 center,
        float radius,
        float thickness,
        float strength
    )
    {
        int segments = WeepDistortionTuning.RingSegments;
        if (
            segments <= 0
            || !WeepVolumetricMist.IsValidCircle(center, radius)
            || !float.IsFinite(thickness)
            || thickness <= 0f
            || !float.IsFinite(strength)
            || strength <= 0f
            || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel
        )
            return;
        float length = MathHelper.TwoPi * radius / segments + thickness;
        if (!float.IsFinite(length) || length <= 0f)
            return;
        for (int i = 0; i < segments; i++)
        {
            float angle = MathHelper.TwoPi * i / segments;
            Vector2 direction = angle.ToRotationVector2();
            var color = new Color(
                Math.Max(direction.X, 0f) * strength,
                Math.Max(-direction.X, 0f) * strength,
                Math.Max(direction.Y, 0f) * strength,
                Math.Max(-direction.Y, 0f) * strength
            );
            batch.Draw(
                pixel,
                center + direction * radius,
                new Rectangle(0, 0, 1, 1),
                color,
                angle + MathHelper.PiOver2,
                new Vector2(WeepDistortionTuning.Half),
                new Vector2(length, thickness),
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void QueueExclusions()
    {
        Player player = Main.LocalPlayer;
        if (player.active && !player.dead && !player.ghost)
            QueueDisc(player.Center, WeepDistortionTuning.PlayerRadius);
        var scenes = WeepVisualFrameBuckets.ActiveUltScenes;
        for (int i = 0; i < scenes.Count; i++)
        {
            Ult3DScene scene = scenes[i];
            if (!scene.IsActive)
                continue;
            Vector2 position = scene.ProjectPlayerWorld(out _);
            QueueDisc(position, WeepDistortionTuning.UltimateRadius);
        }
        if (WeepVisualHost.Knots is { } knots)
        {
            foreach (NPC npc in Main.ActiveNPCs)
            {
                if (knots.GetKnotStackCount(npc) <= 0)
                    continue;
                Vector2 marker = knots.ComputeKnotWorldPosition(npc, out _);
                QueueDisc(marker, WeepDistortionTuning.KnotRadius);
            }
        }
    }

    private static void QueueDisc(Vector2 world, float radius)
    {
        if (!WeepVolumetricMist.IsValidCircle(world, radius))
            return;
        ChrysosDualFieldDistortion.EnqueueExclusion(batch => DrawWorldDisc(batch, world, radius));
    }

    private static void DrawWorldDisc(SpriteBatch batch, Vector2 world, float radius)
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(world - Main.screenPosition, transform);
        float screenRadius = radius * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        if (!WeepVolumetricMist.IsValidCircle(center, screenRadius))
            return;
        if (
            center.X + screenRadius < 0f
            || center.Y + screenRadius < 0f
            || center.X - screenRadius > Main.screenWidth
            || center.Y - screenRadius > Main.screenHeight
        )
            return;
        DrawDisc(batch, center, screenRadius);
    }

    private static void DrawDisc(SpriteBatch batch, Vector2 center, float radius)
    {
        if (radius <= 0f || TextureAssets.MagicPixel?.Value is not { IsDisposed: false } pixel)
            return;
        Weep2DPrimitives.DrawStripDisc(
            batch,
            pixel,
            center,
            radius,
            WeepDistortionTuning.RingSegments,
            alphaFade: false
        );
    }
}
