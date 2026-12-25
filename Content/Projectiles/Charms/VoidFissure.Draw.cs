using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class VoidFissure
{
    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        Vector2 drawCenter = initialized ? anchorCenter : Projectile.Center;

        float openIn = age == 0 ? 0.24f : MathHelper.Clamp(age / 18f, 0f, 1f);
        openIn = openIn * openIn * (3f - 2f * openIn);
        float closeOut = MathHelper.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
        float openScale = openIn * closeOut;
        float fade = (age == 0 ? 0.6f : MathHelper.Clamp(age / 10f, 0f, 1f)) * closeOut;

        if (openScale <= 0.01f || fade <= 0.01f)
            return false;

        SpriteBatch sb = Main.spriteBatch;
        float damageRadius = WeepBalance.Active.VoidHorizonRadiusPx;
        float quadHalfSize = damageRadius * QuadToRadiusRatio;

        if (!DrawPortalShaderQuad(sb, drawCenter, openScale, fade, quadHalfSize))
        {
            Vector2 screenCenter = drawCenter - Main.screenPosition;
            Weep2DPrimitives.DrawCircle(
                sb,
                screenCenter,
                damageRadius * openScale,
                new Color(185, 45, 255) * (0.65f * fade),
                2.5f
            );
            Weep2DPrimitives.DrawCircle(
                sb,
                screenCenter,
                damageRadius * 0.65f * openScale,
                new Color(238, 26, 56) * (0.8f * fade),
                2f
            );
        }

        return false;
    }

    private bool DrawPortalShaderQuad(
        SpriteBatch sb,
        Vector2 worldCenter,
        float openScale,
        float fade,
        float quadHalfSize
    )
    {
        Effect? fx = ShaderLoader.VoidHorizonShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaderLoader.RiftNoise, out Texture2D? noise)
        )
            return false;

        using var scope = WeepPrimitiveScope.Begin(sb);
        if (!scope.IsValid || scope.Device is null)
            return false;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uOpen"]?.SetValue(openScale);
        fx.Parameters["uFade"]?.SetValue(fade);
        fx.Parameters["uAspect"]?.SetValue(0.78f);
        fx.Parameters["uSeed"]?.SetValue(portalSeed);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);

        WeepRenderScope.DrawCenteredQuad(
            scope.Device,
            fx,
            worldCenter,
            quadHalfSize,
            quadHalfSize,
            portalRotation
        );
        return true;
    }
}
