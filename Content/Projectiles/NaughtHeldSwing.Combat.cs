using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		private ActiveSlash BuildActiveSlash(int beat, float aim, int facing, float reachPx, float birthAge)
		{
			float seed = (beat * 0.191f + ComboAge * 0.037f) % 1f;
			return new ActiveSlash
			{
				Def = NaughtSlashArcRenderer.BuildBeatDef(beat, aim, facing, reachPx, seed),
				BirthAge = birthAge,
				Beat = beat,
				Aim = aim,
				Facing = facing,
				ReachPx = reachPx,
				GatherFromRot = bladeRotation,
				GatherFromDepth = bladeDepth,
				HasGatherFrom = bladePoseInitialized && bladeOpacity > 0.05f
			};
		}

		private void PushActiveSlash(ActiveSlash slash)
		{
			if (ActiveSlashes.Count >= 6)
				ActiveSlashes.RemoveAt(0);
			ActiveSlashes.Add(slash);
		}

		private void InitComboBeat()
		{
			Vector2 aim = Owner.GetModPlayer<NaughtPlayer>().AimWorld - Owner.MountedCenter;
			if (aim == Vector2.Zero)
				aim = Vector2.UnitX * Owner.direction;

			lockedDirection = aim.X >= 0f ? 1 : -1;
			Owner.direction = lockedDirection;
			beatAimAngle = aim.ToRotation();

			speedMult = Math.Max(0.7f, Owner.GetTotalAttackSpeed(DamageClass.Melee));
			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			float reachMult = naughtPlayer?.GetOdachiReachMultiplier() ?? 1f;
			float reach = BladeReach * reachMult;
			OnBeatStart(ComboStep, ref speedMult, ref reach);

			float beatScale = (IsFinisher ? 1.30f : 1.10f) * reachMult;
			Projectile.scale = beatScale;
			currentReachPx = reach * (IsFinisher ? 1.30f : 1.10f);

			beatSerial++;
			beatElapsed = 0f;
			PushActiveSlash(BuildActiveSlash(ComboStep, beatAimAngle, lockedDirection, currentReachPx, ComboAge));

			for (int i = 0; i < Projectile.localNPCImmunity.Length; i++)
				Projectile.localNPCImmunity[i] = 0;

			Projectile.damage = naughtPlayer != null
				? naughtPlayer.GetNaughtDamage(IsFinisher ? 1.40f : 1.0f)
				: (int)(Owner.GetWeaponDamage(Owner.HeldItem) * (IsFinisher ? 1.40f : 1.0f));
			if (naughtPlayer != null)
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();

			if (Main.netMode == NetmodeID.Server)
			{
				Projectile.netUpdate = true;
				return;
			}

			if (ComboStep == 0)
				SoundEngine.PlaySound(WeepSound.KatanaA with { Volume = 0.28f, Pitch = 0.1f }, Owner.MountedCenter);
			else if (ComboStep == 2)
				SoundEngine.PlaySound(WeepSound.KatanaB with { Volume = 0.25f, Pitch = 0.2f }, Owner.MountedCenter);
		}

		private void SpawnExWave(ActiveSlash slash)
		{
			if (!WeepNet.Authority)
				return;

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer == null || !naughtPlayer.HasEidolonEx)
				return;

			Vector2 aimDir = slash.Aim.ToRotationVector2();
			Vector2 spawnPos = Owner.MountedCenter + aimDir * 32f;
			Vector2 waveVel = aimDir * NaughtExWave.InitialSpeed;
			int waveDamage = naughtPlayer.GetNaughtDamage(NaughtExWave.DamageMult);
			int dirSign = slash.Beat == 2 ? -1 : 1;

			Projectile waveProj = CasterProjectile.SpawnDirect(
				Projectile.GetSource_FromThis(),
				spawnPos,
				waveVel,
				ModContent.ProjectileType<NaughtExWave>(),
				waveDamage,
				Projectile.knockBack * 0.65f,
				Owner.whoAmI,
				ai0: slash.Beat,
				ai1: dirSign * slash.Facing);

			if (waveProj != null && waveProj.active)
			{
				waveProj.CritChance = naughtPlayer.GetNaughtCritChance();
				if (waveProj.ModProjectile is NaughtExWave exWave)
					exWave.SharedBeatHits = slash.HitTargets;
			}
		}

		public bool HasHitNPC(int npcWhoAmI)
		{
			if (ActiveSlashes.Count == 0)
				return false;
			return ActiveSlashes[^1].HitTargets.Contains(npcWhoAmI);
		}

		private bool IsSlashHittingTarget(ActiveSlash a, Rectangle greedyBox)
		{
			float lt = ComboAge - a.BirthAge;
			if (lt < a.Def.DamageStart || lt > a.Def.DamageEnd)
				return false;

			float sweep = NaughtSlashArcRenderer.Sweep(in a.Def, lt);
			if (sweep <= 0.03f)
				return false;

			Vector2 center = CenterOf(a);
			Vector2 pivot = Owner.MountedCenter;
			float maxU = MathF.Min(sweep, 0.98f);
			const int samples = 14;
			Vector2 prevCenter = Vector2.Zero;
			float cp = 0f;

			for (int k = 0; k < samples; k++)
			{
				float u = MathHelper.Lerp(0.04f, maxU, k / (float)(samples - 1));
				NaughtSlashBandSample band = NaughtSlashArcRenderer.SampleBand(in a.Def, center, u, lt);

				if (k > 0 && Collision.CheckAABBvLineCollision(greedyBox.TopLeft(), greedyBox.Size(), prevCenter, band.Center, MathF.Max(32f, band.Width), ref cp))
					return true;

				if (k % 2 == 0 && Collision.CheckAABBvLineCollision(greedyBox.TopLeft(), greedyBox.Size(), pivot, band.Center, 34f, ref cp))
					return true;

				prevCenter = band.Center;
			}
			return false;
		}

		private ActiveSlash FindDamagingSlash(NPC target)
		{
			Rectangle greedyBox = target.Hitbox;
			greedyBox.Inflate(24, 24);

			for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
			{
				ActiveSlash a = ActiveSlashes[i];
				if (!a.HitTargets.Contains(target.whoAmI) && IsSlashHittingTarget(a, greedyBox))
					return a;
			}
			return null;
		}

		public override bool? CanHitNPC(NPC target)
		{
			for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
			{
				ActiveSlash a = ActiveSlashes[i];
				float lt = ComboAge - a.BirthAge;
				if (lt >= a.Def.DamageStart && lt <= a.Def.DamageEnd && !a.HitTargets.Contains(target.whoAmI))
					return base.CanHitNPC(target);
			}
			return false;
		}

		public override bool? Colliding(Rectangle projHitbox, Rectangle targetHitbox)
		{
			Rectangle greedyBox = targetHitbox;
			greedyBox.Inflate(24, 24);

			for (int i = ActiveSlashes.Count - 1; i >= 0; i--)
			{
				if (IsSlashHittingTarget(ActiveSlashes[i], greedyBox))
					return true;
			}
			return false;
		}

		public override void ModifyHitNPC(NPC target, ref NPC.HitModifiers modifiers)
		{
			modifiers.HitDirectionOverride = target.Center.X >= Owner.MountedCenter.X ? 1 : -1;
		}

		public override void OnHitNPC(NPC target, NPC.HitInfo hit, int damageDone)
		{
			ActiveSlash a = FindDamagingSlash(target);
			if (a == null && ActiveSlashes.Count > 0)
			{
				ActiveSlash latest = ActiveSlashes[^1];
				if (!latest.HitTargets.Contains(target.whoAmI))
					a = latest;
			}

			if (a == null || !a.HitTargets.Add(target.whoAmI))
				return;

			OnBeatHit(a.Beat, target, hit, damageDone);
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(Owner.GetModPlayer<NaughtPlayer>(), 22, target.Center, variant: (byte)a.Beat);

			bool finisher = a.Beat == 3;
			if (!Main.dedServ)
			{
				if (finisher)
					SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = -0.10f }, target.Center);
				else
					SoundEngine.PlaySound(WeepSound.KatanaHit with { Pitch = -0.05f }, target.Center);

				int sparkCount = finisher ? 16 : 8;
				for (int i = 0; i < sparkCount; i++)
				{
					Vector2 velocity = Main.rand.NextVector2Circular(6f, 6f);
					Color sCol = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
					WeepParticles.Spawn<VoidSparkPRT>(target.Center, velocity, sCol, finisher ? 1.25f : 0.90f);
				}

				if (finisher)
				{
					for (int p = 0; p < 6; p++)
					{
						Vector2 pVel = Main.rand.NextVector2Circular(4f, 4f) - Vector2.UnitY * Main.rand.NextFloat(1f, 2.5f);
						WeepParticles.Spawn<CrimsonPetalPRT>(target.Center, pVel, new Color(245, 30, 55, 220), 0.85f);
					}
				}

				if (ActiveSlashes.Count > 0 && a == ActiveSlashes[^1])
				{
					impactRecoil = 1f;
					impactRecoilSign = ResolveSweepDirection(in a.Def, a.Aim, a.Facing);
					bladeScalePulse = 0.045f;
				}
			}
		}
	}
}
