using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Visuals.Particles;

public static class WeepParticles
{
    public static T? Spawn<T>(
        Vector2 position,
        Vector2 velocity,
        Color color,
        float scale = 1f,
        int lifetime = 0
    )
        where T : ChrysosParticle, new()
    {
        T? particle = ChrysosParticleSystem.Spawn<T>(position);
        if (particle == null)
            return null;

        particle.Velocity = velocity;
        particle.Color = color;
        particle.Scale = scale;
        if (lifetime > 0)
            particle.Lifetime = lifetime;

        if (particle is WeepParticle wp)
            wp.OnConfigured();

        return particle;
    }
}
