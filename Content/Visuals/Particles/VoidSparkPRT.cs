using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Visuals.Particles;

public sealed class VoidSparkPrt : WeepParticle
{
    private float lengthMult = 1f;

    public VoidSparkPrt Configure(int lifetime, Color color, float length = 1f)
    {
        Lifetime = lifetime;
        BaseColor = color;
        Color = color;
        lengthMult = length;
        return this;
    }

    public override void Reset()
    {
        base.Reset();
        lengthMult = 1f;
    }

    public override void OnSpawn()
    {
        Blend = ChrysosParticleBlend.Additive;
        Layer = ChrysosParticleLayer.Foreground;
        Lifetime = Main.rand.Next(14, 26);
        lengthMult = 1f;
    }

    internal override void OnConfigured()
    {
        BaseColor = Color;
        if (BaseColor == default)
            BaseColor = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
        Color = BaseColor;
        if (Velocity.LengthSquared() > 0.0001f)
            Rotation = Velocity.ToRotation();
    }

    public override void Update()
    {
        Velocity *= 0.92f;
        if (Velocity.LengthSquared() > 1e-6f)
            Rotation = Velocity.ToRotation();
        base.Update();

        Color baseCol = BaseColor == default ? Color : BaseColor;
        Color = Color.Lerp(baseCol, Color.Transparent, ChrysosEasing.QuadIn(Progress));
    }

    public override void Draw(SpriteBatch sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        if (!WeepRenderScope.TryGetLoaded(ChrysosShaders.SoftBloomOrb, out Texture2D? tex))
            return;

        Vector2 origin = tex.Size() * 0.5f;
        Vector2 drawPos = Position - Main.screenPosition;

        float speed = Velocity.Length();
        float stretch = 1f + speed * 0.35f * lengthMult;
        float sizeNorm = 512f / Math.Max(1, tex.Width);
        Vector2 scale = new Vector2(stretch, 0.35f) * (Scale * 0.08f * sizeNorm);

        // Outer luminous spark trail
        sb.Draw(
            tex,
            drawPos,
            null,
            Color * 0.75f,
            Rotation,
            origin,
            scale * 1.4f,
            SpriteEffects.None,
            0f
        );

        // Inner bright core
        sb.Draw(
            tex,
            drawPos,
            null,
            Color.White * (Color.A / 255f),
            Rotation,
            origin,
            scale * 0.7f,
            SpriteEffects.None,
            0f
        );
    }
}
