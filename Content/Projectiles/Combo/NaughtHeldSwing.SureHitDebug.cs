using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Configs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    void INaughtSwingRenderable.DrawSureHitDebug(SpriteBatch sb)
    {
        if (
            Main.dedServ
            || Owner is not { active: true, dead: false } owner
            || owner.whoAmI != Main.myPlayer
            || !WeepClientConfig.Instance.ShowSureHitDebug
        )
            return;

        bool ownerInDomain = owner
            .GetModPlayer<NaughtPlayer>()
            .IsTargetInAnyDomainForE4(owner.MountedCenter);
        NaughtHeldSwingDebugRenderer.DrawSureHitDebug(
            sb,
            owner,
            ActiveSlashes,
            ComboAge,
            ownerInDomain
        );
    }
}
