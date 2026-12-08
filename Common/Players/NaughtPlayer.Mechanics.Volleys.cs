using System;
using ChrysosLib;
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
			thunderBoltCooldown = pendingThunderBolts > 0 ? ChrysosDebug.PassiveCooldown(ThunderBoltIntervalTicks) : 0;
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
