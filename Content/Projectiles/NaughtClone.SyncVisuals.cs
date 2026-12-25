using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
    private void DrawSyncCrossSlashShaderEffects()
    {
        Effect? fx = ShaderLoader.SyncCrossSlashShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.SlashBrush01, out Texture2D? brush)
            || !WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.RiftNoise, out Texture2D? noise)
        )
            return;

        float progress =
            1f - MathHelper.Clamp(syncCrossSlashTimer / (float)SyncCrossSlashDuration, 0f, 1f);
        using var scope = WeepPrimitiveScope.Begin(Main.spriteBatch);
        if (!scope.IsValid || scope.Device is null)
            return;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uBrushTex"]?.SetValue(brush);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);
        fx.Parameters["uSeed"]?.SetValue(syncShaderSeed);
        fx.Parameters["uColHot"]?.SetValue(new Vector3(1.0f, 0.94f, 0.98f));
        fx.Parameters["uColBright"]?.SetValue(new Vector3(0.96f, 0.14f, 0.34f));
        fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.54f, 0.05f, 0.68f));
        fx.Parameters["uColDark"]?.SetValue(new Vector3(0.10f, 0.01f, 0.14f));
        fx.Parameters["uProgress"]?.SetValue(progress);
        fx.Parameters["uFlash"]?.SetValue(MathF.Max(0f, 1f - progress * 3.5f));

        DrawSyncCrossSlashSpan(scope.Device, fx);

        if (syncEmitRuptureFlash)
        {
            fx.Parameters["uMode"]?.SetValue(2f);
            fx.Parameters["uOpacity"]?.SetValue(0.95f);
            WeepRenderScope.DrawCenteredQuad(
                scope.Device,
                fx,
                syncCrossSlashTargetCenter,
                175f,
                175f
            );
        }
    }

    private void DrawSyncCrossSlashSpan(GraphicsDevice device, Effect fx)
    {
        Vector2 span = syncCrossSlashEnd - syncCrossSlashStart;
        float len = span.Length();
        if (len > 4f)
        {
            Vector2 dir = span / len;
            var perp = new Vector2(-dir.Y, dir.X);

            fx.Parameters["uMode"]?.SetValue(1f);
            fx.Parameters["uOpacity"]?.SetValue(0.75f);
            WeepRenderScope.DrawSpanQuad(
                device,
                fx,
                syncCrossSlashStart,
                syncCrossSlashEnd,
                perp * 26f
            );

            fx.Parameters["uMode"]?.SetValue(0f);
            fx.Parameters["uOpacity"]?.SetValue(1.0f);
            WeepRenderScope.DrawSpanQuad(
                device,
                fx,
                syncCrossSlashStart - dir * 30f,
                syncCrossSlashEnd + dir * 30f,
                perp * 34f
            );
        }
    }
}
