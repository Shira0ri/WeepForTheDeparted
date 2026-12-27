using Microsoft.Xna.Framework.Graphics;

namespace WeepForTheDeparted.Common.Visuals;

internal interface INaughtMirrorRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    void DrawArc(GraphicsDevice device, Effect fx);
}
