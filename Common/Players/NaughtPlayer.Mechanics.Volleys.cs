using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		public void ClearPendingThunderBarrage()
		{
			pendingThunderBolts = 0;
			thunderBoltCooldown = 0;
			thunderPrimaryTargetWhoAmI = -1;
			thunderFallbackOrigin = Vector2.Zero;
		}

		public void QueueThunderCoreBarrage(int primaryTargetWhoAmI, Vector2 fallbackOrigin)
		{
			pendingThunderBolts = ThunderBoltTotalCount;
			thunderBoltCooldown = 0;
			thunderPrimaryTargetWhoAmI = primaryTargetWhoAmI;
			thunderFallbackOrigin = fallbackOrigin;
			thunderBarrageId++;
		}

		private void TryDispatchNextThunderBolt()
		{
			if (pendingThunderBolts <= 0)
				return;

			NPC target = null;
			if (thunderPrimaryTargetWhoAmI >= 0 && thunderPrimaryTargetWhoAmI < Main.maxNPCs)
			{
				NPC candidate = Main.npc[thunderPrimaryTargetWhoAmI];
				if (candidate.active && !candidate.friendly && (!candidate.dontTakeDamage || candidate.type == NPCID.TargetDummy))
				{
					target = candidate;
				}
			}

			if (target == null)
			{
				float bestDistSq = 1600f * 1600f;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC candidate = Main.npc[i];
					if (candidate.active && !candidate.friendly && (!candidate.dontTakeDamage || candidate.type == NPCID.TargetDummy))
					{
						float dSq = Vector2.DistanceSquared(Player.MountedCenter, candidate.Center);
						if (dSq < bestDistSq)
						{
							bestDistSq = dSq;
							target = candidate;
						}
					}
				}
				thunderPrimaryTargetWhoAmI = target?.whoAmI ?? -1;
			}

			Vector2 baseOrigin = target != null
				? target.Center
				: (thunderFallbackOrigin != Vector2.Zero ? thunderFallbackOrigin : Player.Center + new Vector2(Player.direction * 200f, 0f));

			Vector2 strikePos = baseOrigin + new Vector2(Main.rand.NextFloat(-68f, 68f), Main.rand.NextFloat(-24f, 24f));
			int boltDamage = GetNaughtAbilityDamage(WeepBalance.Active.ThunderCoreBoltMult);
			int boltIdx = CasterProjectile.Spawn(Player.GetSource_FromThis(), strikePos, Vector2.Zero,
				ModContent.ProjectileType<ThunderCoreBolt>(), boltDamage, 4f, Player.whoAmI, ai0: thunderBarrageId);
			if (boltIdx >= 0 && boltIdx < Main.maxProjectiles && Main.projectile[boltIdx].ModProjectile is ThunderCoreBolt bolt)
			{
				bolt.Init(strikePos);
			}

			pendingThunderBolts--;
			thunderBoltCooldown = pendingThunderBolts > 0 ? ThunderBoltIntervalTicks : 0;
		}

		public void OnCloneCycleComplete(Vector2 clonePosition, int expiringCloneCount = 1)
		{
			if (Main.GameUpdateCount == LastCloneCycleFrame)
				return;

			LastCloneCycleFrame = (int)Main.GameUpdateCount;
			expiringCloneCount = Math.Max(1, expiringCloneCount);

			AddSlashedDream(1);

			NPC knotTarget = FindHighestHpEnemy(clonePosition, 1800f, ignoreMaxedKnots: true);
			if (knotTarget != null)
			{
				int knotStacks = 1 + (HasNamelessDecoy ? 1 : 0);
				CrimsonKnotGlobalNPC.AddKnot(knotTarget, knotStacks, knotTarget.Center, this);
				CrimsonKnotTransferBeam.SpawnBeam(Player.GetSource_FromThis(), clonePosition, knotTarget.whoAmI);
			}

			int baseSlashCount = (expiringCloneCount >= 3 ? 4 : Math.Max(1, expiringCloneCount)) + (HasEidolon6 ? 1 : 0);
			int bonusSlashes = HasNamelessDecoy
				? Math.Min(expiringCloneCount, WeepBalance.Active.NamelessDecoyBonusSlashCap)
				: 0;
			int totalSlashes = baseSlashCount + bonusSlashes;
			NPC slashTarget = FindCycleSlashTarget(clonePosition);
			if (slashTarget != null)
			{
				QueueCycleSlashVolley(totalSlashes, slashTarget.whoAmI);

				if (!NihilityTimeStopSystem.IsFrozen && WeepNet.Authority)
				{
					TryDispatchNextCycleSlash();
				}
			}

			SoundEngine.PlaySound(SoundID.Item29 with { Volume = 0.65f, Pitch = 0.35f }, clonePosition);

			if (HasShadowCrucible)
			{
				CrimsonKnotGlobalNPC.DetonateShadowCrucibles(this);
			}
		}

		private void ClearPendingCycleVolley()
		{
			pendingCycleSlashes = 0;
			totalCycleSlashes = 0;
			issuedCycleSlashes = 0;
			cycleSlashCooldown = 0;
			cycleSlashTargetWhoAmI = -1;
		}

		private void QueueCycleSlashVolley(int slashCount, int targetWhoAmI)
		{
			if (slashCount <= 0)
				return;

			if (pendingCycleSlashes <= 0)
			{
				issuedCycleSlashes = 0;
				cycleSlashCooldown = 0;
			}

			pendingCycleSlashes += slashCount;
			totalCycleSlashes = issuedCycleSlashes + pendingCycleSlashes;
			cycleSlashTargetWhoAmI = targetWhoAmI;
		}

		private bool TryDispatchNextCycleSlash()
		{
			if (pendingCycleSlashes <= 0)
				return false;

			NPC target = null;
			if (cycleSlashTargetWhoAmI >= 0 && cycleSlashTargetWhoAmI < Main.maxNPCs)
			{
				NPC candidate = Main.npc[cycleSlashTargetWhoAmI];
				if (IsValidCycleSlashTarget(candidate))
				{
					target = candidate;
				}
			}

			if (target == null)
			{
				target = FindCycleSlashTarget(Player.MountedCenter);
				cycleSlashTargetWhoAmI = target?.whoAmI ?? -1;
			}

			if (target == null)
			{
				ClearPendingCycleVolley();
				return false;
			}

			float rollAngle = PickNextCycleSlashAngle();
			cycleSlashFlip = -cycleSlashFlip;
			float escalate = totalCycleSlashes > 1
				? MathHelper.Clamp(issuedCycleSlashes / (float)(totalCycleSlashes - 1), 0f, 1f)
				: 0f;

			NaughtBalanceProfile profile = WeepBalance.Active;
			float slashMult = HasEidolon5 ? profile.E5CycleSlashDamageMult : profile.CycleSlashDamageMult;
			int damage = GetNaughtAbilityDamage(slashMult);
			int critChance = GetNaughtCritChance();

			NaughtCycleSlash.Spawn(
				Player.GetSource_FromThis(),
				target,
				rollAngle,
				cycleSlashFlip,
				escalate,
				damage,
				knockBack: 3.5f,
				Player.whoAmI,
				critChance);

			issuedCycleSlashes++;
			pendingCycleSlashes--;
			if (pendingCycleSlashes > 0)
			{
				cycleSlashCooldown = CycleSlashIntervalTicks;
			}
			else
			{
				ClearPendingCycleVolley();
			}

			return true;
		}

		private float PickNextCycleSlashAngle()
		{
			float angle;
			if (lastCycleSlashAngle < -900f)
			{
				angle = Main.rand.NextFloat(-MathHelper.Pi, MathHelper.Pi);
			}
			else
			{
				float step = Main.rand.NextFloat(0.95f, 1.85f) * (Main.rand.NextBool() ? 1f : -1f);
				angle = MathHelper.WrapAngle(lastCycleSlashAngle + step);
			}

			lastCycleSlashAngle = angle;
			return angle;
		}

		private static bool IsValidCycleSlashTarget(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.life <= 0)
				return false;

			if (npc.type == NPCID.TargetDummy)
				return true;

			if (npc.dontTakeDamage)
				return false;

			bool isBoss = CrimsonKnotGlobalNPC.IsBossTarget(npc);
			return isBoss || npc.CanBeChasedBy();
		}

		private NPC FindCycleSlashTarget(Vector2 preferredOrigin)
		{
			NPC target = FindHighestHpEnemy(preferredOrigin, 1800f, ignoreMaxedKnots: false, ignoreInvulnerable: true);
			if (IsValidCycleSlashTarget(target))
				return target;

			if (preferredOrigin != Player.MountedCenter)
			{
				target = FindHighestHpEnemy(Player.MountedCenter, 1800f, ignoreMaxedKnots: false, ignoreInvulnerable: true);
				if (IsValidCycleSlashTarget(target))
					return target;
			}

			return null;
		}

		public static NPC FindHighestHpEnemy(Vector2 searchOrigin, float maxDistance = 1800f, bool ignoreMaxedKnots = false, bool ignoreInvulnerable = false)
		{
			NPC target = null;
			int highestPriority = -1;
			int highestHp = 0;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC other = Main.npc[i];
				if (other.active && !other.friendly && !other.isLikeATownNPC && other.lifeMax > 5)
				{
					bool isDummy = other.type == NPCID.TargetDummy;
					bool isBoss = CrimsonKnotGlobalNPC.IsBossTarget(other);

					if (!other.CanBeChasedBy() && !isDummy && !isBoss)
						continue;

					if (ignoreInvulnerable && other.dontTakeDamage && !isDummy)
						continue;

					NPC knotAnchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(other);
					if (ignoreInvulnerable && knotAnchor != null && knotAnchor.dontTakeDamage && knotAnchor.type != NPCID.TargetDummy)
						continue;

					if (ignoreMaxedKnots)
					{
						var knotNPC = knotAnchor.GetGlobalNPC<CrimsonKnotGlobalNPC>();
						if (knotNPC != null && knotNPC.CrimsonKnotStacks >= CrimsonKnotGlobalNPC.MaxKnotStacks)
							continue;
					}

					float dist = Vector2.Distance(searchOrigin, other.Center);
					if (dist < maxDistance)
					{
						int priority = isBoss ? 2 : (!isDummy ? 1 : 0);
						if (priority > highestPriority || (priority == highestPriority && other.life > highestHp))
						{
							highestPriority = priority;
							highestHp = other.life;
							target = other;
						}
					}
				}
			}

			return target != null ? CrimsonKnotGlobalNPC.ResolveKnotAnchor(target) : null;
		}
	}
}
