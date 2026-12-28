using Terraria;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
{
    public override void OnKill(int timeLeft)
    {
        bool hasCrucible = false;
        if (!SuppressCycleOnKill && Owner is { active: true, dead: false } && timeLeft <= 0)
        {
            var np = Owner.GetModPlayer<NaughtPlayer>();
            if (np != null)
            {
                hasCrucible = np.HasShadowCrucible;
                if (WeepNet.Authority)
                {
                    int expiringCount = CountExpiringCycleClones();
                    np.OnCloneCycleComplete(Projectile.Center, expiringCount, CycleId);
                }
            }
        }

        if (Main.dedServ)
            return;

        if (IsBeingCollected && collectPopTimer == 0)
        {
            NaughtCloneVfx.SpawnCollectorLaunchSparks(
                CasterProjectile.Slot(Projectile),
                Projectile.Center,
                DomainRed
            );
            return;
        }

        NaughtCloneVfx.PlayDispersionEffects(
            CasterProjectile.Slot(Projectile),
            Projectile.Center,
            hasCrucible,
            CrucibleHasBurningTarget,
            SyncDissipating,
            DomainRed
        );
    }

    private int CountExpiringCycleClones()
    {
        int count = 1;
        int cloneType = Projectile.type;
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            if (i == Projectile.whoAmI)
                continue;

            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == CasterProjectile.Slot(Projectile)
                && p.type == cloneType
                && p.timeLeft <= 2
                && p.ModProjectile is NaughtClone clone
                && clone.CycleId == CycleId
                && !clone.SuppressCycleOnKill
            )
            {
                count++;
                clone.SuppressCycleOnKill = true;
            }
        }
        return count;
    }
}
