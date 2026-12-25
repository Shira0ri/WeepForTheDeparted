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
        if (!HasStillWater || !Player.active || Player.dead || Player.ghost)
        {
            StillWaterFocusTimer = 0;
            return;
        }

        if (!IsNaughtActive)
            return;

        if (Main.netMode == NetmodeID.Server && prevStatLife > 0 && Player.statLife < prevStatLife)
        {
            ResetStillWaterOnDamage();
            return;
        }

        if (StillWaterFocusTimer < StillWaterFocusDuration)
            StillWaterFocusTimer++;
    }

    private void UpdateMarionetteCycle()
    {
        if (!Player.active || Player.dead || Player.ghost || !HasShadowMarionette)
        {
            marionetteCycleTimer = 0;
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

        if (activeClones <= 0)
        {
            marionetteCycleTimer = 0;
        }
        else if (!NihilityTimeStopSystem.IsFrozen)
        {
            marionetteCycleTimer++;
            if (marionetteCycleTimer >= MarionetteCycleIntervalTicks)
            {
                marionetteCycleTimer = 0;
                OnCloneCycleComplete(pulseOrigin, activeClones);
            }
        }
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
        if (!Player.active || Player.dead || Player.ghost || !HasEidolon2)
        {
            e2CombatActivityTimer = 0;
            e2PassiveDreamTimer = 0;
            return;
        }

        if (NihilityTimeStopSystem.IsFrozen)
            return;

        if (e2CombatActivityTimer > 0)
            e2CombatActivityTimer--;

        bool inCombat = e2CombatActivityTimer > 0 || IsAnyBossAliveNearby(3600f);
        if (IsNaughtActive && inCombat)
        {
            e2PassiveDreamTimer++;
            if (e2PassiveDreamTimer >= E2SlashedDreamInterval)
            {
                e2PassiveDreamTimer = 0;
                AddSlashedDream(1);
                WeepCueRouter.Emit(
                    this,
                    WeepCueId.PassiveDreamTick,
                    Player.MountedCenter,
                    value: 1
                );
                if (Main.netMode == NetmodeID.SinglePlayer)
                    SpawnPassiveDreamSparks(Player.whoAmI, Player.MountedCenter);
            }
        }
        else
        {
            e2PassiveDreamTimer = 0;
        }
    }
}
