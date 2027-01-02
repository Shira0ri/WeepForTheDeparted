using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public override void PostUpdate()
    {
        if (!IsInUltimate)
            UltLockedSlot = -1;

        UpdateClientPresentation();

        if (!IsNaughtActive)
            Debuffs.ClearLastHitCount();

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

        if (Charms.RedOniBossEncounterTriggered || Charms.RedOniKnotPrimed)
            Charms.TickRedOniBossEncounterReset(
                frozen,
                CrimsonKnotTargeting.IsAnyBossAliveInWorld()
            );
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
        int cloneType = WeepProjectileKinds.NaughtCloneType;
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
        TryDispatchNextThunderBolt(NihilityTimeStopSystem.IsFrozen);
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
            && CrimsonKnotTargeting.IsAnyBossAliveNearby(Player.MountedCenter, 3600f);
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
