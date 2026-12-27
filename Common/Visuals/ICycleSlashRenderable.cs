namespace WeepForTheDeparted.Common.Visuals;

internal interface ICycleSlashRenderable
{
    bool IsRenderActive { get; }
    int RenderOwnerSlot { get; }
    bool IsSlashVfxVisible { get; }
    void DrawSlashVfxDirect(ref OctoboltVfxRenderer.PassScope scope);
}
