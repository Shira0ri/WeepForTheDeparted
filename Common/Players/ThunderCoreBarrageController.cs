using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;

namespace WeepForTheDeparted.Common.Players;

/// <summary>
/// Owned Thunder Core chain-lightning pulse queue, search-before-shock resolver,
/// and 3s empty-air hold scheduler. Pure 0-cycle leaf; caller spawns the projectile.
/// </summary>
internal sealed class ThunderCoreBarrageController
{
    private readonly List<NPC> aoeScratch = new(16);
    private int pendingPulses;
    private int cooldown;
    private int holdTicks;
    private int thunderCoreStacks;
    private WeepNpcRef primaryTarget;
    private DomainEligibilityParams domainEligibility;

    internal int PendingPulses => pendingPulses;
    internal int HoldTicks => holdTicks;
    internal int ThunderCoreStacks => thunderCoreStacks;
    internal DomainEligibilityParams DomainEligibility => domainEligibility;

    internal void Clear()
    {
        pendingPulses = 0;
        cooldown = 0;
        holdTicks = 0;
        thunderCoreStacks = 0;
        primaryTarget = default;
        domainEligibility = DomainEligibilityParams.None;
    }

    internal void Queue(
        int primaryTargetWhoAmI,
        int stacks = 0,
        DomainEligibilityParams eligibility = DomainEligibilityParams.None
    )
    {
        pendingPulses = WeepBalance.ThunderCorePulseCount;
        cooldown = 0;
        holdTicks = 0;
        thunderCoreStacks = Math.Clamp(stacks, 0, WeepBalance.ThunderCoreMaxStacks);
        primaryTarget = WeepNpcRef.Of(primaryTargetWhoAmI);
        domainEligibility = eligibility;
    }

    internal bool TryTickAndPreparePulse(
        Player player,
        bool frozen,
        out NPC? target,
        out int stacks,
        out DomainEligibilityParams eligibility
    ) =>
        TryTickAndPreparePulse(
            player.MountedCenter,
            frozen,
            out target,
            out stacks,
            out eligibility
        );

    internal bool TryTickAndPreparePulse(
        Vector2 playerMountedCenter,
        bool frozen,
        out NPC? target,
        out int stacks,
        out DomainEligibilityParams eligibility
    )
    {
        target = null;
        stacks = 0;
        eligibility = DomainEligibilityParams.None;

        if (pendingPulses <= 0 || frozen || ChrysosDebug.TickPassiveCooldown(ref cooldown))
            return false;

        NPC? resolved = ResolveTarget(playerMountedCenter);
        if (resolved == null)
        {
            holdTicks++;
            if (holdTicks >= WeepBalance.ThunderCoreHoldTimeoutTicks)
                Clear();
            return false;
        }

        holdTicks = 0;
        target = resolved;
        stacks = thunderCoreStacks;
        eligibility = domainEligibility;

        pendingPulses--;
        if (pendingPulses == 0)
            Clear();
        else
            cooldown = ChrysosDebug.PassiveCooldown(WeepBalance.ThunderCorePulseIntervalTicks);
        return true;
    }

    private NPC? ResolveTarget(Vector2 playerMountedCenter)
    {
        NPC? primary = primaryTarget.Resolve();
        if (
            primary != null
            && ChrysosTargeting.IsDamageableEnemyTarget(primary)
            && ChrysosTargeting.IsWithinCanonicalAoeBounds(playerMountedCenter, primary)
        )
            return primary;

        aoeScratch.Clear();
        ChrysosTargeting.CollectAoeTargets(
            playerMountedCenter,
            aoeScratch,
            out NPC? fallback,
            customRadiusPx: null,
            requireDamageable: true
        );
        aoeScratch.Clear();
        primaryTarget = WeepNpcRef.Of(fallback?.whoAmI ?? -1);
        return fallback;
    }
}
