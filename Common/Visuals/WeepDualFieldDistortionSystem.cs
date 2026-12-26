using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Visuals;

[Autoload(Side = ModSide.Client)]
public sealed class WeepDualFieldDistortionSystem : ModSystem
{
    public override void PostUpdateEverything()
    {
        if (Main.dedServ || Main.gameMenu)
            return;
        bool queued = QueueScreenBreak();
        foreach (Projectile projectile in Main.ActiveProjectiles)
            queued |= QueueProjectile(projectile);
        if (queued)
            QueueExclusions();
    }

    private static bool QueueProjectile(Projectile projectile)
    {
        float radius;
        switch (projectile.ModProjectile)
        {
            case BloodLotusShockwave:
                radius = projectile.width * WeepDistortionTuning.Half;
                break;
            default:
                return false;
        }
        return QueueRing(projectile.Center, radius);
    }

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

        center = new Vector2(screenWidth * 0.5f, screenHeight * 0.5f);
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
        ChrysosDualFieldDistortionSystem.EnqueueDistortion(batch =>
            DrawRing(batch, center, radius, thickness, strength)
        );
        return true;
    }

    private static bool QueueRing(Vector2 world, float radius)
    {
        if (!WeepVolumetricMist.IsValidCircle(world, radius))
            return false;
        ChrysosDualFieldDistortionSystem.EnqueueDistortion(batch =>
            DrawWorldRing(batch, world, radius, WeepDistortionTuning.Strength)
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
        foreach (Projectile projectile in Main.ActiveProjectiles)
        {
            if (projectile.ModProjectile is not SlashedDreamUltimate ultimate)
                continue;
            Vector2 position = Ult3DProjection.Project(
                ultimate.PlayerPos3D,
                ultimate.SafeFrameOrigin,
                ultimate.LockedFacingDir,
                out _
            );
            QueueDisc(position, WeepDistortionTuning.UltimateRadius);
        }
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
                || knot.CrimsonKnotStacks <= 0
            )
                continue;
            Vector2 marker = CrimsonKnotGlobalNpc.ComputeKnotWorldPosition(npc, out _);
            QueueDisc(marker, WeepDistortionTuning.KnotRadius);
        }
    }

    private static void QueueDisc(Vector2 world, float radius)
    {
        if (!WeepVolumetricMist.IsValidCircle(world, radius))
            return;
        ChrysosDualFieldDistortionSystem.EnqueueExclusion(batch =>
            DrawWorldDisc(batch, world, radius)
        );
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
