using System;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles;

public sealed partial class NaughtClone
{
    public override void AI()
    {
        if (Owner == null || !Owner.active || Owner.dead || Owner.ghost)
        {
            AwaitingChainEnd = false;
            if (IsMarionetteIndefinite)
            {
                SuppressCycleOnKill = true;
                Projectile.Kill();
                return;
            }
        }
        else if (WeepNet.Authority && !poseCaptured)
        {
            CapturePose(Owner);
        }

        if (!WeepNet.Authority && !poseCaptured)
            return;

        Age++;

        if (TickCollectionAndDissipation())
            return;

        NaughtCloneVfx.EmitAmbientEffects(
            CasterProjectile.Slot(Projectile),
            Projectile.position,
            Projectile.width,
            Projectile.height,
            Projectile.Center,
            Age,
            DomainRed
        );

        UpdateLifetimeAndTethers();
    }

    private bool TickCollectionAndDissipation()
    {
        if (collectionPulseTimer > 0)
            collectionPulseTimer--;

        if (IsBeingCollected)
        {
            SuppressCycleOnKill = true;
            if (collectPopTimer > 0)
                collectPopTimer--;

            if (collectPopTimer <= 0)
            {
                Projectile.Kill();
                return true;
            }
        }

        if (syncCrossSlashTimer > 0)
            syncCrossSlashTimer--;

        if (SyncDissipating)
        {
            syncDissipateTimer++;
            if (!Main.dedServ && syncDissipateTimer % 3 == 0)
                NaughtCloneVfx.SpawnSyncDissipatePetal(
                    CasterProjectile.Slot(Projectile),
                    Projectile.Center
                );

            if (syncDissipateTimer >= SyncDissipateDuration)
            {
                SuppressCycleOnKill = true;
                Projectile.Kill();
                return true;
            }
        }

        return false;
    }

    private void UpdateLifetimeAndTethers()
    {
        var naughtPlayer = Owner?.GetModPlayer<NaughtPlayer>();
        if (naughtPlayer != null)
        {
            HoldCloneExpiry(naughtPlayer);

            if (!WeepNet.Authority)
            {
                MarionetteTetherNPCs.Clear();
                MarionetteTetherNPCs.AddRange(replicaTethers);
                if (IsMarionetteIndefinite)
                    Projectile.timeLeft = DefaultLifetime;
                return;
            }

            if (naughtPlayer.HasShadowMarionette)
            {
                IsMarionetteIndefinite = true;
                Projectile.timeLeft = DefaultLifetime;

                if (Age == 1 || Age % 12 == 0)
                {
                    RefreshMarionetteTethers();
                    Projectile.netUpdate |= Main.netMode == NetmodeID.Server;
                }
                else
                {
                    PruneInactiveMarionetteTethers();
                }
            }
            else
            {
                IsMarionetteIndefinite = false;
                if (MarionetteTetherNPCs.Count > 0)
                    MarionetteTetherNPCs.Clear();
            }
        }
        else
        {
            IsMarionetteIndefinite = false;
            if (MarionetteTetherNPCs.Count > 0)
                MarionetteTetherNPCs.Clear();
        }
    }

    private void HoldCloneExpiry(NaughtPlayer naughtPlayer)
    {
        if (
            (naughtPlayer.IsInUltimate || AwaitingChainEnd)
            && !IsMarionetteIndefinite
            && !SyncDissipating
        )
        {
            if (AwaitingChainEnd)
                Projectile.timeLeft = Math.Max(
                    Projectile.timeLeft + 1,
                    WeepBalance.Active.CloneExpiryDelayTicks
                );
            else
            {
                Projectile.timeLeft++;
                if (Projectile.timeLeft < 2)
                    Projectile.timeLeft = 2;
            }
        }
    }
}
