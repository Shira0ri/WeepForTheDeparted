using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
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

        if (!WeepNet.Authority)
        {
            TickReplicaTimers();
            return;
        }

        if (Main.netMode == NetmodeID.Server && prevStatLife > 0 && Player.statLife < prevStatLife)
            Charms.MarkE2CombatActivity();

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
        bool frozen = NihilityTimeStopSystem.IsFrozen;
        if (!frozen)
        {
            if (Dash.TickAuthority(frozen: false))
                StartCloneChainFuse();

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

        if (Charms.RedOniBossEncounterTriggered)
            Charms.TickRedOniBossEncounterReset(frozen, IsAnyBossAliveInWorld());
    }

    private void UpdateRainleafPhasing()
    {
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        bool checkUlt =
            IsNaughtActive
            && HasRainleafPhasing
            && (VoidPhasingCooldown <= 1 || ChrysosDebug.NoPassiveCooldowns)
            && VoidPhasingTimer <= 1
            && playerAlive
            && prevStatLife > 0;
        Charms.TickRainleafAuthority(
            NihilityTimeStopSystem.IsFrozen,
            IsNaughtActive,
            checkUlt && IsInUltimate,
            playerAlive,
            prevStatLife,
            Player.statLife,
            GetRainleafThresholdHp(),
            out bool setImmuneNoBlink,
            out bool shouldTriggerVoidPhasing
        );
        if (setImmuneNoBlink)
            Player.immuneNoBlink = true;
        if (shouldTriggerVoidPhasing)
            TriggerVoidPhasing();
    }

    internal bool HandleRainleafTriggerRequestServer()
    {
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        if (
            !Charms.CanAcceptServerRainleafRequest(
                WeepNet.Authority,
                playerAlive,
                IsInUltimate,
                Player.statLife,
                GetRainleafThresholdHp(),
                IsNaughtActive
            )
        )
            return false;

        TriggerVoidPhasing();
        return true;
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
        bool playerAlive = Player.active && !Player.dead && !Player.ghost;
        bool needUlt =
            playerAlive
            && (
                (EmancipatorCritBuffTimer > 0 && HasEmancipatorWill)
                || (SiphonMoveSpeedTimer > 0 && HasDepartedSiphon)
            );
        if (
            Charms.TickCharmBuffTimersAuthority(
                NihilityTimeStopSystem.IsFrozen,
                playerAlive,
                needUlt && IsInUltimate
            )
        )
            GlobalProjectiles.FleetingStepSystem.WindowExpired(Player.whoAmI);
    }
}
