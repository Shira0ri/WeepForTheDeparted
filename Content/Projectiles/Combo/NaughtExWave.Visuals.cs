using Microsoft.Xna.Framework;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed partial class NaughtExWave : IDomainWaterReflectable
{
    int IDomainWaterReflectable.RenderOwnerSlot => CasterProjectile.Slot(Projectile);

    bool IDomainWaterReflectable.DrawWaterReflection(ref Color lightColor) =>
        PreDraw(ref lightColor);

    private void UpdateWaveLightning()
    {
        if (
            !DomainRed
            || (
                age != 1
                && (age <= 0 || age % RedBladeLightningTuning.ExWaveChordIntervalTicks != 0)
            )
        )
            return;

        NaughtDomainAttackLightning.SpawnExWaveChordArc(
            CasterProjectile.Slot(Projectile),
            Projectile.Center,
            Projectile.rotation,
            WaveHalfWidth * NaughtExWaveRenderer.WaveVisualScale
        );
    }

    public override bool PreDraw(ref Color lightColor)
    {
        var state = new NaughtExWaveRenderer.RenderState(
            CasterProjectile.Slot(Projectile),
            Owner,
            Projectile.Center,
            Projectile.rotation,
            slashOrigin,
            slashAimAngle,
            seed,
            Phase == PhaseWave,
            age,
            WaveMaxTicks,
            splitTimer,
            SplitDurationTicks,
            AfterimageDurationTicks,
            DomainRed
        );
        NaughtExWaveRenderer.Draw(in state);
        return false;
    }
}
