using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles;

public partial class NaughtClone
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

        EmitAmbientEffects();

        UpdateLifetimeAndTethers();
    }

    // True means Kill ran; AI must not emit ambient effects or refresh lifetime afterward.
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
            {
                Vector2 pVel = Main.rand.NextVector2Circular(2.4f, 2.4f) - Vector2.UnitY * 0.8f;
                WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                    Projectile.owner,
                    Projectile.Center,
                    pVel,
                    new Color(245, 30, 55, 220),
                    0.85f
                );
            }

            if (syncDissipateTimer >= SyncDissipateDuration)
            {
                SuppressCycleOnKill = true;
                Projectile.Kill();
                return true;
            }
        }

        return false;
    }

    private void EmitAmbientEffects()
    {
        // Subtle ambient ethereal Octobolt violet sparks
        if (!Main.dedServ && Age % 18 == 0)
        {
            Vector2 dustPos =
                Projectile.position
                + new Vector2(
                    Main.rand.NextFloat(Projectile.width),
                    Main.rand.NextFloat(Projectile.height)
                );
            Vector2 vel = -Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.0f);
            Color col = Main.rand.NextBool()
                ? WeepOctoboltTuning.ElectricViolet
                : WeepOctoboltTuning.HotLavender;
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Projectile.owner,
                dustPos,
                vel,
                NaughtDomainAttackVisuals.Tint(col, DomainRed),
                0.65f
            );
        }

        // Soft ethereal purple lighting
        if (!Main.dedServ)
            Lighting.AddLight(
                Projectile.Center,
                DomainRed ? NaughtDomainAttackTuning.CloneLight : new Vector3(0.25f, 0.08f, 0.35f)
            );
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
                foreach (WeepNpcRef tether in replicaTethers)
                    if (tether.Resolve() is { } npc)
                        MarionetteTetherNPCs.Add(npc.whoAmI);
                if (IsMarionetteIndefinite)
                    Projectile.timeLeft = DefaultLifetime;
                return;
            }

            // Shadow Marionette: Indefinite lifetime while equipped + deduplicated tethers to up to 3 nearest enemy anchors
            if (naughtPlayer.HasShadowMarionette)
            {
                IsMarionetteIndefinite = true;
                Projectile.timeLeft = DefaultLifetime;

                if (Age == 1 || Age % 12 == 0)
                {
                    RefreshMarionetteTethers();
                    Projectile.netUpdate = Main.netMode == NetmodeID.Server;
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
                {
                    MarionetteTetherNPCs.Clear();
                }
            }
        }
        else
        {
            IsMarionetteIndefinite = false;
            if (MarionetteTetherNPCs.Count > 0)
            {
                MarionetteTetherNPCs.Clear();
            }
        }
    }

    private void HoldCloneExpiry(NaughtPlayer naughtPlayer)
    {
        // Synchronized Execution / Flash Step recast window: hold clone expiry until chain ends or Ult finishes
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
