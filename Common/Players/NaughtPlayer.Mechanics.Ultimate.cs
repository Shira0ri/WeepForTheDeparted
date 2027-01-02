using System;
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
    public bool TryActivateUltimate()
    {
        if (!CanActivateUltimate())
            return false;

        if (IsInUltimate)
            CasterProjectile.Find<SlashedDreamUltimate>(Player.whoAmI)?.Projectile.Kill();

        FlushPendingOctoboltCycle();
        bool isPartial = DomainNet.BeginUlt(this);
        UltLockedSlot = IsNaughtHeld ? Player.selectedItem : TrySelectNaughtHotbarSlot();
        ChrysosSuspendedStateHelper.BeginSuspendedRelease(Player);

        int projIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            Player.MountedCenter,
            Vector2.Zero,
            ModContent.ProjectileType<SlashedDreamUltimate>(),
            GetNaughtAbilityDamage(),
            8f,
            Player.whoAmI
        );
        if (projIdx >= 0 && projIdx < Main.maxProjectiles)
        {
            ConfigureSpawnedUltimate(Main.projectile[projIdx], isPartial);
            return true;
        }

        if (Main.netMode != NetmodeID.SinglePlayer || isPartial)
            DomainNet.EndUlt(this, isPartial);
        UltLockedSlot = -1;
        ChrysosSuspendedStateHelper.ClearSuspendedPlayer(Player);
        return false;
    }

    private bool CanActivateUltimate()
    {
        if (
            !WeepNet.Authority
            || !Player.active
            || Player.dead
            || Player.ghost
            || Player.CCed
            || !IsNaughtActive
            || SlashedDream < MaxSlashedDream
            || (!ChrysosDebug.NoAbilityCooldowns && UltimateRecastCooldown > 0)
        )
            return false;

        return !IsInUltimate || ChrysosDebug.BypassActiveLocks;
    }

    private void ConfigureSpawnedUltimate(Projectile proj, bool isPartial)
    {
        ExFollowUpCooldown = 0;
        proj.CritChance = GetNaughtCritChance();
        if (proj.ModProjectile is SlashedDreamUltimate ult)
            ult.IsPartialDomain = isPartial;
        ChrysosUltEnergy.NotifyUltCastServer(Player.whoAmI, NihilityProgression.AcheronHeirKey);
        NotifyBladeModUltimateCast();
    }

    public bool TryLaunchExFollowUp(
        NPC triggerTarget,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    )
    {
        if (!CanLaunchExFollowUp() || triggerTarget == null || !triggerTarget.active)
            return false;

        NPC anchor = CrimsonKnotTargeting.ResolveKnotAnchor(triggerTarget) ?? triggerTarget;
        if (
            !anchor.active
            || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNpc>(out var knotData)
            || knotData.CrimsonKnotStacks <= 0
        )
            return false;

        float maxTriggerDistSq =
            WeepBalance.ExFollowUpTriggerMaxDistPx * WeepBalance.ExFollowUpTriggerMaxDistPx;
        if (Vector2.DistanceSquared(Player.MountedCenter, anchor.Center) > maxTriggerDistSq)
            return false;

        Vector2 toTarget = anchor.Center - Player.MountedCenter;
        float fallbackX = Player.direction >= 0 ? 1f : -1f;
        Vector2 dir =
            toTarget.LengthSquared() > 0.01f
                ? Vector2.Normalize(toTarget)
                : new Vector2(fallbackX, 0f);

        int projIdx = CasterProjectile.Spawn(
            Player.GetSource_FromThis(),
            Player.MountedCenter,
            dir * NaughtExWave.InitialSpeed,
            ModContent.ProjectileType<NaughtExWave>(),
            GetNaughtDamage(WeepBalance.Active.ExFollowUpAoeMult),
            4f,
            Player.whoAmI,
            ai0: NaughtExWave.PhaseWave,
            ai1: anchor.whoAmI
        );
        if (projIdx < 0 || projIdx >= Main.maxProjectiles)
            return false;

        if (Main.projectile[projIdx].ModProjectile is NaughtExWave wave)
        {
            wave.DomainEligibilityParams = eligibility;
            wave.InitializeFollowUp(
                Player.MountedCenter,
                anchor.whoAmI,
                anchor.Center,
                IsTargetInAnyDomainForE4(Player.MountedCenter)
            );
        }

        ExFollowUpCooldown = ChrysosDebug.AbilityCooldown(
            WeepBalance.Active.ExFollowUpCooldownTicks
        );
        return true;
    }

    private bool CanLaunchExFollowUp() =>
        WeepNet.Authority
        && HasEidolonHorizon
        && Player.active
        && !Player.dead
        && !Player.ghost
        && !IsInUltimate
        && HasNaughtInInventory()
        && (ChrysosDebug.NoAbilityCooldowns || ExFollowUpCooldown <= 0);

    private void NotifyBladeModUltimateCast()
    {
        if (bladeUltimateCastId >= int.MaxValue)
            return;

        bladeUltimateCastId++;
        LegacyBladeCompatBridge.NotifyAllyUltCast(Player, Player.Center, bladeUltimateCastId);
    }

    public void AddSlashedDream(int amount = 1)
    {
        if (!WeepNet.Authority || amount <= 0)
            return;

        int prevDream = SlashedDream;
        for (int i = 0; i < amount; i++)
        {
            if (SlashedDream < MaxSlashedDream)
                SlashedDream++;
            else if (OverflowDream < CurrentMaxOverflowDream)
                OverflowDream++;
        }

        if (!Main.dedServ && prevDream < MaxSlashedDream && SlashedDream >= MaxSlashedDream)
            NaughtClientSync.PlaySlashedDreamFullSound(Player.MountedCenter);
    }

    internal bool CanAwardDebuffDream(
        NaughtPlayer inflictor,
        int debuffType,
        ulong applicationTick
    ) => Debuffs.CanAwardDream(ReferenceEquals(inflictor, this), debuffType, applicationTick);

    internal bool TryAwardDebuffDream(NaughtPlayer inflictor, int debuffType, ulong applicationTick)
    {
        bool isSharedDebuff = LegacyBladeCompatBridge.IsSharedDebuff(debuffType);
        if (
            !Debuffs.TryConsumeDreamCooldown(
                ReferenceEquals(inflictor, this),
                debuffType,
                isSharedDebuff,
                applicationTick
            )
        )
            return false;

        AddSlashedDream(1);
        return true;
    }
}
