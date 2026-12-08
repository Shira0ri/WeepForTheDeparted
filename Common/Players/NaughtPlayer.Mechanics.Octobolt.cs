using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		private struct CycleVolleyState
		{
			public List<Vector2> CloneAnchors;
			public List<int> CloneSlots;
			public byte Tier;
			public int BaseCutsRemaining;
			public int BonusCutsRemaining;
			public int TotalCuts;
			public int IssuedCuts;
			public int Cooldown;
			public int TargetWhoAmI;
			public Vector2 FallbackTargetCenter;
			public int BaseCutDamage;
			public int BonusCutDamage;
			public int FinalePrimaryDamage;
			public int FinaleSplashDamage;
			public float FinaleRadius;
			public bool PendingFinale;

			public readonly bool HasWork => BaseCutsRemaining > 0 || BonusCutsRemaining > 0 || PendingFinale;
		}

		private CycleVolleyState cycleVolley;
		private static readonly List<(uint Seq, Vector2 Pos, int Slot)> cloneGatherScratch = new(8);

		private void ClearPendingCycleVolley()
		{
			cycleVolley.CloneAnchors?.Clear();
			cycleVolley.CloneSlots?.Clear();
			cycleVolley.Tier = 0;
			cycleVolley.BaseCutsRemaining = 0;
			cycleVolley.BonusCutsRemaining = 0;
			cycleVolley.TotalCuts = 0;
			cycleVolley.IssuedCuts = 0;
			cycleVolley.Cooldown = 0;
			cycleVolley.TargetWhoAmI = -1;
			cycleVolley.FallbackTargetCenter = Vector2.Zero;
			cycleVolley.BaseCutDamage = 0;
			cycleVolley.BonusCutDamage = 0;
			cycleVolley.FinalePrimaryDamage = 0;
			cycleVolley.FinaleSplashDamage = 0;
			cycleVolley.FinaleRadius = 0f;
			cycleVolley.PendingFinale = false;
		}

		private void UpdatePendingCycleVolley()
		{
			if (!cycleVolley.HasWork || NihilityTimeStopSystem.IsFrozen)
				return;

			if (cycleVolley.Cooldown > 0)
				cycleVolley.Cooldown--;

			if (cycleVolley.Cooldown <= 0)
				TryDispatchNextCycleStep();
		}

		public void OnCloneCycleComplete(Vector2 clonePosition, int expiringCloneCount = 1)
		{
			if (Main.GameUpdateCount == LastCloneCycleFrame)
				return;

			LastCloneCycleFrame = (int)Main.GameUpdateCount;
			expiringCloneCount = Math.Max(1, expiringCloneCount);

			if (cycleVolley.PendingFinale && WeepNet.Authority)
				DispatchOctoboltFinale();

			AddSlashedDream(1);

			NPC knotTarget = FindHighestHpEnemy(clonePosition, 1800f, ignoreMaxedKnots: true);
			if (knotTarget != null)
			{
				int knotStacks = 1 + (HasNamelessDecoy ? 1 : 0);
				CrimsonKnotGlobalNPC.AddKnot(knotTarget, knotStacks, knotTarget.Center, this);
				CrimsonKnotTransferBeam.SpawnBeam(Player.GetSource_FromThis(), clonePosition, knotTarget.whoAmI);
			}

			NaughtBalanceProfile profile = WeepBalance.Active;
			float unit = HasEidolon5 ? profile.E5CycleSlashDamageMult : profile.CycleSlashDamageMult;
			int tier = Math.Clamp(expiringCloneCount, 1, 3);
			float baseTotalMult = (tier >= 3 ? 4f : tier) * unit;
			int baseCuts = tier;
			float baseCutMult = (0.30f * baseTotalMult) / baseCuts;
			float finaleMult = 0.70f * baseTotalMult;
			int bonusCuts = (HasEidolon6 ? 1 : 0) + (HasNamelessDecoy ? Math.Min(expiringCloneCount, profile.NamelessDecoyBonusSlashCap) : 0);

			NPC slashTarget = FindCycleSlashTarget(clonePosition);
			if (slashTarget != null)
			{
				QueueOctoboltVolley(clonePosition, tier, baseCuts, bonusCuts, baseCutMult, unit, finaleMult, profile, slashTarget);
				if (!NihilityTimeStopSystem.IsFrozen && WeepNet.Authority)
					TryDispatchNextCycleStep();
			}

			SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.65f, Pitch = 0.35f }, clonePosition);

			if (HasShadowCrucible)
				CrimsonKnotGlobalNPC.DetonateShadowCrucibles(this);
		}

		private void QueueOctoboltVolley(
			Vector2 triggerPos,
			int tier,
			int baseCuts,
			int bonusCuts,
			float baseCutMult,
			float bonusCutMult,
			float finaleMult,
			NaughtBalanceProfile profile,
			NPC target)
		{
			cycleVolley.CloneAnchors ??= new List<Vector2>(8);
			cycleVolley.CloneSlots ??= new List<int>(8);
			cycleVolley.CloneAnchors.Clear();
			cycleVolley.CloneSlots.Clear();

			CollectCloneAnchors(triggerPos, cycleVolley.CloneAnchors, cycleVolley.CloneSlots);

			cycleVolley.Tier = (byte)tier;
			cycleVolley.BaseCutsRemaining = baseCuts;
			cycleVolley.BonusCutsRemaining = bonusCuts;
			cycleVolley.TotalCuts = baseCuts + bonusCuts;
			cycleVolley.IssuedCuts = 0;
			cycleVolley.Cooldown = 0;
			cycleVolley.TargetWhoAmI = target.whoAmI;
			cycleVolley.FallbackTargetCenter = target.Center;
			cycleVolley.BaseCutDamage = Math.Max(1, GetNaughtAbilityDamage(baseCutMult));
			cycleVolley.BonusCutDamage = Math.Max(1, GetNaughtAbilityDamage(bonusCutMult));
			cycleVolley.FinalePrimaryDamage = Math.Max(1, GetNaughtAbilityDamage(finaleMult));
			cycleVolley.FinaleSplashDamage = Math.Max(1, (int)MathF.Round(cycleVolley.FinalePrimaryDamage * profile.OctoboltRiftSplashRatio));
			cycleVolley.FinaleRadius = profile.OctoboltRiftRadiiPx[tier - 1];
			cycleVolley.PendingFinale = true;
		}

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

				if (!HasShadowMarionette && (clone.SyncDissipating || clone.SuppressCycleOnKill || p.timeLeft > 2))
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
				return true;
			}

			NPC target = ResolveVolleyTarget();
			if (target == null)
			{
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

			if (cutIdx < cycleVolley.CloneSlots.Count)
			{
				int slot = cycleVolley.CloneSlots[cutIdx];
				if (slot >= 0 && slot < Main.maxProjectiles && Main.projectile[slot].active
					&& Main.projectile[slot].ModProjectile is NaughtClone liveClone)
				{
					liveClone.TriggerCollectionPulse();
				}
			}

			int linger = remainingCuts * CycleSlashIntervalTicks + WeepOctoboltTuning.FinaleTensionTicks + 6;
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

		private void DispatchOctoboltFinale()
		{
			if (!cycleVolley.PendingFinale)
				return;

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

			NPC found = FindCycleSlashTarget(Player.MountedCenter);
			cycleVolley.TargetWhoAmI = found?.whoAmI ?? -1;
			return found;
		}

		private void BuildCollectorSegment(int cutIdx, Vector2 targetCenter, out Vector2 segStart, out Vector2 segEnd)
		{
			Vector2 dir;
			if (cutIdx < cycleVolley.CloneAnchors.Count)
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
