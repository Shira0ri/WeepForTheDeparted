using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Visuals.Particles;

public abstract class WeepParticle : ChrysosParticle
{
    protected Color BaseColor { get; set; }

    public override void Reset()
    {
        base.Reset();
        BaseColor = default;
    }

    internal virtual void OnConfigured() => BaseColor = Color;
}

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

[Autoload(Side = ModSide.Client)]
public sealed class WeepParticleAssetCache : ModSystem
{
    private static Asset<Texture2D>? driftingPetal;
    private static Asset<Texture2D>? dimensionalExplosion;
    private static Asset<Texture2D>? crimsonFlowerBloom;

    internal static Texture2D? DriftingPetal =>
        (driftingPetal ??= RequestTex("WeepForTheDeparted/Content/Visuals/DriftingPetal"))?.Value;

    internal static Texture2D? DimensionalExplosion =>
        (
            dimensionalExplosion ??= RequestTex(
                "WeepForTheDeparted/Content/Visuals/DimensionalExplosion"
            )
        )?.Value;

    internal static Texture2D? CrimsonFlowerBloom =>
        (
            crimsonFlowerBloom ??= RequestTex(
                "WeepForTheDeparted/Content/Visuals/CrimsonFlowerBloom"
            )
        )?.Value;

    private static Asset<Texture2D>? RequestTex(string path)
    {
        if (Main.dedServ || !ModContent.HasAsset(path))
            return null;

        return ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad);
    }

    public override void Unload()
    {
        driftingPetal = null;
        dimensionalExplosion = null;
        crimsonFlowerBloom = null;
    }
}
