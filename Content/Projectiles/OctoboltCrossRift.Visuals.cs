using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class OctoboltCrossRift : IRiftRenderable, IVolumetricMistEmitter
{
    bool IRiftRenderable.IsRenderActive => Projectile.active;
    int IRiftRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    Vector2 IRiftRenderable.RiftWorldCenter => Projectile.Center;
    float IRiftRenderable.RiftVisualHalfSize => VisualHalfSize;
    bool IRiftRenderable.IsPortalVisible => IsPortalVisible;
    float IRiftRenderable.PortalBackgroundFactor => PortalBackgroundFactor;
    bool IRiftRenderable.IsAnyVisualVisible => IsAnyVisualVisible;

    void IRiftRenderable.DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope) =>
        DrawPortalBackground(ref scope);

    void IRiftRenderable.DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope) =>
        DrawForegroundOverlay(ref scope);

    bool IVolumetricMistEmitter.TryGetVolumetricMistRegion(
        out Vector2 worldCenter,
        out float worldRadius
    )
    {
        if (!IsAnyVisualVisible)
        {
            worldCenter = default;
            worldRadius = 0f;
            return false;
        }
        worldCenter = Projectile.Center;
        worldRadius = VisualHalfSize;
        return true;
    }

    public override bool PreDraw(ref Color lightColor) => false;

    internal void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope)
    {
        OctoboltCrossRiftVisuals.RiftVisualState state = CaptureVisualState();
        OctoboltCrossRiftVisuals.DrawPortalBackground(ref scope, in state);
    }

    internal void DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope)
    {
        if (!IsAnyVisualVisible)
            return;

        OctoboltCrossRiftVisuals.RiftVisualState state = CaptureVisualState();
        OctoboltCrossRiftVisuals.DrawForegroundOverlay(ref scope, in state);
    }

    private OctoboltCrossRiftVisuals.RiftVisualState CaptureVisualState() =>
        new(
            Projectile.Center,
            tier,
            tiltAngle,
            seed,
            timer,
            initialized,
            domainVisualReady,
            domainRed,
            domainBlend,
            VisualHalfSize,
            PortalBackgroundFactor
        );
}
