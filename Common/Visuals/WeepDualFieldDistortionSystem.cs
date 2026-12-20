using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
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
            case OctoboltCrossRift rift when rift.IsAnyVisualVisible:
                radius = rift.VisualHalfSize * WeepDistortionTuning.RiftRadiusScale;
                break;
            case NaughtCycleSlash:
                radius = WeepDistortionTuning.SlashRadius;
                break;
            default:
                return false;
        }
        QueueRing(projectile.Center, radius);
        return true;
    }

    private static bool QueueScreenBreak()
    {
        if (!ScreenBreakFinisherSystem.HasAnyDrawable() || ScreenBreakFinisherSystem.InAftermath)
            return false;
        float progress = ScreenBreakFinisherSystem.Progress;
        if (progress <= 0f)
            return false;
        var center = Vector2.Transform(
            ScreenBreakFinisherSystem.FocalWorld - Main.screenPosition,
            Main.GameViewMatrix.TransformationMatrix
        );
        float collapse = MathHelper.Clamp(
            (progress - ScreenBreakFinisherTuning.CollapseStart)
                / (
                    ScreenBreakFinisherTuning.CrimsonStart - ScreenBreakFinisherTuning.CollapseStart
                ),
            0f,
            1f
        );
        float radius =
            Main.screenHeight
            * WeepDistortionTuning.ScreenBreakRadiusScale
            * (1f - collapse * collapse * collapse);
        float strength = WeepDistortionTuning.Strength * progress;
        ChrysosDualFieldDistortionSystem.EnqueueDistortion(batch =>
            DrawRing(batch, center, radius, WeepDistortionTuning.ScreenBreakThickness, strength)
        );
        return true;
    }

    private static void QueueRing(Vector2 world, float radius)
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(world - Main.screenPosition, transform);
        float scale = Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        float screenRadius = radius * scale;
        float thickness = WeepDistortionTuning.RingThickness * scale;
        ChrysosDualFieldDistortionSystem.EnqueueDistortion(batch =>
            DrawRing(batch, center, screenRadius, thickness, WeepDistortionTuning.Strength)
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
        float length = MathHelper.TwoPi * radius / segments + thickness;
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
                TextureAssets.MagicPixel.Value,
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
        var screen = new Rectangle(
            (int)Main.screenPosition.X,
            (int)Main.screenPosition.Y,
            Main.screenWidth,
            Main.screenHeight
        );
        foreach (NPC npc in Main.ActiveNPCs)
        {
            if (
                !npc.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knot)
                || knot.CrimsonKnotStacks <= 0
            )
                continue;
            NPC target = CrimsonKnotGlobalNpc.ResolveIndicatorDrawTarget(
                npc,
                Main.screenPosition,
                screen
            );
            Vector2 marker =
                CrimsonKnotGlobalNpc.ComputeKnotDrawPosition(target, Main.screenPosition, out _)
                + Main.screenPosition;
            QueueDisc(marker, WeepDistortionTuning.KnotRadius);
        }
    }

    private static void QueueDisc(Vector2 world, float radius)
    {
        Matrix transform = Main.GameViewMatrix.TransformationMatrix;
        var center = Vector2.Transform(world - Main.screenPosition, transform);
        float screenRadius = radius * Vector2.TransformNormal(Vector2.UnitY, transform).Length();
        if (
            center.X + screenRadius < 0f
            || center.Y + screenRadius < 0f
            || center.X - screenRadius > Main.screenWidth
            || center.Y - screenRadius > Main.screenHeight
        )
            return;
        ChrysosDualFieldDistortionSystem.EnqueueExclusion(batch =>
            DrawDisc(batch, center, screenRadius)
        );
    }

    private static void DrawDisc(SpriteBatch batch, Vector2 center, float radius)
    {
        int strips = WeepDistortionTuning.RingSegments;
        float height = WeepDistortionTuning.Diameter * radius / strips;
        for (int i = 0; i < strips; i++)
        {
            float y = WeepDistortionTuning.Diameter * (i + WeepDistortionTuning.Half) / strips - 1f;
            float halfWidth = radius * MathF.Sqrt(1f - y * y);
            batch.Draw(
                TextureAssets.MagicPixel.Value,
                new Rectangle(
                    (int)(center.X - halfWidth),
                    (int)(center.Y + y * radius - height * WeepDistortionTuning.Half),
                    (int)(halfWidth * WeepDistortionTuning.Diameter) + 1,
                    (int)height + 1
                ),
                Color.White
            );
        }
    }
}
