using System;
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
    public override void PostUpdate()
    {
        UpdateClientPresentation();
        if (Main.netMode == NetmodeID.Server && rainleafRescueFloor > 0)
        {
            Player.statLife = Math.Max(Player.statLife, rainleafRescueFloor);
            rainleafRescueFloor = 0;
            SendVitals(1, 0);
        }

        if (!WeepNet.Authority)
        {
            TickReplicaTimers();
            return;
        }

        UpdateCoreCooldowns();
        UpdateRainleafPhasing();
        UpdateCharmBuffTimers();
        UpdateStillWaterFocus();
        UpdateMarionetteCycle();
        UpdatePendingVolleys();

        prevStatLife = Player.active && !Player.dead ? Player.statLife : -1;
        if (OverflowDream > CurrentMaxOverflowDream)
            OverflowDream = CurrentMaxOverflowDream;

        UpdateE2PassiveDream();
        if (
            ChrysosDebug.InfiniteUltEnergy
            && Player.active
            && !Player.dead
            && SlashedDream < MaxSlashedDream
        )
            SlashedDream = MaxSlashedDream;
    }

    private void UpdateCoreCooldowns()
    {
        if (!NihilityTimeStopSystem.IsFrozen)
        {
            ChrysosDebug.TickRecastDebounce(ref DashRecastCooldown);

            if (DashRecastWindow > 0)
            {
                DashRecastWindow--;
                if (
                    DashRecastWindow == 0
                    && DashCharges > 0
                    && DashCharges < WeepBalance.Active.DashMaxCharges
                )
                {
                    DashCharges = 0;
                    StartCloneChainFuse();
                }
            }

            if (!ChrysosDebug.TickAbilityCooldown(ref DashCooldown) && DashCharges <= 0)
                DashCharges = WeepBalance.Active.DashMaxCharges;

            if (ChrysosDebug.NoAbilityCooldowns)
                DomainCooldown = 0;
            else if (DomainCooldown > 0 && !IsInUltimate && !IsFullDomainActive)
                DomainCooldown--;

            if (ChrysosDebug.NoAbilityCooldowns)
                UltimateRecastCooldown = 0;
            else if (UltimateRecastCooldown > 0)
                UltimateRecastCooldown--;

            if (ChrysosDebug.NoAbilityCooldowns)
                ExFollowUpCooldown = 0;
            else if (ExFollowUpCooldown > 0)
                ExFollowUpCooldown--;
        }

        if (!redOniBossEncounterTriggered)
            return;

        if (IsAnyBossAliveInWorld())
        {
            noBossAliveTicks = 0;
        }
        else if (!NihilityTimeStopSystem.IsFrozen)
        {
            noBossAliveTicks++;
            if (noBossAliveTicks >= RedOniEncounterResetTicks)
            {
                redOniBossEncounterTriggered = false;
                noBossAliveTicks = 0;
            }
        }
    }

    private void UpdateRainleafPhasing()
    {
        if (VoidPhasingTimer > 0)
        {
            VoidPhasingTimer--;
            Player.immuneNoBlink = true;

            if (!Main.dedServ && VoidPhasingTimer % 4 == 0)
                SpawnVoidPhasingSpark();
        }

        if (ChrysosDebug.NoPassiveCooldowns)
            VoidPhasingCooldown = 0;
        else if (VoidPhasingCooldown > 0 && !NihilityTimeStopSystem.IsFrozen)
        {
            VoidPhasingCooldown--;
            if (
                VoidPhasingCooldown == 0
                && HasRainleafPhasing
                && Player.whoAmI == Main.myPlayer
                && !Main.dedServ
            )
                SoundEngine.PlaySound(
                    SoundID.MaxMana with
                    {
                        Pitch = 0.25f,
                        Volume = 0.65f,
                    },
                    Player.Center
                );
        }

        if (
            IsNaughtActive
            && HasRainleafPhasing
            && VoidPhasingCooldown <= 0
            && VoidPhasingTimer <= 0
            && !IsInUltimate
            && Player.active
            && !Player.dead
            && !Player.ghost
            && prevStatLife > 0
        )
        {
            int thresholdHp = GetRainleafThresholdHp();
            bool crossedThreshold = prevStatLife > thresholdHp && Player.statLife <= thresholdHp;
            bool drainingAtThreshold =
                Player.statLife <= thresholdHp && Player.statLife < prevStatLife;
            if (crossedThreshold || drainingAtThreshold)
            {
                TriggerVoidPhasing();
            }
        }
    }

    private void SpawnVoidPhasingSpark()
    {
        Vector2 offset = Main.rand.NextVector2Circular(14f, 20f);
        Vector2 vel = -Player.velocity * 0.25f + Main.rand.NextVector2Circular(0.8f, 0.8f);
        Color col = Main.rand.NextBool()
            ? new Color(185, 95, 255, 210)
            : new Color(245, 55, 110, 200);
        WeepParticles.SpawnNaught<VoidSparkPrt>(
            Player.whoAmI,
            Player.MountedCenter + offset,
            vel,
            col,
            0.7f
        );
    }

    private void UpdateCharmBuffTimers()
    {
        if (ThunderCoreBuffTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
            ThunderCoreBuffTimer--;

        UpdateEmancipatorCritTimer();
        UpdateSiphonMoveSpeedTimer();

        if (!NihilityTimeStopSystem.IsFrozen)
            ChrysosDebug.TickPassiveCooldown(ref FleetingStepDreamCooldown);

        UpdateFleetingStepTimer();
    }

    private void UpdateEmancipatorCritTimer()
    {
        if (!Player.active || Player.dead || Player.ghost || !HasEmancipatorWill)
        {
            EmancipatorCritBuffTimer = 0;
            return;
        }

        if (EmancipatorCritBuffTimer <= 0 || IsInUltimate || NihilityTimeStopSystem.IsFrozen)
            return;

        EmancipatorCritBuffTimer--;
        if (!Main.dedServ && Player.whoAmI == Main.myPlayer && EmancipatorCritBuffTimer % 10 == 0)
        {
            Vector2 offset = Main.rand.NextVector2Circular(26f, 34f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.4f, 0.4f),
                Main.rand.NextFloat(-1.4f, -0.5f)
            );
            Color col = Main.rand.NextBool() ? new Color(255, 45, 75) : new Color(255, 195, 75);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.58f
            );
        }
    }

    private void UpdateSiphonMoveSpeedTimer()
    {
        if (!Player.active || Player.dead || Player.ghost || !HasDepartedSiphon)
        {
            SiphonMoveSpeedTimer = 0;
            return;
        }

        if (SiphonMoveSpeedTimer <= 0 || IsInUltimate || NihilityTimeStopSystem.IsFrozen)
            return;

        SiphonMoveSpeedTimer--;
        if (
            !Main.dedServ
            && Player.whoAmI == Main.myPlayer
            && Player.velocity.LengthSquared() > 4f
            && SiphonMoveSpeedTimer % 5 == 0
        )
        {
            Vector2 offset = Main.rand.NextVector2Circular(12f, 16f);
            Vector2 vel = -Player.velocity * 0.2f + Main.rand.NextVector2Circular(0.6f, 0.6f);
            Color col = Main.rand.NextBool()
                ? new Color(255, 75, 115, 220)
                : new Color(235, 30, 65, 210);
            WeepParticles.SpawnNaught<VoidSparkPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.65f
            );
        }
    }

    private void UpdateFleetingStepTimer()
    {
        if (!Player.active || Player.dead || Player.ghost || !HasFleetingStep)
        {
            FleetingStepSlowTimer = 0;
            return;
        }

        if (FleetingStepSlowTimer <= 0 || NihilityTimeStopSystem.IsFrozen)
            return;

        if (--FleetingStepSlowTimer == 0)
            GlobalProjectiles.FleetingStepSystem.WindowExpired(Player.whoAmI);

        if (!Main.dedServ && Player.whoAmI == Main.myPlayer && FleetingStepSlowTimer % 8 == 0)
        {
            Vector2 offset = Main.rand.NextVector2Circular(34f, 38f);
            var vel = new Vector2(
                Main.rand.NextFloat(-0.6f, 0.6f),
                Main.rand.NextFloat(-1.2f, -0.3f)
            );
            Color col = Main.rand.NextBool()
                ? new Color(238, 26, 56, 220)
                : new Color(185, 45, 255, 210);
            WeepParticles.SpawnNaught<CrimsonPetalPrt>(
                Player.whoAmI,
                Player.MountedCenter + offset,
                vel,
                col,
                0.65f
            );
        }
    }
}
