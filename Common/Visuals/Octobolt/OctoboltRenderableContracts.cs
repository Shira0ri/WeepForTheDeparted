using Microsoft.Xna.Framework;

namespace WeepForTheDeparted.Common.Visuals;

internal interface ICycleSlashRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    bool IsSlashVfxVisible { get; }
    void DrawSlashVfxDirect(ref OctoboltVfxRenderer.PassScope scope);
}

internal interface IRiftRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    Vector2 RiftWorldCenter { get; }
    float RiftVisualHalfSize { get; }
    bool IsPortalVisible { get; }
    float PortalBackgroundFactor { get; }
    bool IsAnyVisualVisible { get; }
    void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope);
    void DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope);
}
