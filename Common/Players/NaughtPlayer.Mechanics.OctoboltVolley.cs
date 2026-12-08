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

			if (cycleVolley.BaseCutsRemaining <= 0 && cycleVolley.BonusCutsRemaining <= 0)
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

			bool isBaseCut = cycleVolley.BaseCutsRemaining > 0;
			int cutDmg = isBaseCut ? cycleVolley.BaseCutDamage : cycleVolley.BonusCutDamage;
			if (isBaseCut)
				cycleVolley.BaseCutsRemaining--;
			else
				cycleVolley.BonusCutsRemaining--;

			int cutIdx = cycleVolley.IssuedCuts;
			cycleVolley.IssuedCuts++;
			int remainingCuts = cycleVolley.BaseCutsRemaining + cycleVolley.BonusCutsRemaining;
			bool isFinalCollectorPass = remainingCuts == 0;

			BuildCollectorSegment(cutIdx, target.Center, out Vector2 segStart, out Vector2 segEnd);
			ConsumeCloneAtSlot(cutIdx);

			int linger = remainingCuts * CycleSlashIntervalTicks + WeepOctoboltTuning.FinaleTensionTicks + 5;
			float escalate = cycleVolley.TotalCuts > 1
				? MathHelper.Clamp(cutIdx / (float)(cycleVolley.TotalCuts - 1), 0f, 1f)
				: 1f;

			NaughtCycleSlash.Spawn(
				Player.GetSource_FromThis(),
				target,
				segStart,
				segEnd,
				escalate,
				isFinalCollectorPass,
				linger,
				cutDmg,
				knockBack: 3.5f,
				Player.whoAmI,
				GetNaughtCritChance());

			cycleVolley.Cooldown = remainingCuts > 0
				? CycleSlashIntervalTicks
				: WeepOctoboltTuning.FinaleTensionTicks;

			return true;
		}

		private void ConsumeCloneAtSlot(int cutIdx)
		{
			if (cycleVolley.CloneSlots == null || cutIdx < 0 || cutIdx >= cycleVolley.CloneSlots.Count)
				return;

			int slot = cycleVolley.CloneSlots[cutIdx];
			if (slot >= 0 && slot < Main.maxProjectiles && Main.projectile[slot].active
				&& Main.projectile[slot].ModProjectile is NaughtClone liveClone)
			{
				cycleVolley.RewardOrigin = liveClone.Projectile.Center;
				liveClone.TriggerCollectionConsume();
			}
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

		private void BuildCollectorSegment(int cutIdx, Vector2 targetCenter, out Vector2 segStart, out Vector2 segEnd)
		{
			Vector2 dir;
			if (cycleVolley.CloneAnchors != null && cutIdx < cycleVolley.CloneAnchors.Count)
			{
				Vector2 toTarget = targetCenter - cycleVolley.CloneAnchors[cutIdx];
				float dist = toTarget.Length();
				dir = dist > 8f ? toTarget / dist : PickNextCycleSlashAngle().ToRotationVector2();
				float clampedBack = MathHelper.Clamp(dist, 155f, 440f);
				segStart = targetCenter - dir * clampedBack;
			}
			else
			{
				float ang = PickNextCycleSlashAngle();
				dir = ang.ToRotationVector2();
				float back = Main.rand.NextFloat(WeepOctoboltTuning.CollectorPerimeterMinPx, WeepOctoboltTuning.CollectorPerimeterMaxPx);
				segStart = targetCenter - dir * back;
			}

			segEnd = targetCenter + dir * Main.rand.NextFloat(165f, 225f);
		}
	}
}
