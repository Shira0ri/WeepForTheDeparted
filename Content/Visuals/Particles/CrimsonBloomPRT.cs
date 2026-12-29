using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Visuals.Particles;

public sealed class CrimsonBloomPrt : WeepParticle
{
    private static readonly Color DefaultBloom = new(255, 30, 50);

    public CrimsonBloomPrt Configure(int lifetime, Color color)
    {
        Lifetime = lifetime;
        BaseColor = color;
        Color = color;
        return this;
    }

    public override void OnSpawn()
    {
        Blend = ChrysosParticleBlend.AlphaBlend;
        Layer = ChrysosParticleLayer.Foreground;
        Lifetime = 36;
        BaseColor = DefaultBloom;
    }

    internal override void OnConfigured()
    {
        BaseColor = (Color != default && Color != Color.White) ? Color : DefaultBloom;
        Color = BaseColor;
    }

    public override void Update()
    {
        Velocity *= 0.90f;
        base.Update();
    }

    public override void Draw(SpriteBatch sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        Texture2D? tex = WeepParticleAssetCache.CrimsonFlowerBloom;
        if (tex == null)
            return;

        float t = Progress;
        float progress = ChrysosEasing.QuadOut(t);
        float curScale = Scale * MathHelper.Lerp(0.35f, 1.25f, progress);
        Vector2 origin = tex.Size() * 0.5f;
        Vector2 drawPos = Position - Main.screenPosition;
        float alpha = 1f - MathHelper.Clamp((t - 0.45f) / 0.55f, 0f, 1f);

        Effect? shader = ShaderLoader.FlowerBloomShader;
        if (shader is { IsDisposed: false })
        {
            using var scope = WeepSpriteBatchScope.Begin(
                sb,
                SpriteSortMode.Immediate,
                ChrysosRenderState.PremultipliedAdditive,
                effect: shader
            );
            if (!scope.IsValid)
                return;
            shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
            shader.Parameters["uProgress"]?.SetValue(t);
            shader
                .Parameters["uBloomColor"]
                ?.SetValue(new Vector3(BaseColor.R / 255f, BaseColor.G / 255f, BaseColor.B / 255f));
            sb.Draw(
                tex,
                drawPos,
                null,
                Color.White * alpha,
                Rotation + progress * 0.25f,
                origin,
                curScale,
                SpriteEffects.None,
                0f
            );
            return;
        }

        sb.Draw(
            tex,
            drawPos,
            null,
            BaseColor * alpha,
            Rotation + progress * 0.25f,
            origin,
            curScale,
            SpriteEffects.None,
            0f
        );
    }
}
