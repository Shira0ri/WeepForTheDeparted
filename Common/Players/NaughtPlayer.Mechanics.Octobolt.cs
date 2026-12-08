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
			public List<CollectorLegPlan> Legs;
			public int LegIndex;
			public int LaunchCloneSlot;
			public bool LaunchedFirstClone;
			public int PendingAbsorbSlot;
			public int PendingAbsorbTimer;
			public Vector2 LastLegExitOffset;
			public byte Tier;
			public uint CycleId;
			public int StartDelay;
			public int BaseCutsRemaining;
			public int BonusCutsRemaining;
			public int TotalCuts;
			public int IssuedCuts;
			public int Cooldown;
			public int TargetWhoAmI;
			public Vector2 FallbackTargetCenter;
			public Vector2 RewardOrigin;
			public int BaseCutDamage;
			public int BonusCutDamage;
			public int FinalePrimaryDamage;
			public int FinaleSplashDamage;
			public float FinaleRadius;
			public bool PendingFinale;
			public bool PendingCycleRewards;

			public readonly bool HasWork => (Legs != null && LegIndex < Legs.Count)
				|| BaseCutsRemaining > 0 || BonusCutsRemaining > 0 || PendingFinale || PendingCycleRewards;
		}

		private CycleVolleyState cycleVolley;
		private uint lastScheduledCycleId;
		private uint lastConsumedCycleId;
		private static readonly List<(uint Seq, Vector2 Pos, int Slot)> cloneGatherScratch = new(8);

		private void ClearPendingCycleVolley()
		{
			cycleVolley.CloneAnchors?.Clear();
			cycleVolley.CloneSlots?.Clear();
			cycleVolley.Legs?.Clear();
			cycleVolley.LegIndex = 0;
			cycleVolley.LaunchCloneSlot = -1;
			cycleVolley.LaunchedFirstClone = false;
			cycleVolley.PendingAbsorbSlot = -1;
			cycleVolley.PendingAbsorbTimer = 0;
			cycleVolley.LastLegExitOffset = Vector2.Zero;
			cycleVolley.Tier = 0;
			cycleVolley.CycleId = 0;
			cycleVolley.StartDelay = 0;
			cycleVolley.BaseCutsRemaining = 0;
			cycleVolley.BonusCutsRemaining = 0;
			cycleVolley.TotalCuts = 0;
			cycleVolley.IssuedCuts = 0;
			cycleVolley.Cooldown = 0;
			cycleVolley.TargetWhoAmI = -1;
			cycleVolley.FallbackTargetCenter = Vector2.Zero;
			cycleVolley.RewardOrigin = Vector2.Zero;
			cycleVolley.BaseCutDamage = 0;
			cycleVolley.BonusCutDamage = 0;
			cycleVolley.FinalePrimaryDamage = 0;
			cycleVolley.FinaleSplashDamage = 0;
			cycleVolley.FinaleRadius = 0f;
			cycleVolley.PendingFinale = false;
			cycleVolley.PendingCycleRewards = false;
		}

		private void UpdatePendingCycleVolley()
		{
			if (!cycleVolley.HasWork || NihilityTimeStopSystem.IsFrozen)
				return;

			if (cycleVolley.StartDelay > 0)
			{
				cycleVolley.StartDelay--;
				if (cycleVolley.StartDelay > 0)
					return;
			}

			if (cycleVolley.PendingAbsorbTimer > 0)
			{
				cycleVolley.PendingAbsorbTimer--;
				if (cycleVolley.PendingAbsorbTimer == 0 && cycleVolley.PendingAbsorbSlot >= 0)
				{
					ConsumeCloneSlotNow(cycleVolley.PendingAbsorbSlot);
					cycleVolley.PendingAbsorbSlot = -1;
				}
			}

			if (cycleVolley.Cooldown > 0)
				cycleVolley.Cooldown--;

			if (cycleVolley.Cooldown <= 0)
				TryDispatchNextCycleStep();
		}

		internal void StartCloneChainFuse(int triggerProjWhoAmI = -1)
		{
			FlushPendingOctoboltCycle();

			int cloneType = ModContent.ProjectileType<NaughtClone>();
			var fuseClones = new List<(NaughtClone Clone, int Slot)>(8);
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == Player.whoAmI && p.type == cloneType
					&& p.ModProjectile is NaughtClone clone && !clone.IsMarionetteIndefinite && !clone.SyncDissipating && !clone.IsBeingCollected)
				{
					clone.AwaitingChainEnd = false;
					fuseClones.Add((clone, i));
				}
			}

			if (fuseClones.Count == 0)
				return;

			int totalCloneLifetime = ScheduleOctoboltCycleFromFuse(fuseClones);
			for (int i = 0; i < fuseClones.Count; i++)
			{
				(NaughtClone clone, int slot) = fuseClones[i];
				int offset = triggerProjWhoAmI >= 0 && slot > triggerProjWhoAmI ? 1 : 0;
				clone.Projectile.timeLeft = totalCloneLifetime + offset;
				if (Main.netMode == NetmodeID.Server)
					clone.Projectile.netUpdate = true;
			}
		}

		private int ScheduleOctoboltCycleFromFuse(List<(NaughtClone Clone, int Slot)> fuseClones)
		{
			fuseClones.Sort(static (a, b) => a.Clone.SpawnSequence.CompareTo(b.Clone.SpawnSequence));
			int count = fuseClones.Count;
			int tier = Math.Clamp(count, 1, 3);
			ComputeCycleMetrics(tier, count, out int baseCuts, out int bonusCuts,
				out float baseCutMult, out float bonusCutMult, out float finaleMult, out NaughtBalanceProfile profile);

			Vector2 rewardOrigin = fuseClones[^1].Clone.Projectile.Center;
			NPC slashTarget = FindCycleSlashTarget(rewardOrigin);

			cycleVolley.CloneAnchors ??= new List<Vector2>(8);
			cycleVolley.CloneSlots ??= new List<int>(8);
			cycleVolley.CloneAnchors.Clear();
			cycleVolley.CloneSlots.Clear();
			for (int i = 0; i < count; i++)
			{
				cycleVolley.CloneAnchors.Add(fuseClones[i].Clone.Projectile.Center);
				cycleVolley.CloneSlots.Add(fuseClones[i].Slot);
			}

			uint cycleId = fuseClones[0].Clone.CycleId;
			if (cycleId != 0)
				lastScheduledCycleId = cycleId;

			int holdTicks = WeepOctoboltTuning.CollectorInitialHoldTicks;
			PopulateVolleyParameters(tier, cycleId, holdTicks, baseCuts, bonusCuts, baseCutMult, bonusCutMult, finaleMult,
				profile, slashTarget, rewardOrigin, deferRewards: true);
			int totalCollectionTicks = BuildCollectorLegPlan(baseCuts, bonusCuts);

			return holdTicks + totalCollectionTicks + WeepOctoboltTuning.CollectorCloneBufferTicks;
		}

		public void OnCloneCycleComplete(Vector2 clonePosition, int expiringCloneCount = 1, uint cycleId = 0)
		{
			if (cycleId != 0 && (cycleId == lastScheduledCycleId || cycleId == lastConsumedCycleId))
				return;

			if (Main.GameUpdateCount == LastCloneCycleFrame)
				return;

			LastCloneCycleFrame = (int)Main.GameUpdateCount;
			if (cycleId != 0)
				lastConsumedCycleId = cycleId;

			expiringCloneCount = Math.Max(1, expiringCloneCount);

			if (cycleVolley.HasWork && WeepNet.Authority)
				FlushPendingOctoboltCycle();

			GrantCycleRewards(clonePosition);

			int tier = Math.Clamp(expiringCloneCount, 1, 3);
			ComputeCycleMetrics(tier, expiringCloneCount, out int baseCuts, out int bonusCuts,
				out float baseCutMult, out float bonusCutMult, out float finaleMult, out NaughtBalanceProfile profile);

			NPC slashTarget = FindCycleSlashTarget(clonePosition);
			if (slashTarget != null)
			{
				cycleVolley.CloneAnchors ??= new List<Vector2>(8);
				cycleVolley.CloneSlots ??= new List<int>(8);
				cycleVolley.CloneAnchors.Clear();
				cycleVolley.CloneSlots.Clear();
				CollectCloneAnchors(clonePosition, cycleVolley.CloneAnchors, cycleVolley.CloneSlots);

				PopulateVolleyParameters(tier, cycleId, startDelay: 0, baseCuts, bonusCuts, baseCutMult, bonusCutMult, finaleMult,
					profile, slashTarget, clonePosition, deferRewards: false);
				BuildCollectorLegPlan(baseCuts, bonusCuts);

				if (!NihilityTimeStopSystem.IsFrozen && WeepNet.Authority)
					TryDispatchNextCycleStep();
			}
		}

		public void FlushPendingOctoboltCycle()
		{
			if (!WeepNet.Authority || !cycleVolley.HasWork)
				return;

			int remainingCuts = cycleVolley.BaseCutsRemaining + cycleVolley.BonusCutsRemaining;
			if (remainingCuts > 0)
			{
				NPC target = ResolveVolleyTarget();
				if (target != null)
				{
					int hitDir = target.Center.X >= Player.MountedCenter.X ? 1 : -1;
					int totalFlushDmg = cycleVolley.BaseCutsRemaining * cycleVolley.BaseCutDamage
						+ cycleVolley.BonusCutsRemaining * cycleVolley.BonusCutDamage;
					if (totalFlushDmg > 0)
						StrikeNPC(target, totalFlushDmg, hitDir, crit: null, knockBack: 3.5f, isUltimate: false);
				}

				cycleVolley.BaseCutsRemaining = 0;
				cycleVolley.BonusCutsRemaining = 0;
			}

			if (cycleVolley.PendingFinale)
			{
				DispatchOctoboltFinale();
			}
			else
			{
				ConsumeRemainingVolleyClones();
				GrantDeferredCycleRewards();
				ClearPendingCycleVolley();
			}
		}

		private void ComputeCycleMetrics(
			int tier,
			int cloneCount,
			out int baseCuts,
			out int bonusCuts,
			out float baseCutMult,
			out float bonusCutMult,
			out float finaleMult,
			out NaughtBalanceProfile profile)
		{
			profile = WeepBalance.Active;
			float unit = HasEidolon5 ? profile.E5CycleSlashDamageMult : profile.CycleSlashDamageMult;
			float baseTotalMult = (tier >= 3 ? 4f : tier) * unit;
			baseCuts = tier;
			baseCutMult = (0.30f * baseTotalMult) / baseCuts;
			bonusCutMult = unit;
			finaleMult = 0.70f * baseTotalMult;
			bonusCuts = (HasEidolon6 ? 1 : 0) + (HasNamelessDecoy ? Math.Min(cloneCount, profile.NamelessDecoyBonusSlashCap) : 0);
		}

		private void PopulateVolleyParameters(
			int tier,
			uint cycleId,
			int startDelay,
			int baseCuts,
			int bonusCuts,
			float baseCutMult,
			float bonusCutMult,
			float finaleMult,
			NaughtBalanceProfile profile,
			NPC target,
			Vector2 rewardOrigin,
			bool deferRewards)
		{
			cycleVolley.Tier = (byte)tier;
			cycleVolley.CycleId = cycleId;
			cycleVolley.StartDelay = Math.Max(0, startDelay);
			cycleVolley.BaseCutsRemaining = baseCuts;
			cycleVolley.BonusCutsRemaining = bonusCuts;
			cycleVolley.TotalCuts = baseCuts + bonusCuts;
			cycleVolley.IssuedCuts = 0;
			cycleVolley.Cooldown = 0;
			cycleVolley.LegIndex = 0;
			cycleVolley.LaunchCloneSlot = -1;
			cycleVolley.LaunchedFirstClone = false;
			cycleVolley.PendingAbsorbSlot = -1;
			cycleVolley.PendingAbsorbTimer = 0;
			cycleVolley.LastLegExitOffset = Vector2.Zero;
			cycleVolley.TargetWhoAmI = target?.whoAmI ?? -1;
			cycleVolley.FallbackTargetCenter = target?.Center ?? rewardOrigin;
			cycleVolley.RewardOrigin = rewardOrigin;
			cycleVolley.BaseCutDamage = Math.Max(1, GetNaughtAbilityDamage(baseCutMult));
			cycleVolley.BonusCutDamage = Math.Max(1, GetNaughtAbilityDamage(bonusCutMult));
			cycleVolley.FinalePrimaryDamage = Math.Max(1, GetNaughtAbilityDamage(finaleMult));
			cycleVolley.FinaleSplashDamage = Math.Max(1, (int)MathF.Round(cycleVolley.FinalePrimaryDamage * profile.OctoboltRiftSplashRatio));
			cycleVolley.FinaleRadius = profile.OctoboltRiftRadiiPx[tier - 1];
			cycleVolley.PendingFinale = true;
			cycleVolley.PendingCycleRewards = deferRewards;
		}

		private void GrantDeferredCycleRewards()
		{
			if (!cycleVolley.PendingCycleRewards)
				return;

			cycleVolley.PendingCycleRewards = false;
			if (cycleVolley.CycleId != 0)
				lastConsumedCycleId = cycleVolley.CycleId;

			Vector2 origin = cycleVolley.RewardOrigin != Vector2.Zero ? cycleVolley.RewardOrigin : Player.MountedCenter;
			GrantCycleRewards(origin);
		}

		private void GrantCycleRewards(Vector2 origin)
		{
			AddSlashedDream(1);

			NPC knotTarget = FindHighestHpEnemy(origin, 1800f, ignoreMaxedKnots: true);
			if (knotTarget != null)
			{
				int knotStacks = 1 + (HasNamelessDecoy ? 1 : 0);
				CrimsonKnotGlobalNPC.AddKnot(knotTarget, knotStacks, knotTarget.Center, this);
				CrimsonKnotTransferBeam.SpawnBeam(Player.GetSource_FromThis(), origin, knotTarget.whoAmI);
			}

			SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.65f, Pitch = 0.35f }, origin);

			if (HasShadowCrucible)
				CrimsonKnotGlobalNPC.DetonateShadowCrucibles(this);
		}
	}
}
