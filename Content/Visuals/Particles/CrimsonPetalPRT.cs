using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Content.Visuals.Particles;

/// <summary>
/// Aerodynamic tumbling crimson blossom petal with damped sway and translucent shimmer.
/// </summary>
public sealed class CrimsonPetalPrt : WeepParticle
{
    private static readonly Color DefaultTint = new(245, 30, 55, 230);

    private float rollAngle;
    private float rollSpeed;
    private float yawSpeed;
    private float swaySign;
    private float terminalFall;

    public CrimsonPetalPrt Configure(int lifetime, Color color, float fall = 0.55f)
    {
        Lifetime = lifetime;
        BaseColor = color;
        Color = color;
        terminalFall = fall;
        return this;
    }

    public override void Reset()
    {
        base.Reset();
        rollAngle = 0f;
        rollSpeed = 0f;
        yawSpeed = 0f;
        swaySign = 0f;
        terminalFall = 0.55f;
    }

    public override void OnSpawn()
    {
        Blend = ChrysosParticleBlend.AlphaBlend;
        Layer = ChrysosParticleLayer.Foreground;
        Lifetime = Main.rand.Next(90, 160);

        rollAngle = Main.rand.NextFloat(MathHelper.TwoPi);
        rollSpeed = Main.rand.NextFloat(0.08f, 0.16f);
        yawSpeed = Main.rand.NextFloat(0.02f, 0.06f) * (Main.rand.NextBool() ? 1f : -1f);
        swaySign = Main.rand.NextBool() ? 1f : -1f;
        terminalFall = Main.rand.NextFloat(0.4f, 0.8f);
    }

    internal override void OnConfigured()
    {
        BaseColor = Color == default ? DefaultTint : Color;
        Color = BaseColor;
    }

    public override void Update()
    {
        rollAngle += rollSpeed;

        Vector2 vel = Velocity * 0.94f;
        vel.X += swaySign * 0.045f + MathF.Sin(rollAngle * 0.7f) * 0.035f;
        vel.Y = MathF.Min(vel.Y + 0.015f, terminalFall);
        Velocity = vel;
        Rotation += yawSpeed;
        base.Update();

        float fadeT = MathHelper.Clamp((Progress - 0.65f) / 0.35f, 0f, 1f);
        Color start = BaseColor == default ? DefaultTint : BaseColor;
        Color = Color.Lerp(start, Color.Transparent, ChrysosEasing.QuadIn(fadeT));
    }

    public override void EmitLight()
    {
        // Petals intentionally emit no dynamic light to keep Domain contrast crisp.
    }

    public override void Draw(SpriteBatch sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        Texture2D? tex = WeepParticleAssetCache.DriftingPetal;
        if (tex == null)
            return;

        Vector2 origin = tex.Size() * 0.5f;
        Vector2 screenPos = Position - Main.screenPosition;

        float foreshorten = MathF.Abs(MathF.Cos(rollAngle));
        float stretch = 1f + MathHelper.Clamp(Velocity.Length() / 6f, 0f, 0.45f);
        Vector2 drawScale = new Vector2(0.40f * foreshorten, 0.52f * stretch) * Scale;

        sb.Draw(tex, screenPos, null, Color, Rotation, origin, drawScale, SpriteEffects.None, 0f);

        float sheen = MathHelper.Clamp(foreshorten * 1.3f - 0.3f, 0f, 1f);
        if (sheen > 0.05f)
        {
            Color glint = new Color(255, 220, 230) * (Color.A / 255f * sheen * 0.55f);
            sb.Draw(
                tex,
                screenPos,
                null,
                glint,
                Rotation,
                origin,
                drawScale * new Vector2(0.6f, 0.75f),
                SpriteEffects.None,
                0f
            );
        }
    }
}
