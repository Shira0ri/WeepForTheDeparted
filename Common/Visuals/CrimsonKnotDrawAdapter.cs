using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Visuals;

internal static class CrimsonKnotDrawAdapter
{
    internal static void Draw(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
    {
        if (Main.gameMenu || Main.dedServ)
            return;

        using var scope = WeepSpriteBatchScope.Begin(
            spriteBatch,
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            null,
            Main.GameViewMatrix.TransformationMatrix,
            Main.Rasterizer
        );
        if (!scope.IsValid)
            return;

        CrimsonKnotGlobalNpc.DrawAllKnots(spriteBatch, Main.screenPosition);
    }
}
