using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		private void InitComboBeat()
		{
			hitNPCs = new HashSet<int>();
			exWaveSpawned = false;

			// Face cursor when starting a swing
			Vector2 aim = Owner.GetModPlayer<NaughtPlayer>().AimWorld - Owner.MountedCenter;
			if (aim == Vector2.Zero)
				aim = Vector2.UnitX * Owner.direction;

			lockedDirection = aim.X >= 0 ? 1 : -1;
			Owner.direction = lockedDirection;

			// Alternating directions across the 4 beats:
			// 0: Horizontal forward sweep (+1)
			// 1: Downward cross-slash (+1)
			// 2: Rising reverse sweep (-1)
			// 3: Overhead execution cleave (+1)
			int dirSign = ComboStep == 2 ? -1 : 1;
			swingDirection = dirSign * lockedDirection;

			speedMult = Math.Max(0.7f, Owner.GetTotalAttackSpeed(DamageClass.Melee));
			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			float reachMult = naughtPlayer?.GetOdachiReachMultiplier() ?? 1f;
			float reach = BladeReach * reachMult;
			OnBeatStart(ComboStep, ref speedMult, ref reach);

			float baseAngle = aim.ToRotation();
			beatAimAngle = baseAngle;
			startAngle = baseAngle - swingDirection * SwingArc * 0.5f;
			endAngle = baseAngle + swingDirection * SwingArc * 0.5f;

			currentRotation = lastRotation = startAngle;
			Projectile.scale = (IsFinisher ? 1.30f : 1.10f) * reachMult;

			Projectile.damage = naughtPlayer != null
				? naughtPlayer.GetNaughtDamage(IsFinisher ? 1.40f : 1.0f)
				: (int)(Owner.GetWeaponDamage(Owner.HeldItem) * (IsFinisher ? 1.40f : 1.0f));
			if (naughtPlayer != null)
			{
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			}

			// Windup air breath
			if (Main.netMode == NetmodeID.Server)
			{
				Projectile.netUpdate = true;
				return;
			}
			if (ComboStep == 0)
			{
				SoundEngine.PlaySound(WeepSound.KatanaA with { Volume = 0.28f, Pitch = 0.1f }, Owner.MountedCenter);
			}
			else if (ComboStep == 2)
			{
				SoundEngine.PlaySound(WeepSound.KatanaB with { Volume = 0.25f, Pitch = 0.2f }, Owner.MountedCenter);
			}
		}

		private void SpawnExWave()
		{
			if (!WeepNet.Authority)
				return;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer == null || !naughtPlayer.HasEidolonEx)
				return;

			Vector2 aimDir = beatAimAngle.ToRotationVector2();
			Vector2 spawnPos = Owner.MountedCenter + aimDir * 32f;
			Vector2 waveVel = aimDir * NaughtExWave.InitialSpeed;
			int waveDamage = naughtPlayer.GetNaughtDamage(NaughtExWave.DamageMult);

			Projectile waveProj = CasterProjectile.SpawnDirect(
				Projectile.GetSource_FromThis(),
				spawnPos,
				waveVel,
				ModContent.ProjectileType<NaughtExWave>(),
				waveDamage,
				Projectile.knockBack * 0.65f,
				Owner.whoAmI,
				ai0: ComboStep,
				ai1: swingDirection);

			if (waveProj != null && waveProj.active)
			{
				waveProj.CritChance = naughtPlayer.GetNaughtCritChance();
				if (waveProj.ModProjectile is NaughtExWave exWave)
				{
					exWave.SharedBeatHits = hitNPCs;
				}
			}
		}

		public bool HasHitNPC(int npcWhoAmI) => hitNPCs.Contains(npcWhoAmI);

		public override bool? CanHitNPC(NPC target)
		{
			if (hitNPCs.Contains(target.whoAmI))
				return false;

			return base.CanHitNPC(target);
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			if (!sweepDamageActive)
				return false;

			Rectangle greedyBox = targetHitbox;
			greedyBox.Inflate(24, 24); // Calamity Overhaul GrazePad standard

			Vector2 hand = Owner.MountedCenter;
			Vector2 tip = hand + currentRotation.ToRotationVector2() * (BladeReach * Projectile.scale);
			float collisionPoint = 0f;

			if (Collision.CheckAABBvLineCollision(greedyBox.TopLeft(), greedyBox.Size(), hand, tip, 30f * Projectile.scale, ref collisionPoint))
				return true;

			// Check line from previous frame tip to current frame tip to prevent fast swing tunneling
			Vector2 lastTip = hand + lastRotation.ToRotationVector2() * (BladeReach * Projectile.scale);
			if (Collision.CheckAABBvLineCollision(greedyBox.TopLeft(), greedyBox.Size(), lastTip, tip, 25f * Projectile.scale, ref collisionPoint))
				return true;

			return false;
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			modifiers.HitDirectionOverride = currentRotation.ToRotationVector2().X > 0 ? 1 : -1;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			RegisterHitFromVisual(target, hit, damageDone);
		}

		public void RegisterHitFromVisual(NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (hitNPCs.Add(target.whoAmI))
			{
				OnBeatHit(ComboStep, target, hit, damageDone);
				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), 22, target.Center, variant: (byte)ComboStep);

				if (IsFinisher)
				{
					// Finisher execution impact: deep resonant void cleave
					SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = -0.10f }, target.Center);
				}
				else
				{
					// Flowing combo slice: smooth, silky, deeply satisfying katana cut
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f }, target.Center);
				}

				int sparkCount = IsFinisher ? 16 : 8;
				for (int i = 0; i < sparkCount; i++)
				{
					Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
					Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
					WeepParticles.Spawn<VoidSparkPRT>(target.Center, velocity, sCol, IsFinisher ? 1.25f : 0.90f);
				}

				if (IsFinisher)
				{
					for (int p = 0; p < 6; p++)
					{
						Vector2 pVel = Main.rand.NextVector2Circular(4f, 4f) - Vector2.UnitY * Main.rand.NextFloat(1f, 2.5f);
						WeepParticles.Spawn<CrimsonPetalPRT>(target.Center, pVel, new Color(245, 30, 55, 220), 0.85f);
					}
				}
			}
		}
	}
}
