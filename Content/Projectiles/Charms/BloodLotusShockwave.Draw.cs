using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles.Charms;

public partial class BloodLotusShockwave
{
    private static Asset<Texture2D>? cachedLotusAsset;

    public override void Load()
    {
        if (!Main.dedServ)
            cachedLotusAsset = ModContent.Request<Texture2D>(Texture);
    }

    public override void Unload()
    {
        cachedLotusAsset = null;
        ResetGlobalHitCooldowns();
    }

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ)
            return false;

        float progress = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
        if (progress >= 0.995f)
            return false;

        Vector2 worldCenter = initialized ? anchorCenter : Projectile.Center;
        float intensity = 0.90f + KnotStacks * 0.045f;
        SpriteBatch sb = Main.spriteBatch;

        bool drewShaderShockwave = DrawProceduralShockwaveQuad(
            sb,
            worldCenter,
            progress,
            intensity
        );
        DrawHighResLotusBloom(sb, worldCenter - Main.screenPosition, progress);

        if (!drewShaderShockwave)
        {
            DrawFallbackRing(sb, worldCenter - Main.screenPosition, progress);
        }

        return false;
    }

    private bool DrawProceduralShockwaveQuad(
        SpriteBatch sb,
        Vector2 worldCenter,
        float progress,
        float intensity
    )
    {
        Effect? fx = ShaderLoader.BloodLotusShader;
        if (
            fx is not { IsDisposed: false }
            || !WeepRenderScope.TryGetLoaded(ChrysosShaders.RiftNoise, out Texture2D? noise)
        )
            return false;

        using var scope = WeepPrimitiveScope.Begin(sb);
        if (!scope.IsValid || scope.Device is null)
            return false;

        fx.Parameters["transformMatrix"]?.SetValue(scope.ViewProjection);
        fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
        fx.Parameters["uProgress"]?.SetValue(progress);
        fx.Parameters["uRingNorm"]
            ?.SetValue(MathHelper.Clamp(currentRadius / quadHalfRadius, 0.01f, 0.92f));
        fx.Parameters["uIntensity"]?.SetValue(intensity);
        fx.Parameters["uRotation"]?.SetValue(baseRotation + progress * 0.35f);
        fx.Parameters["uNoiseTex"]?.SetValue(noise);

        WeepRenderScope.DrawCenteredQuad(
            scope.Device,
            fx,
            worldCenter,
            quadHalfRadius,
            quadHalfRadius
        );
        return true;
    }

    private void DrawHighResLotusBloom(SpriteBatch sb, Vector2 screenCenter, float progress)
    {
        if (
            cachedLotusAsset is not { IsLoaded: true, Value: { IsDisposed: false } lotusTex }
            || lotusTex.Width <= 0
        )
            return;

        float fadeIn = MathHelper.Clamp(progress / 0.12f, 0f, 1f);
        float fadeOut = 1f - MathHelper.Clamp((progress - 0.35f) / 0.60f, 0f, 1f);
        float lotusAlpha = fadeIn * fadeOut * 0.88f;
        if (lotusAlpha <= 0.01f)
            return;

        Vector2 origin = lotusTex.Size() * 0.5f;
        float scale = (currentRadius / (lotusTex.Width * 0.5f)) * 0.94f;
        float rot = baseRotation + progress * 0.22f;

        Effect? knotShader = ShaderLoader.CrimsonKnotShader;
        if (knotShader is { IsDisposed: false })
        {
            float flash = progress < 0.25f ? (1f - progress / 0.25f) * 0.45f : 0f;
            ShaderLoader.ConfigureCrimsonKnotShader(
                knotShader,
                0.30f,
                flash,
                KnotVisualPolicy.GlowColor(KnotVisualMode.Red)
            );
        }
        else
        {
            knotShader = null;
        }

        using (
            var scope = WeepSpriteBatchScope.Begin(
                sb,
                knotShader != null ? SpriteSortMode.Immediate : SpriteSortMode.Deferred,
                BlendState.AlphaBlend,
                SamplerState.LinearClamp,
                knotShader
            )
        )
        {
            if (!scope.IsValid)
                return;
            Color tint = Color.White * lotusAlpha;
            sb.Draw(lotusTex, screenCenter, null, tint, rot, origin, scale, SpriteEffects.None, 0f);
        }

        DrawBloomRim(sb, screenCenter, progress, lotusTex, rot, origin, scale);
    }

    private void DrawFallbackRing(SpriteBatch sb, Vector2 screenCenter, float progress)
    {
        float alpha = (1f - progress) * 0.85f;
        if (
            alpha <= 0.01f
            || TextureAssets.MagicPixel
                is not { IsLoaded: true, Value: { IsDisposed: false } pixel }
        )
            return;
        int segments = 72;
        Color ringColor = new Color(238, 26, 56) * alpha;

        for (int i = 0; i < segments; i++)
        {
            float a1 = MathHelper.TwoPi * (i / (float)segments);
            float a2 = MathHelper.TwoPi * ((i + 1) / (float)segments);
            Vector2 p1 = screenCenter + a1.ToRotationVector2() * currentRadius;
            Vector2 p2 = screenCenter + a2.ToRotationVector2() * currentRadius;

            Vector2 diff = p2 - p1;
            sb.Draw(
                pixel,
                p1,
                new Rectangle(0, 0, 1, 1),
                ringColor,
                diff.ToRotation(),
                Vector2.Zero,
                new Vector2(diff.Length(), 4f),
                SpriteEffects.None,
                0f
            );
        }
    }

    private static void DrawBloomRim(
        SpriteBatch sb,
        Vector2 screenCenter,
        float progress,
        Texture2D lotusTex,
        float rot,
        Vector2 origin,
        float scale
    )
    {
        if (progress < 0.65f)
        {
            Effect? bloomShader = ShaderLoader.FlowerBloomShader;
            if (bloomShader is { IsDisposed: false })
            {
                float bloomProgress = MathHelper.Clamp(progress / 0.65f, 0f, 1f);
                float rimAlpha = (1f - bloomProgress) * 0.50f;
                bloomShader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
                bloomShader.Parameters["uProgress"]?.SetValue(bloomProgress);
                bloomShader.Parameters["uBloomColor"]?.SetValue(new Vector3(1f, 0.18f, 0.32f));

                using var scope = WeepSpriteBatchScope.Begin(
                    sb,
                    SpriteSortMode.Immediate,
                    ChrysosRenderState.PremultipliedAdditive,
                    SamplerState.LinearClamp,
                    bloomShader
                );
                if (!scope.IsValid)
                    return;
                sb.Draw(
                    lotusTex,
                    screenCenter,
                    null,
                    Color.White * rimAlpha,
                    rot,
                    origin,
                    scale * 1.02f,
                    SpriteEffects.None,
                    0f
                );
            }
        }
    }
}
