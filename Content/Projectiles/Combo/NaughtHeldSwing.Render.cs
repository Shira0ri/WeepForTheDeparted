using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing : WeepProjectile, INaughtSwingRenderable
{
    public override void Load() => NaughtHeldSwingBladePresenter.LoadTextures();

    public override void Unload() => NaughtHeldSwingBladePresenter.UnloadTextures();

    bool INaughtSwingRenderable.IsRenderActive => Projectile.active;
    int INaughtSwingRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    Player? INaughtSwingRenderable.RenderOwner => Owner;
    bool INaughtSwingRenderable.NeedsFarBladeDraw => bladePresenter.NeedsFarBladeDraw;

    public override bool PreDraw(ref Color lightColor) => false;

    void INaughtSwingRenderable.DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass)
    {
        if (Owner == null)
            return;

        for (int i = 0; i < ActiveSlashes.Count; i++)
        {
            NaughtHeldSwingActiveSlash slash = ActiveSlashes[i];
            NaughtHeldSwingVfx.DrawArcLayer(
                device,
                fx,
                in slash.Def,
                CenterOf(Owner, slash),
                ComboAge - slash.BirthAge,
                farPass
            );
        }
    }

    void INaughtSwingRenderable.DrawBladeLayer(SpriteBatch sb, bool nearSide)
    {
        if (Owner != null)
            bladePresenter.DrawBladeLayer(
                sb,
                Owner,
                CasterProjectile.Slot(Projectile),
                nearSide,
                IsFinisher
            );
    }
}
