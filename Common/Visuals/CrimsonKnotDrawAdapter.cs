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

        spriteBatch.Begin(
            SpriteSortMode.Deferred,
            BlendState.AlphaBlend,
            Main.DefaultSamplerState,
            DepthStencilState.None,
            Main.Rasterizer,
            null,
            Main.GameViewMatrix.TransformationMatrix
        );
        try
        {
            CrimsonKnotGlobalNpc.DrawAllKnots(spriteBatch, Main.screenPosition);
        }
        finally
        {
            spriteBatch.End();
        }
    }
}
