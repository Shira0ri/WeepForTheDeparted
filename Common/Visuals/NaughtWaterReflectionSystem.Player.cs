using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
    private static void ResetAfterTeleport(
        On_Player.orig_Teleport orig,
        Player player,
        Vector2 position,
        int style,
        int extraInfo
    )
    {
        orig(player, position, style, extraInfo);
        if (player.whoAmI != Main.myPlayer)
            return;
        Surface.Reset();
        ReleaseSource();
    }

    private static void DrawCapturedPlayerLayers(
        On_PlayerDrawLayers.orig_DrawPlayer_RenderAllLayers orig,
        ref PlayerDrawSet drawInfo
    )
    {
        if (!WeepRenderScope.IsReflectionCapture)
        {
            orig(ref drawInfo);
            return;
        }

        // The isolated capture draws owned Naught projectiles explicitly, never Main.DrawProj.
        int heldProjectilePosition = drawInfo.projectileDrawPosition;
        drawInfo.projectileDrawPosition = -1;
        try
        {
            orig(ref drawInfo);
        }
        finally
        {
            drawInfo.projectileDrawPosition = heldProjectilePosition;
        }
    }
}
