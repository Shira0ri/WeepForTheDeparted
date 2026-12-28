using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtHeldSwing
{
    private void UpdateActiveSlashEvents()
    {
        if (Owner == null)
            return;

        for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
        {
            ActiveSlash a = ActiveSlashes[i];
            float lt = ComboAge - a.BirthAge;
            if (lt >= a.Def.Life)
            {
                ActiveSlashes.RemoveAt(i);
                continue;
            }

            if (lt >= a.Def.GatherFrames)
            {
                if (!a.SoundPlayed)
                {
                    a.SoundPlayed = true;
                    NaughtHeldSwingVfx.EnqueueSlashWake(CenterOf(Owner, a), a.Aim, a.ReachPx);
                    NaughtHeldSwingVfx.PlayMelodicSlashSound(Owner.MountedCenter, a.Beat);
                }
                if (a.Beat == 3 && !a.FinisherReleased)
                {
                    a.FinisherReleased = true;
                    OnFinisherRelease(a.Beat, a.Aim.ToRotationVector2(), Projectile.damage);
                }
            }

            if (lt >= a.Def.GatherFrames && lt <= a.Def.SweepFrames)
            {
                float sweepP = NaughtSlashArcGeometry.Sweep(in a.Def, lt);
                Vector2 center = CenterOf(Owner, a);
                Vector2 tip = NaughtSlashArcGeometry.OuterPointAt(
                    in a.Def,
                    center,
                    MathHelper.Clamp(sweepP, 0.05f, 0.95f),
                    lt
                );
                OnBeatSlash(a.Beat, sweepP, tip);

                if (!a.DomainSureHitTriggered && sweepP >= 0.45f && a.DomainRed && a.Beat != 3)
                {
                    a.DomainSureHitTriggered = true;
                    ExecuteSureHit(a);
                }

                NaughtHeldSwingVfx.SpawnActiveSlashParticles(
                    CasterProjectile.Slot(Projectile),
                    in a.Def,
                    a.Beat,
                    a.DomainRed,
                    lt,
                    center,
                    sweepP
                );
            }

            if (lt >= a.Def.GatherFrames && !a.SureHitSweepFinished)
                ProcessLiveSureHitSweep(a, lt);
        }
    }

    private void ProcessLiveSureHitSweep(ActiveSlash a, float lt)
    {
        if (Owner is null)
            return;

        if (a.Beat == 3)
        {
            if (a.DomainRed)
                a.DomainSureHitTriggered = true;
            ExecuteSureHit(a);

            if (lt >= a.Def.SweepFrames)
                a.SureHitSweepFinished = true;
            return;
        }

        if (lt >= a.Def.SweepFrames)
        {
            if (a.DomainRed && !a.DomainSureHitTriggered)
            {
                a.DomainSureHitTriggered = true;
                ExecuteSureHit(a);
            }
            a.SureHitSweepFinished = true;
        }
    }
}
