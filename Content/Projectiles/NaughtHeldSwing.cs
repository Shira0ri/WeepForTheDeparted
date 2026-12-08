using System.IO;
using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		// Points to the drawn blade texture rather than the sheathed inventory item
		public override string Texture => "WeepForTheDeparted/Content/Items/Weapons/NaughtBlade";

		public Player Owner => CasterProjectile.GetCaster(Projectile);

		public int ComboStep
		{
			get => (int)Projectile.ai[0];
			set => Projectile.ai[0] = value;
		}

		private float timer = 0f;
		private float speedMult = 1f;
		private int lockedDirection = 1;
		private int swingDirection = 1;

		private float startAngle = 0f;
		private float endAngle = 0f;
		private float beatAimAngle = 0f;
		private float currentRotation = 0f;
		private float lastRotation = 0f;
		private bool hasArmPose;

		internal bool TryGetFrontArmRotation(out float rotation)
		{
			rotation = currentRotation - MathHelper.PiOver2;
			return hasArmPose;
		}

		private bool visualSpawned = false;
		private bool exWaveSpawned = false;
		private bool sweepDamageActive = false;
		private bool soundPlayed = false;

		private HashSet<int> hitNPCs = new HashSet<int>();

		// 4-Beat Odachi Sequence:
		// 0: Horizontal Draw Cut
		// 1: Downward Cross-Slash
		// 2: Rising Reverse Sweep
		// 3: Overhead Helm Splitter (Finisher)
		public bool IsFinisher => ComboStep == 3;

		private float WindupTime => IsFinisher ? 5f : 3f;
		private float SlashTime => IsFinisher ? 11f : 8f;
		private float RecoveryTime => IsFinisher ? 8f : 5f;
		private float TotalTime => WindupTime + SlashTime + RecoveryTime;

		private float SwingArc => ComboStep switch
		{
			0 => MathHelper.ToRadians(195f), // Broad sweeping horizontal draw cut
			1 => MathHelper.ToRadians(205f), // Wide diagonal cross-slash
			2 => MathHelper.ToRadians(205f), // Sweeping rising reverse slash
			_ => MathHelper.ToRadians(270f)  // Massive overhead execution cleave
		};

		private float BladeReach
		{
			get
			{
				var reaches = WeepBalance.Active.ComboBaseReachPx;
				int step = Math.Clamp(ComboStep, 0, reaches.Length - 1);
				return reaches[step];
			}
		}

		public override void SetDefaults()
		{
			Projectile.width = 64;
			Projectile.height = 64;
			Projectile.aiStyle = -1;
			Projectile.friendly = true;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.usesLocalNPCImmunity = true;
			Projectile.localNPCHitCooldown = -1;
			Projectile.ownerHitCheck = false;
			Projectile.DamageType = WeepCompatibility.TrueMelee;
		}

		// ==================== CHARM HOOKS ====================
		public virtual void OnBeatStart(int beat, ref float speed, ref float reach) { }
		public virtual void OnBeatSlash(int beat, float progress, Vector2 bladeTip) { }
		public virtual void OnBeatHit(int beat, NPC target, NPC.HitInfo hit, int damageDone) { }
		public virtual void OnFinisherRelease(int beat, Vector2 aimDir, int beatDamage) { }
		public virtual void OnComboInterrupt(Vector2 cancelPosition) { }

		internal override void WriteState(BinaryWriter writer)
		{
			writer.Write((byte)ComboStep);
			writer.Write((sbyte)lockedDirection);
			writer.Write((sbyte)swingDirection);
			writer.Write(timer);
			writer.Write(speedMult);
			writer.Write(currentRotation);
			writer.Write(beatAimAngle);
			writer.Write(startAngle);
			writer.Write(endAngle);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			byte beat = reader.ReadByte();
			sbyte facing = reader.ReadSByte(), swing = reader.ReadSByte();
			float elapsed = reader.ReadSingle(), speed = reader.ReadSingle(), rotation = reader.ReadSingle();
			float aim = reader.ReadSingle(), start = reader.ReadSingle(), end = reader.ReadSingle();
			if (!accepted || beat > 3 || facing is not (-1 or 1) || swing is not (-1 or 1)
				|| !float.IsFinite(elapsed) || elapsed < 0f || !float.IsFinite(speed) || speed <= 0f
				|| !float.IsFinite(rotation) || !float.IsFinite(aim) || !float.IsFinite(start) || !float.IsFinite(end))
				return;

			ComboStep = beat;
			lockedDirection = facing;
			swingDirection = swing;
			timer = elapsed;
			speedMult = speed;
			lastRotation = currentRotation = rotation;
			beatAimAngle = aim;
			startAngle = start;
			endAngle = end;
			if (Owner is { } player)
				Projectile.scale = (IsFinisher ? 1.30f : 1.10f) * player.GetModPlayer<NaughtPlayer>().GetOdachiReachMultiplier();
			if (!receivedBeat || beat != lastSoundBeat)
				soundPlayed = elapsed >= WindupTime;
			lastSoundBeat = beat;
			receivedBeat = true;
		}

		private bool receivedBeat;
		private byte lastSoundBeat;

		public override void AI()
		{
			if (Owner == null || !Owner.active || Owner.dead || Owner.CCed || Owner.noItems)
			{
				Projectile.Kill();
				return;
			}

			if (Owner.HeldItem?.type != ModContent.ItemType<Naught>())
			{
				Projectile.Kill();
				return;
			}

			// Right-click Flash Step dash-cancel during combo
			if (!Main.dedServ && Main.netMode == NetmodeID.SinglePlayer && Owner.whoAmI == Main.myPlayer && Main.mouseRight && Main.mouseRightRelease)
			{
				var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
				if (naughtPlayer.CanCastFlashStep())
				{
					OnComboInterrupt(Owner.MountedCenter);
					Projectile.Kill();
					CasterProjectile.Spawn(
						Projectile.GetSource_FromThis(),
						Owner.MountedCenter,
						(Main.MouseWorld - Owner.MountedCenter).SafeNormalize(Vector2.UnitX * Owner.direction),
						ModContent.ProjectileType<NaughtDash>(),
						0,
						0f,
						Owner.whoAmI
					);
					return;
				}
			}

			// First tick initialization for this combo beat
			if (!WeepNet.Authority && !receivedBeat)
				return;

			if (WeepNet.Authority && timer == 0f)
			{
				InitComboBeat();
			}

			lastRotation = currentRotation;
			if (WeepNet.Authority || timer < TotalTime)
				timer += speedMult;

			// Handle Swing Progression
			float slashStart = WindupTime;
			float slashEnd = WindupTime + SlashTime;

			if (timer < slashStart)
			{
				// Windup phase: slight pull-back anticipation
				float t = timer / WindupTime;
				float easeT = (float)Math.Sin(t * MathHelper.PiOver2);
				currentRotation = MathHelper.Lerp(startAngle, startAngle - swingDirection * MathHelper.ToRadians(12f), easeT);
				sweepDamageActive = false;
			}
			else if (timer <= slashEnd)
			{
				// Active slash phase: high-speed sweep
				sweepDamageActive = true;
				float t = (timer - slashStart) / SlashTime;

				// Quadratic ease-in-out curve for explosive acceleration and crisp follow-through
				float easeT = ChrysosEasing.QuadInOut(t);
				currentRotation = MathHelper.Lerp(startAngle, endAngle, easeT);

				Vector2 currentBladeTip = Owner.MountedCenter + currentRotation.ToRotationVector2() * (BladeReach * Projectile.scale);
				OnBeatSlash(ComboStep, easeT, currentBladeTip);

				// Trigger sound and visual arc at the moment the cut begins
				if (!visualSpawned)
				{
					visualSpawned = true;
					SpawnSlashVisual();

					if (IsFinisher)
					{
						OnFinisherRelease(ComboStep, currentRotation.ToRotationVector2(), Projectile.damage);
					}
				}

				// EX (Horizon's Severance): Launch projected crescent wave at slash apex sharing this beat's hit set
				if (!exWaveSpawned && easeT >= 0.45f)
				{
					exWaveSpawned = true;
					SpawnExWave();
				}

				if (!soundPlayed)
				{
					soundPlayed = true;
					PlayMelodicSlashSound();
				}

				// Ambient purple Nihility sparks & rose petals along blade edge
				if (!Main.dedServ && Main.rand.NextBool(2))
				{
					Vector2 sparkPos = Owner.MountedCenter + currentRotation.ToRotationVector2() * Main.rand.NextFloat(BladeReach * 0.4f, BladeReach * Projectile.scale);
					Vector2 sparkVel = currentRotation.ToRotationVector2().RotatedBy(swingDirection * MathHelper.PiOver2) * Main.rand.NextFloat(2f, 4.5f);
					Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
					WeepParticles.Spawn<VoidSparkPRT>(sparkPos, sparkVel, sCol, 0.85f);

					if (IsFinisher && Main.rand.NextBool(3))
					{
						WeepParticles.Spawn<CrimsonPetalPRT>(sparkPos, sparkVel * 0.5f, new Color(245, 30, 55, 220), 0.7f);
					}
				}
			}
			else
			{
				// Recovery / Zanshin phase: decelerating hold
				sweepDamageActive = false;
				currentRotation = endAngle;
			}

			UpdatePlayerPose();

			// Combo transition or exit
			if (WeepNet.Authority && timer >= TotalTime)
			{
				if (Owner.GetModPlayer<NaughtPlayer>().SwingHeld && !Owner.noItems && !Owner.CCed)
				{
					// Progress to next combo step (0 -> 1 -> 2 -> 3 -> 0)
					ComboStep = (ComboStep + 1) % 4;
					timer = 0f;
					visualSpawned = false;
					exWaveSpawned = false;
					soundPlayed = false;
					hitNPCs = new HashSet<int>();

					for (int i = 0; i < Projectile.localNPCImmunity.Length; i++)
					{
						Projectile.localNPCImmunity[i] = 0;
					}
				}
				else
				{
					Projectile.Kill();
				}
			}
		}
	}
}
