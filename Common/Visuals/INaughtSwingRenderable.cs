using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal interface INaughtSwingRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Player? RenderOwner { get; }
    bool NeedsFarBladeDraw { get; }
    void DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass);
    void DrawBladeLayer(SpriteBatch sb, bool nearSide);
    void DrawSureHitDebug(SpriteBatch sb);
}
