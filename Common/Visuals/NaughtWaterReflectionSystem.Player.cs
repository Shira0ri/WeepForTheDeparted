using Terraria.DataStructures;

namespace WeepForTheDeparted.Common.Visuals;

public sealed partial class NaughtWaterReflectionSystem
{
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
