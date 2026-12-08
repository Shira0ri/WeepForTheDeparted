using System;
using System.IO;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles.Charms
{
	public partial class VoidFissure : WeepProjectile
	{
		public const int PortalLifetime = 540; // 9.0 seconds @ 60 ticks/sec
		public const float PullRadius = 220f;
		public const float CoreHoldRadius = 26f;
		private const float QuadToRadiusRatio = 155f / 115f;
		public const int HitCooldownTicks = 24; // 2.5 hits/sec (22 hits over 9s)
		public const float SlowRatio = 0.35f;
		public const float FallbackBossSearchRange = 1800f;

		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/Naught";

		private static readonly uint[] lastPullTick = new uint[Main.maxNPCs];
		private static readonly uint[] lastDamageTick = new uint[Main.maxNPCs];
		private static readonly uint[] npcGenerations = new uint[Main.maxNPCs];

		private Vector2 anchorCenter;
		private Vector2 drift;
		private float portalSeed;
		private float portalRotation;
		private int age;
		private bool initialized;

		private bool IsFallbackPortal => Projectile.ai[0] >= 0.5f;

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public override void SetDefaults()
		{
			Projectile.width = 32;
			Projectile.height = 32;
			Projectile.friendly = true;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = PortalLifetime;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = HitCooldownTicks;
		}

		public override bool? CanDamage() => false;
		public override bool ShouldUpdatePosition() => false;

		public void Init(Vector2 portalCenter, float seed = 0f, float rotation = 0f, bool isFallbackPortal = false)
		{
			anchorCenter = portalCenter;
			Projectile.Center = portalCenter;
			portalSeed = seed > 0f ? seed : Main.rand.NextFloat(0.25f, 12f);
			portalRotation = rotation;
			if (isFallbackPortal)
			{
				Projectile.ai[0] = 1f;
			}
			initialized = true;
		}

		internal static void ClearCooldowns()
		{
			Array.Clear(lastPullTick);
			Array.Clear(lastDamageTick);
			Array.Clear(npcGenerations);
		}

		internal override void WriteState(BinaryWriter writer)
		{
			writer.WriteVector(anchorCenter);
			writer.WriteVector(drift);
			writer.Write(portalSeed);
			writer.Write(portalRotation);
			writer.Write((ushort)age);
			writer.Write((byte)(IsFallbackPortal ? 1 : 0));
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			Vector2 anchor = reader.ReadFiniteVector(), velocity = reader.ReadFiniteVector();
			float seed = reader.ReadSingle(), rotation = reader.ReadSingle();
			ushort elapsed = reader.ReadUInt16();
			byte flags = reader.ReadByte();
			if (!accepted || !float.IsFinite(seed) || !float.IsFinite(rotation) || elapsed > PortalLifetime || flags > 1)
				return;

			anchorCenter = anchor;
			drift = velocity;
			portalSeed = seed;
			portalRotation = rotation;
			age = elapsed;
			initialized = true;
		}

		public override void AI()
		{
			if (!initialized)
			{
				Init(Projectile.Center);
			}
			else
			{
				float driftSpeed = WeepBalance.Active.VoidHorizonFallbackDriftSpeed;
				drift = WeepNet.Authority ? Vector2.Zero : drift;
				if (WeepNet.Authority && IsFallbackPortal && driftSpeed > 0f && !NihilityTimeStopSystem.IsFrozen)
				{
					NPC nearestBoss = FindNearestBoss(anchorCenter, FallbackBossSearchRange);
					if (nearestBoss != null)
					{
						Vector2 toBoss = nearestBoss.Center - anchorCenter;
						float dist = toBoss.Length();
						if (dist > 1f)
						{
							float step = Math.Min(driftSpeed, dist);
							drift = (toBoss / dist) * step;
						}
					}
				}
				anchorCenter += drift;
				Projectile.Center = anchorCenter;
			}

			age++;

			NaughtPlayer naughtPlayer = Owner != null && Owner.active ? Owner.GetModPlayer<NaughtPlayer>() : null;
			bool canStrike = WeepNet.Authority;
			if (Main.netMode == NetmodeID.Server && age % 10 == 0 && IsFallbackPortal)
				Projectile.netUpdate = true;

			float damageRadius = WeepBalance.Active.VoidHorizonRadiusPx;
			float pullRadiusSq = PullRadius * PullRadius;
			float dmgRadiusSq = damageRadius * damageRadius;
			uint currentTick = Main.GameUpdateCount;

			for (int i = 0; canStrike && i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly)
					continue;

				uint generation = npc.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration;
				if (npcGenerations[i] != generation)
				{
					npcGenerations[i] = generation;
					lastPullTick[i] = lastDamageTick[i] = 0;
				}

				bool isDummy = npc.type == NPCID.TargetDummy;
				if (npc.dontTakeDamage && !isDummy)
					continue;

				Vector2 closestPoint = npc.Hitbox.ClosestPointInRect(anchorCenter);
				float closestDistSq = Vector2.DistanceSquared(anchorCenter, closestPoint);
				float centerDistSq = Vector2.DistanceSquared(anchorCenter, npc.Center);

				// 1. Vortex Crowd Control & Movement Slow (strictly non-boss, non-town, non-immortal, worm-safe)
				if (centerDistSq <= pullRadiusSq && IsValidCrowdControlTarget(npc))
				{
					// Prevent multiple overlapping portals from multiplying pull velocity
					if (lastPullTick[i] != currentTick)
					{
						lastPullTick[i] = currentTick;
						ApplyVortexPull(npc, (float)Math.Sqrt(centerDistSq));
						if (Main.netMode == NetmodeID.Server && currentTick % 10 == 0) npc.netUpdate = true;
					}

					if (closestDistSq <= dmgRadiusSq)
					{
						ApplyMovementSlow(npc);
					}
				}

				// 2. Continuous True Melee Damage (shared per-NPC cooldown prevents runaway overlap DPS)
				if (canStrike && closestDistSq <= dmgRadiusSq)
				{
					if (lastDamageTick[i] == 0 || currentTick - lastDamageTick[i] >= HitCooldownTicks)
					{
						lastDamageTick[i] = currentTick;
						StrikePortalTarget(npc, naughtPlayer, closestPoint);
					}
				}
			}

			// Ambient inward-spiraling void sparks
			if (!Main.dedServ && Main.rand.NextBool(3))
			{
				float angle = Main.rand.NextFloat(MathHelper.TwoPi);
				float spawnDist = Main.rand.NextFloat(damageRadius * 0.55f, PullRadius * 0.85f);
				Vector2 offset = angle.ToRotationVector2() * spawnDist;
				Vector2 inwardVel = (-offset).SafeNormalize(Vector2.Zero) * Main.rand.NextFloat(1.8f, 3.6f)
					+ new Vector2(-offset.Y, offset.X).SafeNormalize(Vector2.Zero) * 1.1f;
				Color col = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(238, 26, 56);
				WeepParticles.Spawn<VoidSparkPRT>(anchorCenter + offset, inwardVel, col, 0.65f);
			}

			if (!Main.dedServ)
				Lighting.AddLight(anchorCenter, new Vector3(0.38f, 0.06f, 0.30f));
		}

		private static NPC FindNearestBoss(Vector2 origin, float maxRange)
		{
			NPC best = null;
			float bestDistSq = maxRange * maxRange;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.immortal || npc.lifeMax <= 5)
					continue;

				bool isBoss = npc.boss
					|| NPCID.Sets.ShouldBeCountedAsBoss[npc.type]
					|| (npc.realLife >= 0 && npc.realLife < Main.maxNPCs && Main.npc[npc.realLife].active
						&& (Main.npc[npc.realLife].boss || NPCID.Sets.ShouldBeCountedAsBoss[Main.npc[npc.realLife].type]));
				if (!isBoss)
					continue;

				float dSq = Vector2.DistanceSquared(origin, npc.Center);
				if (dSq < bestDistSq)
				{
					bestDistSq = dSq;
					best = npc;
				}
			}

			return best;
		}

		private static bool IsValidCrowdControlTarget(NPC npc)
		{
			if (npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.townNPC || npc.isLikeATownNPC || npc.immortal || npc.type == NPCID.TargetDummy || npc.lifeMax <= 5)
				return false;

			if (npc.knockBackResist <= 0f)
				return false;

			// Multi-segment worm safety: never pull body/tail segments or any segment of a boss worm
			if (npc.realLife >= 0)
			{
				if (npc.realLife != npc.whoAmI)
					return false;

				NPC head = Main.npc[npc.realLife];
				if (!head.active || head.boss || NPCID.Sets.ShouldBeCountedAsBoss[head.type])
					return false;
			}

			return true;
		}

		private void ApplyVortexPull(NPC npc, float dist)
		{
			if (dist > CoreHoldRadius)
			{
				Vector2 dir = (anchorCenter - npc.Center) / dist;
				Vector2 tangent = new Vector2(-dir.Y, dir.X);
				float proximity = 1f - MathHelper.Clamp(dist / PullRadius, 0f, 1f);
				float pullSpeed = MathHelper.Lerp(1.6f, 4.6f, proximity);
				float swirlSpeed = 1.25f * proximity;
				float kbFactor = MathHelper.Clamp(npc.knockBackResist, 0.35f, 1f);

				Vector2 desiredVel = dir * (pullSpeed * kbFactor) + tangent * swirlSpeed;
				npc.velocity = Vector2.Lerp(npc.velocity, desiredVel, 0.14f);
			}
			else
			{
				npc.velocity *= 0.82f;
			}
		}

		private static void ApplyMovementSlow(NPC npc)
		{
			Vector2 moveDelta = npc.position - npc.oldPosition;
			if (moveDelta.LengthSquared() < 1600f)
			{
				npc.position.X -= moveDelta.X * SlowRatio;
				if (npc.noGravity)
				{
					npc.position.Y -= moveDelta.Y * SlowRatio;
				}
			}
		}

		private void StrikePortalTarget(NPC npc, NaughtPlayer naughtPlayer, Vector2 hitPos)
		{
			int strikeDamage = naughtPlayer != null
				? naughtPlayer.GetNaughtAbilityDamage(WeepBalance.Active.VoidHorizonDamageMult)
				: Math.Max(1, Projectile.damage);

			if (naughtPlayer != null)
			{
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
				naughtPlayer.StrikeNPC(npc, strikeDamage, hitDirection: 0, crit: null, knockBack: 0f, sourceProj: Projectile, isUltimate: true);
			}
			else
			{
				npc.SimpleStrikeNPC(strikeDamage, 0, false, 0f, WeepCompatibility.TrueMelee);
			}

			// BuffID.Slow has no vanilla NPC speed penalty, but is preserved for debuff-synergy triggers (AbyssGrip / E1)
			if (naughtPlayer != null && npc.active)
				AttributedNpcDebuffSystem.Apply(naughtPlayer.Player, npc, BuffID.Slow, 120);

			if (!Main.dedServ)
			{
				WeepParticles.Spawn<VoidSparkPRT>(hitPos, Main.rand.NextVector2Circular(3f, 3f), new Color(238, 26, 56), 0.72f);
			}
		}
	}
}
