using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtDash : WeepProjectile
	{
		private void InitializeDash()
		{
			initialized = true;
			startPos = Owner.position;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			(dashDir, targetPos) = FindPath(Owner, naughtPlayer.AimWorld);
			Owner.direction = dashDir.X >= 0 ? 1 : -1;
			var profile = WeepBalance.Active;

			// Consume charge first so dashChargeIndex and remaining charges/recast window are updated.
			dashChargeIndex = naughtPlayer.ConsumeDashCharge();

			// 1. Leave the decoy clone at the dash origin, then start the 2s fuse if the chain ended.
			if (WeepNet.Authority)
			{
				SpawnDashClone(naughtPlayer);
				if (naughtPlayer.DashCharges <= 0)
					naughtPlayer.StartCloneChainFuse(Projectile.whoAmI);
				SpawnDashTrail();
			}

			// 3. Play Onikiri's katana sprint audio!
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(naughtPlayer, 20, Owner.Center);
			else if (!Main.dedServ)
				SoundEngine.PlaySound(WeepSound.KatanaSprint with { Volume = 0.85f, Pitch = 0.05f }, Owner.MountedCenter);

			if (WeepNet.Authority)
			{
				// Mirage Weft: Maintain a single active thread controller while clones persist
				if (naughtPlayer.HasMirageWeft && !HasActiveMirageWeftThread(Owner.whoAmI))
				{
					int threadDmg = naughtPlayer.GetNaughtDamage(profile.MirageWeftDamageMult);
					int threadIdx = CasterProjectile.Spawn(
						Projectile.GetSource_FromThis(),
						Owner.Center,
						Vector2.Zero,
						ModContent.ProjectileType<MirageWeftThread>(),
						threadDmg,
						0f,
						Owner.whoAmI);
					if (threadIdx >= 0 && threadIdx < Main.maxProjectiles)
					{
						Main.projectile[threadIdx].CritChance = naughtPlayer.GetNaughtCritChance();
					}
				}

				// Dash-through True Melee slashes along the swept path + Fleeting Petal Step
				PerformDashThroughSlashes(naughtPlayer, checkSweptPath: true);
				TryTriggerFleetingStep(naughtPlayer, checkSweptPath: true);
			}
		}

		private void SpawnDashClone(NaughtPlayer naughtPlayer)
		{
			var profile = WeepBalance.Active;
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			int existingRemaining = -1;
			int maxClones = naughtPlayer.HasShadowMarionette
				? NaughtClone.MaxMarionetteClones
				: profile.BasekitMaxClones;
			var activeClones = new List<NaughtClone>(8);

			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == Owner.whoAmI && p.type == cloneType && p.ModProjectile is NaughtClone existingClone)
				{
					if (naughtPlayer.HasShadowMarionette)
					{
						activeClones.Add(existingClone);
					}
					else if (!existingClone.SyncDissipating)
					{
						// Account for Main.projectile update order so slot reuse never causes a 1-tick expiry desync
						int rem = p.timeLeft - (i > Projectile.whoAmI ? 1 : 0);
						if (rem > 0)
						{
							if (existingRemaining < 0)
							{
								existingRemaining = rem;
							}
							activeClones.Add(existingClone);
						}
					}
				}
			}

			if (activeClones.Count >= maxClones)
			{
				activeClones.Sort(static (a, b) =>
				{
					int seqCmp = a.SpawnSequence.CompareTo(b.SpawnSequence);
					return seqCmp != 0 ? seqCmp : a.Projectile.whoAmI.CompareTo(b.Projectile.whoAmI);
				});

				int toRemove = activeClones.Count - maxClones + 1;
				for (int r = 0; r < toRemove; r++)
				{
					activeClones[r].SuppressCycleOnKill = true;
					activeClones[r].Projectile.Kill();
				}
			}

			int cloneIdx = CasterProjectile.Spawn(
				Projectile.GetSource_FromThis(),
				Owner.position,
				Vector2.Zero,
				cloneType,
				0,
				0f,
				Owner.whoAmI
			);

			if (cloneIdx >= 0 && cloneIdx < Main.maxProjectiles && Main.projectile[cloneIdx].ModProjectile is NaughtClone clone)
			{
				if (naughtPlayer.HasShadowMarionette)
				{
					clone.IsMarionetteIndefinite = true;
					clone.AwaitingChainEnd = false;
					clone.Projectile.timeLeft = NaughtClone.DefaultLifetime;
				}
				else
				{
					bool awaiting = naughtPlayer.DashCharges > 0 && naughtPlayer.DashRecastWindow > 0;
					clone.AwaitingChainEnd = awaiting;
					foreach (NaughtClone existing in activeClones)
					{
						if (!existing.IsMarionetteIndefinite && !existing.SyncDissipating)
							existing.AwaitingChainEnd = awaiting;
					}

					int baseFuse = profile.CloneExpiryDelayTicks;
					int syncTime = existingRemaining > 0 && !awaiting
						? existingRemaining + (cloneIdx > Projectile.whoAmI ? 1 : 0)
						: baseFuse;
					clone.Projectile.timeLeft = Math.Max(1, syncTime);
				}

				clone.SpawnSequence = naughtPlayer.AllocateCloneSequence();
				clone.CycleId = existingRemaining > 0 && activeClones.Count > 0 ? activeClones[^1].CycleId : clone.SpawnSequence;
				clone.PoseVariant = (byte)(dashChargeIndex % 3);
				clone.CapturePose(Owner);
			}
		}

		private void SpawnDashTrail()
		{
			// 2. Spawn the OniKamui flowing spatial ribbon trail!
			int trailIdx = CasterProjectile.Spawn(
				Projectile.GetSource_FromThis(),
				(startPos + targetPos) * 0.5f,
				Vector2.Zero,
				ModContent.ProjectileType<NaughtDashTrail>(),
				0,
				0f,
				Owner.whoAmI
			);

			if (trailIdx >= 0 && trailIdx < Main.maxProjectiles && Main.projectile[trailIdx].ModProjectile is NaughtDashTrail trail)
			{
				Vector2 pStart = startPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
				Vector2 pEnd = targetPos + new Vector2(Owner.width * 0.5f, Owner.height * 0.5f);
				trail.InitTrail(pStart, pEnd, (byte)(dashChargeIndex % 3));
			}
		}

		private void PerformDashThroughSlashes(NaughtPlayer naughtPlayer, bool checkSweptPath)
		{
			if (naughtPlayer == null || !WeepNet.Authority)
				return;

			var profile = WeepBalance.Active;
			float mult = profile.DashSlashDamageMults[Math.Clamp(dashChargeIndex, 0, profile.DashSlashDamageMults.Length - 1)];
			int damage = naughtPlayer.GetNaughtDamage(mult);
			Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			int hitDir = dashDir.X < 0f ? -1 : 1;

			Vector2 halfSize = Owner.Size * 0.5f;
			Vector2 startCenter = startPos + halfSize;
			Vector2 endCenter = targetPos + halfSize;
			float sweepWidth = Math.Max(Owner.width, Owner.height) + 32f;
			Rectangle currentHitbox = Owner.Hitbox;
			currentHitbox.Inflate(16, 16);
			Rectangle startHitbox = new((int)startPos.X - 16, (int)startPos.Y - 16, Owner.width + 32, Owner.height + 32);
			Rectangle endHitbox = new((int)targetPos.X - 16, (int)targetPos.Y - 16, Owner.width + 32, Owner.height + 32);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5
					|| (npc.dontTakeDamage && npc.type != NPCID.TargetDummy) || hitNPCs.Contains(npc.whoAmI))
					continue;

				bool hit;
				if (checkSweptPath)
				{
					float collisionPoint = 0f;
					hit = startHitbox.Intersects(npc.Hitbox)
						|| endHitbox.Intersects(npc.Hitbox)
						|| (startCenter != endCenter && Collision.CheckAABBvLineCollision(
							npc.Hitbox.TopLeft(), npc.Hitbox.Size(), startCenter, endCenter, sweepWidth, ref collisionPoint));
				}
				else
				{
					hit = currentHitbox.Intersects(npc.Hitbox);
				}

				if (!hit)
					continue;

				hitNPCs.Add(npc.whoAmI);
				naughtPlayer.StrikeNPC(npc, damage, hitDir, crit: null, knockBack: 4f, sourceProj: Projectile);

				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(naughtPlayer, 22, npc.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f + 0.08f * dashChargeIndex }, npc.Center);

				if (!Main.dedServ)
				{
					// Crisp Octobolt violet X-cut spark burst on dash-through impact
					Vector2 cutA = dashDir.RotatedBy(MathHelper.PiOver4);
					Vector2 cutB = dashDir.RotatedBy(-MathHelper.PiOver4);
					for (int s = 0; s < 10; s++)
					{
						Vector2 axis = (s % 2 == 0) ? cutA : cutB;
						float sign = (s % 4 < 2) ? 1f : -1f;
						Vector2 sVel = axis * sign * Main.rand.NextFloat(3.5f, 7.5f) + Main.rand.NextVector2Circular(1.2f, 1.2f);
						Color sCol = s < 4 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
						WeepParticles.Spawn<VoidSparkPRT>(npc.Center, sVel, sCol, 1.0f);
					}
				}
			}
		}

		private static bool IsFleetingStepTarget(NPC npc)
		{
			if (npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
				return false;
			return !npc.dontTakeDamage || CrimsonKnotGlobalNPC.IsBossTarget(npc) || npc.type == NPCID.TargetDummy;
		}

		private void TryTriggerFleetingStep(NaughtPlayer naughtPlayer, bool checkSweptPath)
		{
			if (naughtPlayer == null || !WeepNet.Authority || !naughtPlayer.HasFleetingStep)
				return;

			if (fleetingStepTriggeredThisDash || (!ChrysosDebug.NoPassiveCooldowns && naughtPlayer.FleetingStepDreamCooldown > 0))
				return;

			Vector2 halfSize = Owner.Size * 0.5f;
			Vector2 startCenter = startPos + halfSize;
			Vector2 endCenter = targetPos + halfSize;
			float sweepWidth = Math.Max(Owner.width, Owner.height);

			Rectangle currentHitbox = Owner.Hitbox;
			Rectangle startHitbox = new Rectangle((int)startPos.X, (int)startPos.Y, Owner.width, Owner.height);
			Rectangle endHitbox = new Rectangle((int)targetPos.X, (int)targetPos.Y, Owner.width, Owner.height);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!IsFleetingStepTarget(npc))
					continue;

				bool hit;
				if (checkSweptPath)
				{
					float collisionPoint = 0f;
					hit = startHitbox.Intersects(npc.Hitbox)
						|| endHitbox.Intersects(npc.Hitbox)
						|| (startCenter != endCenter && Collision.CheckAABBvLineCollision(
							npc.Hitbox.TopLeft(), npc.Hitbox.Size(), startCenter, endCenter, sweepWidth, ref collisionPoint));
				}
				else
				{
					hit = currentHitbox.Intersects(npc.Hitbox);
				}

				if (!hit)
					continue;

				var profile = WeepBalance.Active;
				fleetingStepTriggeredThisDash = true;
				naughtPlayer.AddSlashedDream(1);
				naughtPlayer.FleetingStepDreamCooldown = ChrysosDebug.PassiveCooldown(profile.FleetingStepCooldownTicks);
				naughtPlayer.FleetingStepSlowTimer = profile.FleetingStepSlowTicks;
				Common.GlobalProjectiles.FleetingStepSystem.WindowStarted();

				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(naughtPlayer, 19, Owner.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.7f }, Owner.MountedCenter);

				if (!Main.dedServ)
				{
					Vector2 burstCenter = checkSweptPath ? Vector2.Lerp(startCenter, endCenter, 0.5f) : Owner.MountedCenter;
					for (int p = 0; p < 12; p++)
					{
						Vector2 pVel = Main.rand.NextVector2Circular(4.5f, 4.5f);
						Color pCol = Main.rand.NextBool() ? new Color(238, 26, 56, 230) : new Color(185, 45, 255, 220);
						WeepParticles.Spawn<CrimsonPetalPRT>(burstCenter + Main.rand.NextVector2Circular(16f, 16f), pVel, pCol, 0.8f);
					}
					for (int s = 0; s < 8; s++)
					{
						Vector2 sVel = Main.rand.NextVector2Circular(5.5f, 5.5f);
						Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
						WeepParticles.Spawn<VoidSparkPRT>(Owner.MountedCenter, sVel, sCol, 0.9f);
					}
				}

				break;
			}
		}

		private static bool HasActiveMirageWeftThread(int ownerWhoAmI)
		{
			int threadType = ModContent.ProjectileType<MirageWeftThread>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == ownerWhoAmI && p.type == threadType)
					return true;
			}
			return false;
		}
	}
}
