using System;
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

    public void TryTriggerRedOniOpener(bool applyKnots = true)
    {
        if (!WeepNet.Authority || !HasRedOniTrace)
            return;

        int floor = WeepBalance.Active.RedOniOpenerFloor;
        bool gainedDream = false;
        if (SlashedDream < floor)
        {
            SlashedDream = floor;
            gainedDream = true;
        }

        bool appliedKnots = false;
        if (applyKnots)
        {
            NPC? target = FindHighestHpEnemy(Player.MountedCenter, 1800f, ignoreMaxedKnots: true);
            if (target != null && target.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData))
            {
                int toAdd = Math.Max(0, floor - knotData.CrimsonKnotStacks);
                if (toAdd > 0)
                {
                    CrimsonKnotGlobalNpc.AddKnot(target, toAdd, this);
                    WeepCueRouter.EmitTransferBeam(this, Player.MountedCenter, target);
                    appliedKnots = true;
                }
            }
        }

        if (gainedDream || appliedKnots)
        {
            if (Main.netMode == NetmodeID.Server)
                WeepCueRouter.Emit(this, WeepCueId.RedOniOpener, Player.MountedCenter);
            else
                PlayRedOniOpenerSoundClient(Player.MountedCenter);
        }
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

    internal int TrySelectNaughtHotbarSlot() => NaughtCombatMath.TrySelectNaughtHotbarSlot(Player);
}
