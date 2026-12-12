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
