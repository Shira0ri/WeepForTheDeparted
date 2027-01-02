using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

public partial class NaughtPlayer : ModPlayer
{
    public void StartUltimateRecastCooldown() =>
        UltimateRecastCooldown = ChrysosDebug.AbilityCooldown(
            WeepBalance.Active.UltimateRecastCooldownTicks
        );

    public int GetEffectiveDashCooldownTicks() =>
        NaughtCombatMath.GetEffectiveDashCooldownTicks(
            GetMeleeAttackSpeed(),
            HasFleetingStep,
            HasMirageWeft
        );

    public int GetEffectiveDashRecastCooldownTicks() =>
        NaughtCombatMath.GetEffectiveDashRecastCooldownTicks(GetMeleeAttackSpeed());

    public bool CanCastFlashStep() =>
        Dash.CanCastPrecheck()
        && (
            ChrysosDebug.BypassActiveLocks
            || (!IsInUltimate && CasterProjectile.Find<NaughtDash>(Player.whoAmI) == null)
        );

    internal int ConsumeDashCharge() =>
        Dash.ConsumeCharge(GetEffectiveDashCooldownTicks(), GetEffectiveDashRecastCooldownTicks());

    public bool CanTriggerRedOniBossEncounter() => Charms.CanTriggerRedOniBossEncounter;

    public void MarkRedOniBossEncounterTriggered() => Charms.MarkRedOniBossEncounterTriggered();

    public void TryTriggerRedOniOpener()
    {
        if (
            !WeepNet.Authority
            || !Player.active
            || Player.dead
            || Player.ghost
            || !HasRedOniTrace
            || !HasNaughtInInventory()
        )
            return;

        Charms.MarkRedOniBossEncounterTriggered();
        int openerDream = Math.Clamp(WeepBalance.Active.RedOniOpenerDream, 0, MaxSlashedDream);
        if (SlashedDream < openerDream)
            SlashedDream = openerDream;
        Charms.ArmRedOniKnotPrimed();
        EmitRedOniOpenerCue(Player.MountedCenter);
    }

    internal bool TryConsumeRedOniRailPayload(
        IReadOnlyList<NPC> struckTargets,
        Action<NPC, int>? deliverKnots = null
    )
    {
        if (!WeepNet.Authority || !Charms.RedOniKnotPrimed)
            return false;

        NPC? winner = CrimsonKnotTargeting.SelectRedOniRailWinner(
            struckTargets,
            Player.MountedCenter
        );
        if (winner == null)
            return false;

        Charms.ClearRedOniKnotPrimed();
        int knotCount = WeepBalance.Active.RedOniOpenerKnots;
        if (deliverKnots != null)
        {
            deliverKnots(winner, knotCount);
            return true;
        }

        CrimsonKnotGlobalNpc.AddKnot(winner, knotCount, this);
        WeepCueRouter.EmitTransferBeam(this, Player.MountedCenter, winner);
        EmitRedOniOpenerCue(winner.Center);
        if (Main.netMode == NetmodeID.Server)
            PublishState(force: true);
        return true;
    }

    private void EmitRedOniOpenerCue(Vector2 position)
    {
        if (Main.netMode == NetmodeID.Server)
            WeepCueRouter.Emit(this, WeepCueId.RedOniOpener, position);
        else
            PlayRedOniOpenerSoundClient(position);
    }

    internal static void PlayRedOniOpenerSoundClient(Vector2 pos) =>
        NaughtClientSync.PlayRedOniOpenerSound(pos);

    internal static void PlayOctoboltCycleRewardSoundClient(Vector2 pos) =>
        NaughtClientSync.PlayOctoboltCycleRewardSound(pos);

    private void TriggerVoidPhasing()
    {
        if (!WeepNet.Authority)
            return;

        Charms.ActivateVoidPhasing();
        AddSlashedDream(WeepBalance.Active.RainleafDreamGrant);
        WeepCueRouter.Emit(this, WeepCueId.DreamGain, Player.Center, variant: 1);

        if (Main.netMode == NetmodeID.Server)
        {
            PublishState(force: true);
            SendVitals(1, 0);
        }
        else if (Main.netMode == NetmodeID.SinglePlayer && !Main.dedServ)
        {
            ClientSync.LatchVoidPhasingAndBurst(
                Player.whoAmI,
                Player.MountedCenter,
                VoidPhasingTimer
            );
        }
    }

    private void ResetStillWaterOnDamage()
    {
        if (Charms.ResetStillWaterOnDamage() && Player.whoAmI == Main.myPlayer && !Main.dedServ)
            NaughtClientSync.SpawnStillWaterBreakFx(
                Player.whoAmI,
                Player.Center,
                Player.MountedCenter
            );
    }

    internal void MarkE2CombatActivity(NPC target, int damageDone)
    {
        if (damageDone <= 0)
            return;

        if (target != null && (target.type == NPCID.TargetDummy || target.friendly))
            return;

        Charms.MarkE2CombatActivity();
    }

    private int TrySelectNaughtHotbarSlot() => NaughtCombatMath.TrySelectNaughtHotbarSlot(Player);
}
