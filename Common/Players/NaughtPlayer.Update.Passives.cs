using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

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

        bool wasActive = StillWaterFocusTimer >= StillWaterFocusDuration;
        if (StillWaterFocusTimer < StillWaterFocusDuration)
            StillWaterFocusTimer++;

        if (
            !wasActive
            && StillWaterFocusTimer >= StillWaterFocusDuration
            && Player.whoAmI == Main.myPlayer
            && !Main.dedServ
            && !IsInUltimate
        )
        {
            SoundEngine.PlaySound(
                SoundID.Item29 with
                {
                    Pitch = 0.45f,
                    Volume = 0.55f,
                },
                Player.Center
            );
            for (int i = 0; i < 12; i++)
            {
                float ang = MathHelper.TwoPi * i / 12f;
                Vector2 dir = ang.ToRotationVector2();
                Color col = i % 2 == 0 ? new Color(150, 230, 255) : new Color(210, 175, 255);
                WeepParticles.SpawnNaught<VoidSparkPrt>(
                    Player.whoAmI,
                    Player.MountedCenter + dir * 10f,
                    dir * 3.2f,
                    col,
                    0.70f
                );
            }
        }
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
                if (!Main.dedServ)
                {
                    for (int i = 0; i < 6; i++)
                    {
                        Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
                        Color col = i % 2 == 0 ? new Color(185, 65, 255) : new Color(245, 35, 75);
                        WeepParticles.SpawnNaught<VoidSparkPrt>(
                            Player.whoAmI,
                            Player.MountedCenter + dir * 10f,
                            dir * Main.rand.NextFloat(1.8f, 3.8f),
                            col,
                            0.72f
                        );
                    }
                }
            }
        }
        else
        {
            e2PassiveDreamTimer = 0;
        }
    }
}
