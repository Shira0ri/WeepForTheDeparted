using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

public static partial class DomainAtmosphereSystem
{
    private static bool IsRainEffect(ParticleKind kind) =>
        kind is ParticleKind.Rain or ParticleKind.Splash or ParticleKind.ImpactRing;

    private static bool TryRainImpact(ref Particle particle, Vector2 next)
    {
        if (!DomainPresentation.CurrentLive.HasWaterline)
            return false;
        float waterY = DomainPresentation.CurrentLive.WaterlineWorldY;
        Vector2 tipOffset =
            particle.Velocity.SafeNormalize(Vector2.UnitY)
            * (particle.Length * particle.Parallax * 0.5f);
        Vector2 previousTip = particle.Position + tipOffset;
        Vector2 nextTip = next + tipOffset;
        if (nextTip.Y < waterY)
            return false;
        float span = nextTip.Y - previousTip.Y;
        float fraction = span > 0f ? MathHelper.Clamp((waterY - previousTip.Y) / span, 0f, 1f) : 0f;
        Vector2 impact = new(MathHelper.Lerp(previousTip.X, nextTip.X, fraction), waterY);
        particle.Life = 0;
        if (DomainPresentation.IsPositionInActiveDomain(impact))
            SpawnRainImpact(impact);
        return true;
    }

    private static void SpawnRainImpact(Vector2 position)
    {
        WeepVisualFrameBuckets.EnqueueRainDrop(position);
        Add(
            position,
            Vector2.Zero,
            DomainAtmosphereTuning.Silver,
            DomainAtmosphereTuning.RingStartWidth,
            DomainAtmosphereTuning.RingStartWidth,
            DomainAtmosphereTuning.RingAlpha,
            DomainAtmosphereTuning.ImpactRingLife,
            ParticleKind.ImpactRing
        );
        Particles[(cursor + Particles.Length - 1) % Particles.Length].Parallax = 1f;
        int count = Main.rand.Next(
            DomainAtmosphereTuning.SplashCountMin,
            DomainAtmosphereTuning.SplashCountMaxExclusive
        );
        for (int i = 0; i < count; i++)
        {
            Vector2 velocity = new(
                Main.rand.NextFloat(
                    -DomainAtmosphereTuning.SplashSpeedX,
                    DomainAtmosphereTuning.SplashSpeedX
                ),
                -Main.rand.NextFloat(
                    DomainAtmosphereTuning.SplashSpeedMinY,
                    DomainAtmosphereTuning.SplashSpeedMaxY
                )
            );
            Add(
                position,
                velocity,
                DomainAtmosphereTuning.Silver,
                DomainAtmosphereTuning.SplashLength,
                DomainAtmosphereTuning.SplashWidth,
                DomainAtmosphereTuning.SplashAlpha,
                Main.rand.Next(
                    DomainAtmosphereTuning.SplashLifeMin,
                    DomainAtmosphereTuning.SplashLifeMaxExclusive
                ),
                ParticleKind.Splash
            );
            Particles[(cursor + Particles.Length - 1) % Particles.Length].Parallax = 1f;
        }
    }

    private static void DrawImpactRing(SpriteBatch batch, Particle particle)
    {
        if (ringTexture is not { IsDisposed: false } texture || particle.Life <= 0)
            return;
        float progress = particle.Age / particle.Life;
        float width = MathHelper.Lerp(
            DomainAtmosphereTuning.RingStartWidth,
            DomainAtmosphereTuning.RingEndWidth,
            progress
        );
        Vector2 scale = new(
            width / texture.Width,
            width / DomainAtmosphereTuning.RingAspect / texture.Height
        );
        batch.Draw(
            texture,
            particle.Position - Main.screenPosition,
            null,
            particle.Color
                * (
                    particle.Alpha
                    * (1f - progress)
                    * DomainPresentation.CurrentLive.DomainIntensity
                ),
            0f,
            new Vector2(texture.Width, texture.Height) * 0.5f,
            scale,
            SpriteEffects.None,
            0f
        );
    }

    private static Texture2D CreateRingTexture(GraphicsDevice device)
    {
        int size = DomainAtmosphereTuning.RingTextureSize;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 point = new((x + 0.5f) / size * 2f - 1f, (y + 0.5f) / size * 2f - 1f);
                float edge = MathF.Abs(
                    point.Length() - (1f - DomainAtmosphereTuning.RingTextureThickness)
                );
                float alpha = MathHelper.Clamp(
                    1f - edge / DomainAtmosphereTuning.RingTextureThickness,
                    0f,
                    1f
                );
                pixels[y * size + x] = Color.White * alpha;
            }
        }
        Texture2D texture = new(device, size, size);
        texture.SetData(pixels);
        return texture;
    }
}
