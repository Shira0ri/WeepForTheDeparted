using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;

namespace WeepForTheDeparted.Content.Visuals.Particles;

[Autoload(Side = ModSide.Client)]
public sealed class WeepParticleAssetCache : ModSystem
{
    private static Asset<Texture2D>? driftingPetal;
    private static Asset<Texture2D>? dimensionalExplosion;
    private static Asset<Texture2D>? crimsonFlowerBloom;

    internal static Texture2D? DriftingPetal =>
        driftingPetal is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;

    internal static Texture2D? DimensionalExplosion =>
        dimensionalExplosion is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;

    internal static Texture2D? CrimsonFlowerBloom =>
        crimsonFlowerBloom is { IsLoaded: true, Value: { IsDisposed: false } tex } ? tex : null;

    public override void Load()
    {
        if (Main.dedServ)
            return;

        driftingPetal = RequestTex("WeepForTheDeparted/Content/Visuals/DriftingPetal");
        dimensionalExplosion = RequestTex(
            "WeepForTheDeparted/Content/Visuals/DimensionalExplosion"
        );
        crimsonFlowerBloom = RequestTex("WeepForTheDeparted/Content/Visuals/CrimsonFlowerBloom");
    }

    private static Asset<Texture2D>? RequestTex(string path)
    {
        if (Main.dedServ || !ModContent.HasAsset(path))
            return null;

        return ModContent.Request<Texture2D>(path);
    }

    public override void Unload()
    {
        driftingPetal = null;
        dimensionalExplosion = null;
        crimsonFlowerBloom = null;
    }
}
