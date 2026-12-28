using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    private void UpdateStillWaterFocus()
    {
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        bool serverLostLife =
            Main.netMode == NetmodeID.Server && prevStatLife > 0 && Player.statLife < prevStatLife;
        if (Charms.TickStillWaterAuthority(playerAlive, IsNaughtActive, serverLostLife))
            ResetStillWaterOnDamage();
    }

    private void UpdateMarionetteCycle()
    {
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        if (!playerAlive || !HasShadowMarionette)
        {
            Charms.TickMarionetteCycleAuthority(
                NihilityTimeStopSystem.IsFrozen,
                playerAlive,
                activeClones: 0
            );
            return;
        }

        int activeClones = 0;
        uint latestSeq = 0;
        Vector2 pulseOrigin = Player.MountedCenter;
        int cloneType = ModContent.ProjectileType<NaughtClone>();
        for (int i = 0; i < Main.maxProjectiles; i++)
        {
            Projectile p = Main.projectile[i];
            if (
                p.active
                && CasterProjectile.Slot(p) == Player.whoAmI
                && p.type == cloneType
                && p.ModProjectile is NaughtClone clone
            )
            {
                activeClones++;
                if (clone.SpawnSequence >= latestSeq)
                {
                    latestSeq = clone.SpawnSequence;
                    pulseOrigin = clone.Projectile.Center;
                }
            }
        }

        if (
            Charms.TickMarionetteCycleAuthority(
                NihilityTimeStopSystem.IsFrozen,
                playerAlive,
                activeClones
            )
        )
            OnCloneCycleComplete(pulseOrigin, activeClones);
    }

    private void UpdatePendingVolleys()
    {
        if (!Player.active || Player.dead || Player.ghost)
        {
            ClearPendingCycleVolley();
            ClearPendingThunderBarrage();
            return;
        }

        UpdatePendingCycleVolley();

        if (
            pendingThunderBolts > 0
            && !NihilityTimeStopSystem.IsFrozen
            && !ChrysosDebug.TickPassiveCooldown(ref thunderBoltCooldown)
        )
            TryDispatchNextThunderBolt();
    }

    private void UpdateE2PassiveDream()
    {
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        bool frozen = NihilityTimeStopSystem.IsFrozen;
        bool bossNearby =
            playerAlive
            && HasEidolon2
            && !frozen
            && IsNaughtActive
            && Charms.E2CombatActivityTimer <= 1
            && IsAnyBossAliveNearby(3600f);
        if (
            Charms.TickE2PassiveDreamAuthority(
                frozen,
                playerAlive,
                HasEidolon2,
                IsNaughtActive,
                bossNearby
            )
        )
        {
            AddSlashedDream(1);
            WeepCueRouter.Emit(this, WeepCueId.PassiveDreamTick, Player.MountedCenter, value: 1);
            if (Main.netMode == NetmodeID.SinglePlayer)
                SpawnPassiveDreamSparks(Player.whoAmI, Player.MountedCenter);
        }
    }
}
