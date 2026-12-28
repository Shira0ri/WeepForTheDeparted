using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals;

internal static class NaughtCloneOverlayRenderer
{
    internal static void DrawSyncCrossSlashShaderEffects(
        int syncCrossSlashTimer,
        int syncCrossSlashDuration,
        Vector2 start,
        Vector2 end,
        Vector2 targetCenter,
        bool emitRuptureFlash,
        float seed
    )
    {
        Effect? fx = ShaderLoader.SyncCrossSlashShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.SlashBrush01, out Texture2D? brush)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return;

        float progress =
            1f - MathHelper.Clamp(syncCrossSlashTimer / (float)syncCrossSlashDuration, 0f, 1f);
        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uBrushTex"]?.SetValue(brush);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
        fx.Parameters["uSeed"]?.SetValue(seed);
        fx.Parameters["uColHot"]?.SetValue(new Vector3(1.0f, 0.94f, 0.98f));
        fx.Parameters["uColBright"]?.SetValue(new Vector3(0.96f, 0.14f, 0.34f));
        fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.54f, 0.05f, 0.68f));
        fx.Parameters["uColDark"]?.SetValue(new Vector3(0.10f, 0.01f, 0.14f));
        fx.Parameters["uProgress"]?.SetValue(progress);
        fx.Parameters["uFlash"]?.SetValue(MathF.Max(0f, 1f - progress * 3.5f));

        DrawSyncCrossSlashSpan(scope.Device, fx, start, end);

        if (emitRuptureFlash)
        {
            fx.Parameters["uMode"]?.SetValue(2f);
            fx.Parameters["uOpacity"]?.SetValue(0.95f);
            WeepRenderScope.DrawCenteredQuad(scope.Device, fx, targetCenter, 175f, 175f);
        }
    }

    internal static void DrawPuppetString(
        Vector2 startScreen,
        Vector2 endScreen,
        float worldDist,
        int tetherStack,
        float visibility,
        int stringIndex
    )
    {
        if (visibility <= 0.01f || worldDist < 2f)
            return;

        float stackProgress = MathHelper.Clamp((tetherStack - 1f) / 3f, 0f, 1f);
        float tension = MathHelper.Clamp(
            (worldDist - WeepBalance.MarionetteSlackRadius)
                / (WeepBalance.MarionetteTetherRange - WeepBalance.MarionetteSlackRadius),
            0f,
            1f
        );

        Color glowColor =
            Color.Lerp(new Color(180, 12, 42), new Color(245, 28, 65), stackProgress)
            * (visibility * (0.34f + 0.36f * stackProgress + 0.15f * tension));
        Color coreColor =
            Color.Lerp(
                new Color(238, 26, 56),
                new Color(255, 175, 195),
                stackProgress * 0.65f + tension * 0.35f
            ) * (visibility * (0.68f + 0.27f * stackProgress));

        float coreWidth = 1.15f + 0.35f * (tetherStack - 1);
        float glowWidth = 3.5f + 1.4f * (tetherStack - 1) + 1.2f * tension;

        Vector2 diff = endScreen - startScreen;
        Vector2 dir = diff / worldDist;
        var perp = new Vector2(-dir.Y, dir.X);

        float sag = 10f * (1f - tension);
        float pulse =
            tension > 0.05f
                ? MathF.Sin(Main.GlobalTimeWrappedHourly * 34f + stringIndex * 2.1f)
                    * (1.5f * tension * (0.5f + 0.5f * stackProgress))
                : 0f;

        const int segments = 8;
        Vector2 prev = startScreen;
        for (int s = 1; s <= segments; s++)
        {
            float u = s / (float)segments;
            float arc = MathF.Sin(u * MathHelper.Pi);
            var pt = Vector2.Lerp(startScreen, endScreen, u);
            pt.Y += sag * arc;
            pt += perp * (pulse * MathF.Sin(u * MathHelper.TwoPi));

            Weep2DPrimitives.DrawGlowLine(
                Main.spriteBatch,
                prev,
                pt,
                coreColor,
                glowColor,
                coreWidth,
                glowWidth
            );
            prev = pt;
        }
    }

    internal static void DrawCrucibleAuraRing(
        SpriteBatch sb,
        Vector2 center,
        float visibility,
        int overlapMax,
        bool hasBurningTarget
    )
    {
        if (visibility <= 0.01f)
            return;

        int clampedOverlap = Math.Clamp(overlapMax, 0, WeepBalance.MaxCrucibleClones);
        float heatRatio = MathHelper.Clamp(
            clampedOverlap / (float)WeepBalance.MaxCrucibleClones,
            0f,
            1f
        );
        float pulse =
            0.5f
            + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (hasBurningTarget ? 6.5f : 3.2f));

        Color coolViolet = WeepPalette.NihilityViolet;
        var moltenMagenta = new Color(225, 45, 175);
        Color searingScarlet = WeepPalette.AcheronScarlet;

        Color baseCol =
            heatRatio <= 0.4f
                ? Color.Lerp(coolViolet, moltenMagenta, heatRatio / 0.4f)
                : Color.Lerp(moltenMagenta, searingScarlet, (heatRatio - 0.4f) / 0.6f);

        if (hasBurningTarget)
            baseCol = Color.Lerp(baseCol, searingScarlet, 0.25f + 0.15f * pulse);

        float glowAlpha =
            visibility * (0.14f + 0.14f * heatRatio + (hasBurningTarget ? 0.06f * pulse : 0f));
        float coreAlpha =
            visibility * (0.42f + 0.32f * heatRatio + (hasBurningTarget ? 0.12f * pulse : 0f));
        float coreWidth = 1.6f + 0.85f * heatRatio;
        float glowWidth = 5.0f + 2.8f * heatRatio;
        float radius = WeepBalance.CrucibleRadius;

        Weep2DPrimitives.DrawCircle(sb, center, radius, baseCol * glowAlpha, glowWidth, 64);
        Weep2DPrimitives.DrawCircle(
            sb,
            center,
            radius,
            Color.Lerp(baseCol, Color.White, 0.22f) * coreAlpha,
            coreWidth,
            64
        );

        if (clampedOverlap > 0)
        {
            float innerRadius = radius - 10f + 3.5f * pulse;
            Weep2DPrimitives.DrawCircle(
                sb,
                center,
                innerRadius,
                baseCol * (visibility * (0.18f + 0.18f * heatRatio)),
                1.25f,
                56
            );
        }

        DrawCrucibleRuneTicks(sb, center, visibility, clampedOverlap, heatRatio, baseCol, radius);
    }

    private static void DrawSyncCrossSlashSpan(
        GraphicsDevice device,
        Effect fx,
        Vector2 start,
        Vector2 end
    )
    {
        Vector2 span = end - start;
        float len = span.Length();
        if (len <= 4f)
            return;

        Vector2 dir = span / len;
        var perp = new Vector2(-dir.Y, dir.X);

        fx.Parameters["uMode"]?.SetValue(1f);
        fx.Parameters["uOpacity"]?.SetValue(0.75f);
        WeepRenderScope.DrawSpanQuad(device, fx, start, end, perp * 26f);

        fx.Parameters["uMode"]?.SetValue(0f);
        fx.Parameters["uOpacity"]?.SetValue(1.0f);
        WeepRenderScope.DrawSpanQuad(device, fx, start - dir * 30f, end + dir * 30f, perp * 34f);
    }

    private static void DrawCrucibleRuneTicks(
        SpriteBatch sb,
        Vector2 center,
        float visibility,
        int clampedOverlap,
        float heatRatio,
        Color baseCol,
        float radius
    )
    {
        int tickCount = 4 + clampedOverlap * 2;
        float rotSpeed = 0.45f + 0.35f * heatRatio;
        float baseRot = Main.GlobalTimeWrappedHourly * rotSpeed;
        Color tickGlow = baseCol * (visibility * (0.28f + 0.32f * heatRatio));
        Color tickCore =
            Color.Lerp(baseCol, WeepPalette.HotWhite, 0.45f)
            * (visibility * (0.55f + 0.35f * heatRatio));
        for (int i = 0; i < tickCount; i++)
        {
            float ang = baseRot + MathHelper.TwoPi * i / tickCount;
            Vector2 dir = ang.ToRotationVector2();
            Vector2 p0 = center + dir * (radius - 7f);
            Vector2 p1 = center + dir * (radius + 7f);
            Weep2DPrimitives.DrawGlowLine(sb, p0, p1, tickCore, tickGlow, 1.5f, 4.0f);
        }
    }
}
