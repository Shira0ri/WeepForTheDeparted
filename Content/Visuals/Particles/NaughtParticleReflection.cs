using System.Collections.Generic;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Content.Visuals.Particles;

internal static class NaughtParticleReflection
{
    private static readonly Dictionary<WeepParticle, uint> Tracked = new();
    private static readonly List<WeepParticle> Expired = new();

    internal static int Count => Tracked.Count;

    internal static void Track(WeepParticle particle)
    {
        if (particle.Active && particle.NaughtOwner >= 0)
            Tracked[particle] = particle.ReflectionGeneration;
    }

    private static bool IsCurrent(WeepParticle particle, uint generation) =>
        particle.Active && particle.NaughtOwner >= 0 && particle.ReflectionGeneration == generation;

    internal static void Prune()
    {
        Expired.Clear();
        foreach (var entry in Tracked)
        {
            if (IsCurrent(entry.Key, entry.Value))
                continue;
            Expired.Add(entry.Key);
        }
        foreach (WeepParticle particle in Expired)
            Tracked.Remove(particle);
        Expired.Clear();
    }

    internal static void Draw(SpriteBatch batch, int owner, ChrysosParticleBlend blend)
    {
        foreach (var entry in Tracked)
        {
            WeepParticle particle = entry.Key;
            if (
                IsCurrent(particle, entry.Value)
                && particle.NaughtOwner == owner
                && particle.Blend == blend
            )
                particle.Draw(batch);
        }
    }

    internal static void Clear()
    {
        Tracked.Clear();
        Expired.Clear();
    }
}
