using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

internal sealed partial class OctoboltVolleyController
{
    private void CollectCloneAnchors(Vector2 triggerPos, List<Vector2> anchors, List<int> slots)
    {
        cloneGatherScratch.Clear();
        bool hasTriggerNear = false;

        NaughtClone.ForEachOwnerClone(Player.whoAmI, clone =>
        {
            if (
                !owner.HasShadowMarionette
                && (
                    clone.SyncDissipating
                    || clone.SuppressCycleOnKill
                    || clone.IsBeingCollected
                    || clone.Projectile.timeLeft > 2
                )
            )
                return;

            if (Vector2.DistanceSquared(clone.Projectile.Center, triggerPos) < 16f)
                hasTriggerNear = true;

            cloneGatherScratch.Add(
                (clone.SpawnSequence, clone.Projectile.Center, clone.Projectile.whoAmI)
            );
        });

        if (!hasTriggerNear)
            cloneGatherScratch.Add((0u, triggerPos, -1));

        cloneGatherScratch.Sort(static (a, b) => a.Seq.CompareTo(b.Seq));
        for (int i = 0; i < cloneGatherScratch.Count; i++)
        {
            anchors.Add(cloneGatherScratch[i].Pos);
            slots.Add(cloneGatherScratch[i].Slot);
        }
    }

    private void TryDispatchNextCycleStep()
    {
        if (!cycleVolley.HasWork)
            return;

        if (cycleVolley.Legs == null || cycleVolley.LegIndex >= cycleVolley.Legs.Count)
        {
            CompleteLegSequence();
            return;
        }

        NPC? target = ResolveVolleyTarget();
        if (target == null)
        {
            ConsumeRemainingVolleyClones();
            GrantDeferredCycleRewards();
            ClearVolleyState();
            return;
        }

        cycleVolley.FallbackTargetCenter = target.Center;
        if (!cycleVolley.LaunchedFirstClone)
        {
            cycleVolley.LaunchedFirstClone = true;
            LaunchCloneSlotNow(cycleVolley.LaunchCloneSlot);
        }

        int legIdx = cycleVolley.LegIndex++;
        CollectorLegPlan leg = cycleVolley.Legs[legIdx];
        SpawnCollectorLegSlash(target, leg, legIdx);

        bool hasMoreLegs = cycleVolley.LegIndex < cycleVolley.Legs.Count;
        cycleVolley.Cooldown = hasMoreLegs
            ? leg.TravelTicks + leg.PauseTicks
            : leg.TravelTicks + WeepOctoboltTuning.FinaleTensionTicks;
    }

    private void CompleteLegSequence()
    {
        if (cycleVolley.PendingFinale)
        {
            DispatchOctoboltFinale();
            return;
        }

        ConsumeRemainingVolleyClones();
        GrantDeferredCycleRewards();
        ClearVolleyState();
    }

    private void SpawnCollectorLegSlash(NPC target, CollectorLegPlan leg, int legIdx)
    {
        if (leg.DealsDamage)
        {
            if (!leg.IsBonusCut && cycleVolley.BaseCutsRemaining > 0)
                cycleVolley.BaseCutsRemaining--;
            else if (cycleVolley.BonusCutsRemaining > 0)
                cycleVolley.BonusCutsRemaining--;
            else if (cycleVolley.BaseCutsRemaining > 0)
                cycleVolley.BaseCutsRemaining--;
        }

        int cutIdx = leg.DealsDamage ? cycleVolley.IssuedCuts++ : cycleVolley.IssuedCuts;
        int cutDmg = leg.IsBonusCut ? cycleVolley.BonusCutDamage : cycleVolley.BaseCutDamage;

        ResolveLegGeometry(
            leg,
            cutIdx,
            target.Center,
            out Vector2 segStart,
            out Vector2 midOffset,
            out Vector2 segEnd,
            out bool useWaypoint
        );

        if (leg.AbsorbCloneSlot >= 0)
        {
            cycleVolley.PendingAbsorbSlot = leg.AbsorbCloneSlot;
            cycleVolley.PendingAbsorbTimer = leg.TravelTicks;
        }

        int linger = ComputeRemainingTicksToFinale(legIdx) + 5;
        float escalate =
            cycleVolley.TotalCuts > 1
                ? MathHelper.Clamp(cutIdx / (float)Math.Max(1, cycleVolley.TotalCuts - 1), 0f, 1f)
                : 1f;
        NaughtCycleSlash.Spawn(
            Player.GetSource_FromThis(),
            target,
            segStart,
            midOffset,
            segEnd,
            BuildLegFlags(leg, useWaypoint),
            leg.TravelTicks,
            leg.PauseTicks,
            leg.StrikeTick,
            leg.PoseVariant,
            escalate,
            linger,
            leg.DealsDamage ? cutDmg : 1,
            knockBack: 3.5f,
            Player.whoAmI,
            owner.GetNaughtCritChance()
        );
    }

    private static byte BuildLegFlags(CollectorLegPlan leg, bool useWaypoint)
    {
        byte flags = 0;
        if (leg.StartWorldFixed)
            flags |= NaughtCycleSlash.FlagStartWorldFixed;
        if (leg.EndWorldFixed)
            flags |= NaughtCycleSlash.FlagEndWorldFixed;
        if (useWaypoint)
            flags |= NaughtCycleSlash.FlagHasWaypoint;
        if (leg.HasSpinRing)
            flags |= NaughtCycleSlash.FlagHasSpinRing;
        if (leg.IsFinalLunge)
            flags |= NaughtCycleSlash.FlagIsFinalLunge;
        if (leg.DealsDamage)
            flags |= NaughtCycleSlash.FlagDealsDamage;
        return flags;
    }

    private int ComputeRemainingTicksToFinale(int fromLegIdx)
    {
        if (cycleVolley.Legs == null)
            return WeepOctoboltTuning.FinaleTensionTicks;

        int ticks = WeepOctoboltTuning.FinaleTensionTicks;
        int lastIdx = cycleVolley.Legs.Count - 1;
        for (int i = fromLegIdx; i <= lastIdx; i++)
        {
            ticks += cycleVolley.Legs[i].TravelTicks;
            if (i < lastIdx)
                ticks += cycleVolley.Legs[i].PauseTicks;
        }
        return ticks;
    }

    private void LaunchCloneSlotNow(int slot)
    {
        if (
            slot < 0
            || slot >= Main.maxProjectiles
            || !Main.projectile[slot].active
            || Main.projectile[slot].ModProjectile is not NaughtClone liveClone
        )
            return;

        cycleVolley.RewardOrigin = liveClone.Projectile.Center;
        liveClone.TriggerCollectorLaunch();
    }

    private void ConsumeCloneSlotNow(int slot)
    {
        if (
            slot < 0
            || slot >= Main.maxProjectiles
            || !Main.projectile[slot].active
            || Main.projectile[slot].ModProjectile is not NaughtClone liveClone
        )
            return;

        cycleVolley.RewardOrigin = liveClone.Projectile.Center;
        liveClone.TriggerCollectionConsume();
    }

    private void ConsumeRemainingVolleyClones()
    {
        if (cycleVolley.CloneSlots == null)
            return;

        for (int i = 0; i < cycleVolley.CloneSlots.Count; i++)
        {
            int slot = cycleVolley.CloneSlots[i];
            if (
                slot >= 0
                && slot < Main.maxProjectiles
                && Main.projectile[slot].active
                && Main.projectile[slot].ModProjectile is NaughtClone liveClone
                && !liveClone.IsMarionetteIndefinite
                && !liveClone.IsBeingCollected
                && !liveClone.SyncDissipating
            )
            {
                liveClone.TriggerCollectionConsume();
            }
        }
    }

    private void DispatchOctoboltFinale()
    {
        if (!cycleVolley.PendingFinale)
            return;

        ConsumeRemainingVolleyClones();
        GrantDeferredCycleRewards();

        NPC? target = ResolveVolleyTarget();
        Vector2 center = target != null ? target.Center : cycleVolley.FallbackTargetCenter;
        if (target != null || center != Vector2.Zero)
        {
            OctoboltCrossRift.Spawn(
                Player.GetSource_FromThis(),
                target,
                center,
                cycleVolley.Tier,
                cycleVolley.FinaleRadius,
                cycleVolley.FinalePrimaryDamage,
                cycleVolley.FinaleSplashDamage,
                knockBack: 5.5f,
                Player.whoAmI,
                owner.GetNaughtCritChance()
            );
        }

        ClearVolleyState();
    }

    private NPC? ResolveVolleyTarget()
    {
        if (cycleVolley.TargetWhoAmI >= 0 && cycleVolley.TargetWhoAmI < Main.maxNPCs)
        {
            NPC candidate = Main.npc[cycleVolley.TargetWhoAmI];
            if (NaughtPlayer.IsValidCycleSlashTarget(candidate))
                return candidate;
        }

        Vector2 searchOrigin =
            cycleVolley.RewardOrigin != Vector2.Zero
                ? cycleVolley.RewardOrigin
                : Player.MountedCenter;
        NPC? found = owner.FindCycleSlashTarget(searchOrigin)
            ?? owner.FindCycleSlashTarget(Player.MountedCenter);
        cycleVolley.TargetWhoAmI = found?.whoAmI ?? -1;
        return found;
    }
}
