using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal interface IRiftRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Vector2 RiftWorldCenter { get; }
    float RiftVisualHalfSize { get; }
    bool IsPortalVisible { get; }
    float PortalBackgroundFactor { get; }
    bool IsAnyVisualVisible { get; }
    void DrawPortalBackground();
    void DrawForegroundOverlay();
}
