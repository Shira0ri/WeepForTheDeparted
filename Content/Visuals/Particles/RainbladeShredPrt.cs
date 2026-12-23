using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Visuals.Particles;

public sealed class RainbladeShredPrt : WeepParticle
{
    private bool ink;

    internal void ConfigureInk(float angle)
    {
        ink = true;
        Rotation = angle;
    }

    public override void Reset()
    {
        base.Reset();
        ink = false;
    }

    public override void OnSpawn()
    {
        Blend = ChrysosParticleBlend.AlphaBlend;
        Layer = ChrysosParticleLayer.Foreground;
    }

    public override void Update()
    {
        Velocity *= RainbladeFlowerTuning.ShredDrag;
        if (!ink)
            Rotation += RainbladeFlowerTuning.ShredSpin;
        base.Update();
        Color = Color.Lerp(BaseColor, Color.Transparent, Progress);
    }

    public override void Draw(SpriteBatch sb)
    {
        ArgumentNullException.ThrowIfNull(sb);
        Texture2D? texture = WeepParticleAssetCache.DriftingPetal;
        if (texture == null)
            return;
        Vector2 scale = ink
            ? new Vector2(RainbladeFlowerTuning.InkWispWidth, RainbladeFlowerTuning.InkWispLength)
            : new Vector2(RainbladeFlowerTuning.ShredWidth, RainbladeFlowerTuning.ShredLength);
        sb.Draw(
            texture,
            Position - Main.screenPosition,
            null,
            Color,
            Rotation,
            texture.Size() * 0.5f,
            scale * Scale,
            SpriteEffects.None,
            0f
        );
    }
}
