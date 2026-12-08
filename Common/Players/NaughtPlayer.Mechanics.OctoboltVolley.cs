using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		private void CollectCloneAnchors(Vector2 triggerPos, List<Vector2> anchors, List<int> slots)
		{
			cloneGatherScratch.Clear();
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			bool hasTriggerNear = false;

			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || CasterProjectile.Slot(p) != Player.whoAmI || p.type != cloneType || p.ModProjectile is not NaughtClone clone)
					continue;

				if (!HasShadowMarionette && (clone.SyncDissipating || clone.SuppressCycleOnKill || clone.IsBeingCollected || p.timeLeft > 2))
					continue;

				if (Vector2.DistanceSquared(p.Center, triggerPos) < 16f)
					hasTriggerNear = true;

				cloneGatherScratch.Add((clone.SpawnSequence, p.Center, i));
			}

			if (!hasTriggerNear)
				cloneGatherScratch.Add((0u, triggerPos, -1));

			cloneGatherScratch.Sort(static (a, b) => a.Seq.CompareTo(b.Seq));
			for (int i = 0; i < cloneGatherScratch.Count; i++)
			{
				anchors.Add(cloneGatherScratch[i].Pos);
				slots.Add(cloneGatherScratch[i].Slot);
			}
		}

		private bool TryDispatchNextCycleStep()
		{
			if (!cycleVolley.HasWork)
				return false;

			if (cycleVolley.Legs == null || cycleVolley.LegIndex >= cycleVolley.Legs.Count)
			{
				if (cycleVolley.PendingFinale)
					DispatchOctoboltFinale();
				else
				{
					ConsumeRemainingVolleyClones();
					GrantDeferredCycleRewards();
					ClearPendingCycleVolley();
				}
				return true;
			}

			NPC target = ResolveVolleyTarget();
			if (target == null)
			{
				ConsumeRemainingVolleyClones();
				GrantDeferredCycleRewards();
				ClearPendingCycleVolley();
				return false;
			}

			cycleVolley.FallbackTargetCenter = target.Center;
			if (!cycleVolley.LaunchedFirstClone)
			{
				cycleVolley.LaunchedFirstClone = true;
				LaunchCloneSlotNow(cycleVolley.LaunchCloneSlot);
			}

			int legIdx = cycleVolley.LegIndex++;
			CollectorLegPlan leg = cycleVolley.Legs[legIdx];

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

			ResolveLegGeometry(in leg, cutIdx, target.Center,
				out Vector2 segStart, out Vector2 midOffset, out Vector2 segEnd, out bool useWaypoint);

			if (leg.AbsorbCloneSlot >= 0)
			{
				cycleVolley.PendingAbsorbSlot = leg.AbsorbCloneSlot;
				cycleVolley.PendingAbsorbTimer = leg.TravelTicks;
			}

			int linger = ComputeRemainingTicksToFinale(legIdx) + 5;
			float escalate = cycleVolley.TotalCuts > 1
				? MathHelper.Clamp(cutIdx / (float)Math.Max(1, cycleVolley.TotalCuts - 1), 0f, 1f)
				: 1f;

			byte flags = 0;
			if (leg.StartWorldFixed) flags |= NaughtCycleSlash.FlagStartWorldFixed;
			if (leg.EndWorldFixed) flags |= NaughtCycleSlash.FlagEndWorldFixed;
			if (useWaypoint) flags |= NaughtCycleSlash.FlagHasWaypoint;
			if (leg.HasSpinRing) flags |= NaughtCycleSlash.FlagHasSpinRing;
			if (leg.IsFinalLunge) flags |= NaughtCycleSlash.FlagIsFinalLunge;
			if (leg.DealsDamage) flags |= NaughtCycleSlash.FlagDealsDamage;

			NaughtCycleSlash.Spawn(
				Player.GetSource_FromThis(),
				target,
				segStart,
				midOffset,
				segEnd,
				flags,
				leg.TravelTicks,
				leg.PauseTicks,
				leg.StrikeTick,
				leg.PoseVariant,
				escalate,
				linger,
				leg.DealsDamage ? cutDmg : 1,
				knockBack: 3.5f,
				Player.whoAmI,
				GetNaughtCritChance());

			bool hasMoreLegs = cycleVolley.LegIndex < cycleVolley.Legs.Count;
			cycleVolley.Cooldown = hasMoreLegs
				? leg.TravelTicks + leg.PauseTicks
				: leg.TravelTicks + WeepOctoboltTuning.FinaleTensionTicks;

			return true;
		}

		private int ComputeRemainingTicksToFinale(int fromLegIdx)
		{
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
			if (slot < 0 || slot >= Main.maxProjectiles || !Main.projectile[slot].active
				|| Main.projectile[slot].ModProjectile is not NaughtClone liveClone)
				return;

			cycleVolley.RewardOrigin = liveClone.Projectile.Center;
			liveClone.TriggerCollectorLaunch();
		}

		private void ConsumeCloneSlotNow(int slot)
		{
			if (slot < 0 || slot >= Main.maxProjectiles || !Main.projectile[slot].active
				|| Main.projectile[slot].ModProjectile is not NaughtClone liveClone)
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
				if (slot >= 0 && slot < Main.maxProjectiles && Main.projectile[slot].active
					&& Main.projectile[slot].ModProjectile is NaughtClone liveClone
					&& !liveClone.IsMarionetteIndefinite && !liveClone.IsBeingCollected && !liveClone.SyncDissipating)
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

			NPC target = ResolveVolleyTarget();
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
					GetNaughtCritChance());
			}

			ClearPendingCycleVolley();
		}

		private NPC ResolveVolleyTarget()
		{
			if (cycleVolley.TargetWhoAmI >= 0 && cycleVolley.TargetWhoAmI < Main.maxNPCs)
			{
				NPC candidate = Main.npc[cycleVolley.TargetWhoAmI];
				if (IsValidCycleSlashTarget(candidate))
					return candidate;
			}

			Vector2 searchOrigin = cycleVolley.RewardOrigin != Vector2.Zero ? cycleVolley.RewardOrigin : Player.MountedCenter;
			NPC found = FindCycleSlashTarget(searchOrigin) ?? FindCycleSlashTarget(Player.MountedCenter);
			cycleVolley.TargetWhoAmI = found?.whoAmI ?? -1;
			return found;
		}
	}
}
