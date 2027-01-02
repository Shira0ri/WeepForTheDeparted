using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.GlobalProjectiles;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    private ChrysosSuspendedState suspendedState;

    internal bool HasActiveSuspendedState => suspendedState.IsActive;

    internal void ClearReplicaUltimateFlag() => NetSync.ReplicaUltimate = false;

    internal void ReleaseSuspendedStatePostUltimate() =>
        ChrysosSuspendedStateHelper.ReleaseSuspendedState(Player, ref suspendedState);

    internal void ClearKitTimersForBossStart()
    {
        UltLockedSlot = -1;
        ResetCooldownsAndVolleys();
    }

    private void ResetCommonTransientTimers()
    {
        UltLockedSlot = -1;
        ChrysosSuspendedStateHelper.ClearSuspendedPlayer(Player, ref suspendedState);
        lastKnownNaughtItem = null;
        fallbackNaughtItem = null;
        ResetUltVisualAndCameraState(immediateCamera: true);
        ClientSync.Reset();
        ResetCooldownsAndVolleys();
    }

    private void ResetCooldownsAndVolleys()
    {
        ClearPendingCycleVolley();
        ClearPendingThunderBarrage();
        LastCloneCycleFrame = 0;
        HasLastCloneCycleFrame = false;
        Dash.Reset();
        DomainCooldown = 0;
        DomainHoldTimer = 0;
        ExFollowUpCooldown = 0;
        UltimateRecastCooldown = 0;
        ResetCharmAndDebuffTimers();
    }

    private void ResetCharmAndDebuffTimers()
    {
        Debuffs.ResetTimers();
        if (Charms.ResetTransientTimers() && WeepNet.Authority)
            FleetingStepSystem.WindowExpired(Player.whoAmI);
        prevStatLife = Player.statLife;
    }

    public override void OnEnterWorld()
    {
        if (Main.netMode == NetmodeID.MultiplayerClient)
            Charms.PreferredLoadout ??= Charms.CaptureLoadout();
        SlashedDream = OverflowDream = 0;
        ResetCommonTransientTimers();
        Debuffs.AdvanceSession();
        ThunderBarrage.ResetIds();

        if (WeepNet.Authority && HasRedOniTrace)
            TryTriggerRedOniOpener(applyKnots: HasNaughtInInventory());
    }

    public override void OnRespawn()
    {
        ResetCommonTransientTimers();

        if (WeepNet.Authority && HasRedOniTrace)
            TryTriggerRedOniOpener(applyKnots: HasNaughtInInventory());
    }

    public override void UpdateDead()
    {
        if (WeepNet.Authority && !IsInUltimate)
            DomainNet.Remove(this);
        DomainHoldTimer = 0;
        UltLockedSlot = -1;
        Debuffs.ClearLastHitCount();
        ChrysosSuspendedStateHelper.ClearSuspendedPlayer(Player, ref suspendedState);
        ResetUltVisualAndCameraState(immediateCamera: true);
    }

    public override void PlayerDisconnect()
    {
        if (WeepNet.Authority)
            DomainNet.Remove(this);
        FleetingStepSystem.OnPlayerDisconnect(Player.whoAmI);
        CrimsonKnotSystem.OnPlayerDisconnect(NetworkSession);
        CrimsonKnotGlobalNpc.OnPlayerDisconnect(this, NetworkSession, DebuffSession);
        ResetNetworkState();
        Charms.PreferredLoadout = null;
        SlashedDream = OverflowDream = 0;
        ClearPendingThunderBarrage();
        ResetCommonTransientTimers();
        Debuffs.AdvanceSession();
        ThunderBarrage.ResetIds();
    }

    public override void SetControls()
    {
        if (IsInUltimate)
        {
            ChrysosSuspendedStateHelper.LockSuspendedControls(Player, UltLockedSlot);
            Player.HotbarOffset = 0;
            Player.changeItem = -1;
        }
    }

    public override void PreUpdateBuffs()
    {
        if (IsInUltimate)
            ChrysosSuspendedStateHelper.FreezeBuffDurations(Player);
    }

    public bool IsInUltimate =>
        Main.netMode == NetmodeID.MultiplayerClient
            ? NetSync.ReplicaUltimate
                || CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI) != null
            : CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI) != null;

    public override bool ImmuneTo(
        PlayerDeathReason damageSource,
        int cooldownCounter,
        bool dodgeable
    ) =>
        IsInUltimate
        || Charms.IsPhaseImmune
        || base.ImmuneTo(damageSource, cooldownCounter, dodgeable);

    public override bool CanBeHitByNPC(NPC npc, ref int cooldownSlot) =>
        !IsInUltimate && !Charms.IsPhaseImmune && base.CanBeHitByNPC(npc, ref cooldownSlot);

    public override bool CanBeHitByProjectile(Projectile proj) =>
        !IsInUltimate && !Charms.IsPhaseImmune && base.CanBeHitByProjectile(proj);

    private int GetRainleafThresholdHp() =>
        Math.Max(1, (int)(Player.statLifeMax2 * WeepBalance.Active.RainleafLethalHpRatio));

    public override void ModifyHurt(ref Player.HurtModifiers modifiers)
    {
        if (IsInUltimate || Charms.IsPhaseImmune)
        {
            modifiers.FinalDamage *= 0f;
            modifiers.Cancel();
            return;
        }

        if (
            Main.netMode == NetmodeID.SinglePlayer
            && IsNaughtActive
            && HasRainleafPhasing
            && VoidPhasingCooldown <= 0
        )
        {
            modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
            {
                if (
                    VoidPhasingCooldown <= 0
                    && VoidPhasingTimer <= 0
                    && Player.statLife - info.Damage <= GetRainleafThresholdHp()
                )
                {
                    TriggerVoidPhasing();
                }
            };
        }

        if (HasStillWater && StillWaterFocusTimer > 0)
        {
            modifiers.ModifyHurtInfo += (ref Player.HurtInfo info) =>
            {
                if (info.Damage > 0)
                    ResetStillWaterOnDamage();
            };
        }

        base.ModifyHurt(ref modifiers);
    }

    public override void OnHurt(Player.HurtInfo info)
    {
        if (info.Damage > 0)
        {
            Charms.MarkE2CombatActivity();
            if (HasStillWater && StillWaterFocusTimer > 0)
                ResetStillWaterOnDamage();
            if (WeepNet.Authority)
                Charms.TookAuthoritativeHurtThisTick = true;
        }
    }

    public override bool PreKill(
        double damage,
        int hitDirection,
        bool pvp,
        ref bool playSound,
        ref bool genDust,
        ref PlayerDeathReason damageSource
    )
    {
        if (IsInUltimate || Charms.IsPhaseImmune)
        {
            if (Player.statLife <= 0)
            {
                Player.statLife = Charms.IsPhaseImmune ? GetRainleafThresholdHp() : 1;
                if (Main.netMode == NetmodeID.Server)
                    SendVitals(1, 0);
            }
            return false;
        }

        if (IsNaughtActive && HasRainleafPhasing && VoidPhasingCooldown <= 0)
        {
            int thresholdHp = GetRainleafThresholdHp();
            if (Player.statLife < thresholdHp)
                Player.statLife = thresholdHp;
            if (WeepNet.Authority)
            {
                TriggerVoidPhasing();
                if (Main.netMode == NetmodeID.Server)
                    SendVitals(1, 0);
            }
            else if (Main.netMode == NetmodeID.MultiplayerClient && Player.whoAmI == Main.myPlayer)
            {
                Charms.ClientRainleafGraceTicks = 15;
                NetMessage.SendData(MessageID.PlayerLifeMana, -1, -1, null, Player.whoAmI);
                SendInput(64);
            }
            return false;
        }

        return base.PreKill(
            damage,
            hitDirection,
            pvp,
            ref playSound,
            ref genDust,
            ref damageSource
        );
    }

    public override void UpdateBadLifeRegen()
    {
        if (IsInUltimate || Charms.IsPhaseImmune)
        {
            Player.lifeRegen = Math.Max(Player.lifeRegen, 0);
            Player.lifeRegenCount = Math.Max(Player.lifeRegenCount, 0);
        }
    }

    public override void NaturalLifeRegen(ref float regen)
    {
        if (IsInUltimate)
            ChrysosSuspendedStateHelper.FreezeRegen(Player, ref suspendedState, ref regen);
    }

    public override void PreUpdateMovement()
    {
        PredictDash();
        if (IsInUltimate)
        {
            Player.velocity = Vector2.Zero;
            Player.gravity = 0f;
        }
    }
}
