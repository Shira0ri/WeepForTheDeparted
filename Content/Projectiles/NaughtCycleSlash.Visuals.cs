using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtCycleSlash : ICycleSlashRenderable, IDomainWaterReflectable
{
    bool ICycleSlashRenderable.IsRenderActive => Projectile.active;
    int ICycleSlashRenderable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);
    int IDomainWaterReflectable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);

    bool IDomainWaterReflectable.DrawWaterReflection(ref Color lightColor) =>
        PreDraw(ref lightColor);

    private static float FlowEase(float rawU) => OctoboltCycleSlashVisuals.FlowEase(rawU);

    private void GetSegmentWorldPoints(
        out Vector2 worldStart,
        out Vector2 worldMid,
        out Vector2 worldEnd
    )
    {
        worldStart = StartWorldFixed ? startOffset : anchorWorld + startOffset;
        worldEnd = EndWorldFixed ? endOffset : anchorWorld + endOffset;
        worldMid = anchorWorld + midOffset;
    }

    private void SpawnRunnerSparks()
    {
        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        OctoboltCycleSlashVisuals.SpawnRunnerSparks(
            CasterProjectile.Slot(Projectile),
            wStart,
            wEnd,
            timer,
            travelTicks,
            domainRed
        );
    }

    public bool IsSlashVfxVisible =>
        initialized && timer > 0 && timer < lingerDuration && Owner != null && Owner.active;

    public override bool PreDraw(ref Color lightColor)
    {
        if (Main.dedServ || !IsSlashVfxVisible)
            return false;

        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        DrawMovingCollectorClone(wStart, wEnd);
        return false;
    }

    void ICycleSlashRenderable.DrawSlashVfxDirect(ref OctoboltVfxRenderer.PassScope scope)
    {
        if (!IsSlashVfxVisible)
            return;

        GetSegmentWorldPoints(out Vector2 wStart, out _, out Vector2 wEnd);
        UnpackPose(srcPosePacked, out _, out int srcDir);
        var state = new OctoboltCycleSlashVisuals.State(
            anchorWorld,
            wStart,
            wEnd,
            SeamAngle,
            Escalate,
            seed,
            timer,
            travelTicks,
            strikeTick,
            lingerDuration,
            srcDir,
            StartWorldFixed,
            IsFinalLunge,
            domainRed
        );
        OctoboltCycleSlashVisuals.DrawSlashVfx(ref scope, in state);
    }

    private void SpawnStrikeSparks() =>
        OctoboltCycleSlashVisuals.SpawnStrikeSparks(
            CasterProjectile.Slot(Projectile),
            anchorWorld,
            SeamAngle,
            Escalate,
            domainRed
        );
}
