using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Common.Visuals;

internal interface INaughtMirrorRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Player? RenderOwner { get; }
    void DrawArc(GraphicsDevice device, Effect fx);
}
