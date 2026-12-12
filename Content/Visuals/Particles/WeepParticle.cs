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
    internal int NaughtOwner { get; private set; } = -1;
    internal uint ReflectionGeneration { get; private set; }

    internal void AttributeNaught(int owner) => NaughtOwner = owner;

    public override void Reset()
    {
        base.Reset();
        BaseColor = default;
        ResetReflectionAttribution();
    }

    internal void ResetReflectionAttribution()
    {
        NaughtOwner = -1;
        ReflectionGeneration++;
    }

    internal virtual void OnConfigured() => BaseColor = Color;
}
