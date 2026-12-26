using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players;

internal sealed partial class OctoboltVolleyController
{
    private void CollectCloneAnchors(
        Vector2 triggerPos,
        List<Vector2> anchors,
        List<int> slots,
        List<byte> poses,
        List<sbyte> facings
    )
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
                (
                    clone.SpawnSequence,
                    clone.Projectile.Center,
                    clone.Projectile.whoAmI,
                    clone.PoseVariant,
                    (sbyte)(clone.SnapshotDirection >= 0 ? 1 : -1)
                )
            );
        });

        if (!hasTriggerNear)
            cloneGatherScratch.Add(
                (0u, triggerPos, -1, 0, (sbyte)(Player.direction >= 0 ? 1 : -1))
            );

        cloneGatherScratch.Sort(static (a, b) => a.Seq.CompareTo(b.Seq));
        for (int i = 0; i < cloneGatherScratch.Count; i++)
        {
            anchors.Add(cloneGatherScratch[i].Pos);
            slots.Add(cloneGatherScratch[i].Slot);
            poses.Add(cloneGatherScratch[i].Pose);
            facings.Add(cloneGatherScratch[i].Facing);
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
            ? leg.TravelTicks
            : owner.ScaleAbilityTicks(WeepOctoboltTuning.FinaleTensionTicks, minTicks: 2);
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
        if (leg.IsFinalClone)
        {
            cycleVolley.BaseCutsRemaining = 0;
            cycleVolley.BonusCutsRemaining = 0;
        }
        else if (leg.DealsDamage)
        {
            if (cycleVolley.BaseCutsRemaining > 0)
                cycleVolley.BaseCutsRemaining--;
            else if (cycleVolley.BonusCutsRemaining > 0)
                cycleVolley.BonusCutsRemaining--;
        }

        int legCount = cycleVolley.Legs?.Count ?? 1;

        if (leg.AbsorbCloneSlot >= 0)
        {
            cycleVolley.PendingAbsorbSlot = leg.AbsorbCloneSlot;
            cycleVolley.PendingAbsorbTimer = leg.TravelTicks;
        }

        int ticksUntilFinale = owner.ScaleAbilityTicks(
            WeepOctoboltTuning.FinaleTensionTicks,
            minTicks: 2
        );
        if (cycleVolley.Legs != null)
        {
            for (int j = legIdx; j < legCount - 1; j++)
                ticksUntilFinale += cycleVolley.Legs[j].TravelTicks;
        }

        int linger = Math.Max(
            (int)leg.TravelTicks,
            ticksUntilFinale + WeepOctoboltTuning.CollectorSeamSnapTicks
        );
        float escalate =
            legCount > 1 ? MathHelper.Clamp(legIdx / (float)Math.Max(1, legCount - 1), 0f, 1f) : 1f;
        byte srcPosePacked = NaughtCycleSlash.PackPose(leg.SrcPoseVariant, leg.SrcFacing);
        byte dstPosePacked = NaughtCycleSlash.PackPose(leg.DstPoseVariant, leg.DstFacing);

        NaughtCycleSlash.Spawn(
            Player.GetSource_FromThis(),
            target,
            leg.StartWorld,
            Vector2.Zero,
            leg.EndWorld,
            BuildLegFlags(leg),
            leg.TravelTicks,
            dstPosePacked,
            leg.StrikeTick,
            srcPosePacked,
            escalate,
            linger,
            leg.DealsDamage ? leg.Damage : 1,
            knockBack: 3.5f,
            Player.whoAmI,
            owner.GetNaughtCritChance(),
            leg.SeamAngle
        );
    }

    private static byte BuildLegFlags(CollectorLegPlan leg)
    {
        byte flags = NaughtCycleSlash.FlagStartWorldFixed | NaughtCycleSlash.FlagEndWorldFixed;
        if (leg.IsFinalClone)
            flags |= NaughtCycleSlash.FlagIsFinalLunge;
        if (leg.DealsDamage)
            flags |= NaughtCycleSlash.FlagDealsDamage;
        return flags;
    }

    private bool IsOriginalClone(int slot) =>
        cycleVolley.CloneIdentities != null
        && cycleVolley.CloneIdentities.TryGetValue(slot, out var original)
        && Main.projectile[slot].active
        && Main.projectile[slot].type == ModContent.ProjectileType<NaughtClone>()
        && Main.projectile[slot].owner == original.Owner
        && Main.projectile[slot].identity == original.Identity
        && CasterProjectile.Slot(Main.projectile[slot]) == Player.whoAmI;

    private void LaunchCloneSlotNow(int slot)
    {
        if (
            slot < 0
            || slot >= Main.maxProjectiles
            || !IsOriginalClone(slot)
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
            || !IsOriginalClone(slot)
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
                && IsOriginalClone(slot)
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
        NPC? candidate = cycleVolley.TargetRef.Resolve();
        if (candidate != null && NaughtPlayer.IsValidCycleSlashTarget(candidate))
            return candidate;

        Vector2 searchOrigin =
            cycleVolley.RewardOrigin != Vector2.Zero
                ? cycleVolley.RewardOrigin
                : Player.MountedCenter;
        NPC? found = owner.FindCycleSlashTarget(searchOrigin, cycleVolley.DashHitCounts)
            ?? owner.FindCycleSlashTarget(Player.MountedCenter, cycleVolley.DashHitCounts);
        cycleVolley.TargetRef = WeepNpcRef.Of(found?.whoAmI ?? -1);
        return found;
    }
}
