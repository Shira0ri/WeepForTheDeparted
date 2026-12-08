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
	public partial class SlashedDreamUltimate : WeepProjectile
	{
		private void AdvanceSlash()
		{
			holdTimer = 0;
			var np = Owner.GetModPlayer<NaughtPlayer>();
			bool isHolding = np.UltimateHeld;
			bool hasBladesong = np != null && np.HasBladesongRain;
			bool hasSync = np != null && np.HasSynchronizedExecution;

			// Synchronized Execution: clones mirror Rainblade strikes 1-3
			if (hasSync && SlashStage < 3)
			{
				int cloneType = ModContent.ProjectileType<NaughtClone>();
				var syncClones = new List<NaughtClone>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && CasterProjectile.Slot(p) == Owner.whoAmI && p.type == cloneType && p.ModProjectile is NaughtClone clone)
					{
						if (!clone.SyncDissipating)
							syncClones.Add(clone);
					}
				}

				syncClones.Sort(static (a, b) => a.SpawnSequence.CompareTo(b.SpawnSequence));
				float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClones.Count);
				Vector2 mirrorDir = new(LockedFacingDir, 0f);
				for (int i = 0; i < syncClones.Count; i++)
				{
					syncClones[i].PerformMirrorRainblade(SlashStage, mirrorDir, syncScale);
				}
			}

			stageStartPos3D = PlayerPos3D;
			stageStartLean = PlayerLeanShear;
			preRibbonSpawned = false;
			windupAudioPlayed = false;
			realRibbonSpawned = false;
			resurgeWindupFlashSpawned = false;
			hasPendingPreemptiveStrike = false;
			preemptiveHitDone = false;

			if (SlashStage == 0)
			{
				// Rainblade 1: Committed Forward-into-Background (+F, -Z) preemptive cut -> Explosive Forward-to-Screen (+F, +Z) cleave
				int duration = isHolding ? 22 : 34;
				if (hasBladesong)
					duration = Math.Max(12, (int)(duration * 0.65f));

				PartitionPreemptiveStageTiming(duration, out prePhaseEndTick, out coilEndTick, out blurEndTick);
				int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
				int impactDelay = blurEndTick - 1;
				float preAngle = LockedFacingDir > 0 ? MathHelper.ToRadians(8f) : MathHelper.ToRadians(172f);
				float angle = LockedFacingDir > 0 ? 0.04f : MathHelper.Pi - 0.04f;
				float tilt = MathHelper.ToRadians(58f);

				StartSwingState(0, duration);
				SchedulePreemptiveImpact(1, preAngle, preDelay);
				ScheduleImpact(1, angle, tilt, impactDelay, playWindupImmediately: false);
				SlashStage = 1;
				slashCooldown = Math.Max(impactDelay + 2, duration - 4);
			}
			else if (SlashStage == 1)
			{
				// Rainblade 2: Forward-Low-to-Screen (+F, -U, +Z) preemptive draw-slash -> Rising Diagonal Bottom-Right (-U, +Z) to Upper-Left (+U, -Z)
				int duration = isHolding ? 22 : 34;
				if (hasBladesong)
					duration = Math.Max(12, (int)(duration * 0.65f));

				PartitionPreemptiveStageTiming(duration, out prePhaseEndTick, out coilEndTick, out blurEndTick);
				int preDelay = ComputePreemptiveImpactDelay(prePhaseEndTick);
				int impactDelay = blurEndTick - 1;
				float preAngle = LockedFacingDir > 0 ? MathHelper.ToRadians(26f) : MathHelper.ToRadians(154f);
				float angle = MathHelper.ToRadians(-146f);
				float tilt = MathHelper.ToRadians(-46f);

				StartSwingState(1, duration);
				SchedulePreemptiveImpact(2, preAngle, preDelay);
				ScheduleImpact(2, angle, tilt, impactDelay, playWindupImmediately: false);
				SlashStage = 2;
				slashCooldown = Math.Max(impactDelay + 2, duration - 4);
			}
			else if (SlashStage == 2)
			{
				// Rainblade 3: Direct continuation from Upper-Left (+U, -Z) -> Big Descending Diagonal to Bottom-Right (-U, +Z)
				int duration = isHolding ? 24 : 38;
				if (hasBladesong)
					duration = Math.Max(13, (int)(duration * 0.65f));

				prePhaseEndTick = 0;
				coilEndTick = Math.Max(3, (int)MathF.Round(duration * 0.24f));
				blurEndTick = Math.Max(coilEndTick + 2, Math.Min(duration - 5, (int)MathF.Round(duration * 0.34f)));
				int impactDelay = blurEndTick - 1;
				float angle = MathHelper.ToRadians(34f);
				float tilt = MathHelper.ToRadians(46f);

				StartSwingState(2, duration);
				ScheduleImpact(3, angle, tilt, impactDelay, playWindupImmediately: true);
				SlashStage = 3;
				slashCooldown = Math.Max(impactDelay + 2, duration - 4);

				if (!Main.dedServ)
					SoundEngine.PlaySound(SoundID.Item30 with { Pitch = 0.45f, Volume = 0.75f }, Owner.Center);
			}
			else if (SlashStage == 3)
			{
				// Stygian Resurge (Unscaled): Calm Lethal Windup in Foreground Right (+Z) -> Instant Flash-Step Cleave Right (+Z) to Left (-Z)
				int duration = isHolding ? 28 : 46;
				prePhaseEndTick = 0;
				coilEndTick = isHolding ? 11 : 19;
				blurEndTick = coilEndTick + 2;
				int impactDelay = blurEndTick - 1;
				float angle = MathHelper.Pi;
				float tilt = MathHelper.ToRadians(24f);

				StartSwingState(3, duration);
				ScheduleImpact(4, angle, tilt, impactDelay, playWindupImmediately: true);
				SlashStage = 4;
			}
		}

		private static void PartitionPreemptiveStageTiming(int duration, out int preEnd, out int coilEnd, out int blurEnd)
		{
			preEnd = Math.Max(4, (int)MathF.Round(duration * 0.36f));
			coilEnd = Math.Max(preEnd + 2, (int)MathF.Round(duration * 0.50f));
			blurEnd = Math.Max(coilEnd + 2, Math.Min(duration - 4, (int)MathF.Round(duration * 0.59f)));
		}

		private static int ComputePreemptiveImpactDelay(int preEnd)
			=> Math.Max(2, Math.Min(preEnd - 1, (int)MathF.Round(preEnd * 0.60f)));

		private void SchedulePreemptiveImpact(int stageIndex, float angle, int delay)
		{
			hasPendingPreemptiveStrike = true;
			preemptiveStrikeStage = stageIndex;
			preemptiveStrikeAngle = angle;
			preemptiveDelayTimer = Math.Max(1, delay);
			preemptiveHitDone = false;
		}

		private void StartSwingState(int type, int duration)
		{
			isSwinging = true;
			swingTimer = 0;
			swingDuration = duration;
			swingType = type;
		}

		private void ScheduleImpact(int index, float angle, float tilt, int delay, bool playWindupImmediately)
		{
			hasPendingStrike = true;
			pendingStrikeIndex = index;
			pendingStrikeAngle = angle;
			pendingStrikeTilt = tilt;
			impactDelayTimer = delay;

			if (playWindupImmediately)
			{
				windupAudioPlayed = true;
				PlayWindupSounds();
			}
		}

		private void TryTriggerDepartedSiphon(NaughtPlayer naughtPlayer, Vector2 sourceCenter, int knotsDetonated)
		{
			if (naughtPlayer == null || !naughtPlayer.HasDepartedSiphon || knotsDetonated <= 0)
				return;

			if (!Main.dedServ)
			{
				int trailCount = Math.Clamp(knotsDetonated * 3, 4, 14);
				Vector2 toOwner = Owner.MountedCenter - sourceCenter;
				float dist = toOwner.Length();
				Vector2 dir = dist > 1f ? toOwner / dist : Vector2.Zero;
				for (int i = 0; i < trailCount; i++)
				{
					float t = Main.rand.NextFloat(0.05f, 0.85f);
					Vector2 pos = Vector2.Lerp(sourceCenter, Owner.MountedCenter, t) + Main.rand.NextVector2Circular(14f, 14f);
					Vector2 vel = dir * Main.rand.NextFloat(5f, 10f) + Main.rand.NextVector2Circular(1.5f, 1.5f);
					Color col = i % 3 == 0 ? new Color(255, 95, 130) : new Color(235, 25, 65);
					WeepParticles.Spawn<VoidSparkPRT>(pos, vel, col, Main.rand.NextFloat(0.65f, 1.05f));
				}

				for (int p = 0; p < Math.Min(knotsDetonated + 1, 5); p++)
				{
					Vector2 pVel = dir * Main.rand.NextFloat(3.5f, 7f) + Main.rand.NextVector2Circular(2f, 2f);
					WeepParticles.Spawn<CrimsonPetalPRT>(sourceCenter + Main.rand.NextVector2Circular(16f, 16f), pVel, new Color(245, 35, 75, 230), Main.rand.NextFloat(0.65f, 0.95f));
				}
			}

			int cappedKnots = Math.Min(MaxSiphonKnotsPerUlt, totalKnotsDetonatedInUlt);
			int targetTotalHeal = (int)MathF.Round(Owner.statLifeMax2 * (cappedKnots * WeepBalance.Active.SiphonHealPerKnot));
			int healNow = targetTotalHeal - siphonHealedHpInUlt;
			if (healNow > 0)
			{
				siphonHealedHpInUlt += healNow;
				int before = Owner.statLife;
				if (Main.netMode == NetmodeID.Server)
				{
					Owner.statLife = Math.Min(Owner.statLifeMax2, before + healNow);
					naughtPlayer.SendVitals(2, Owner.statLife - before);
				}
				else
					Owner.Heal(healNow);

				if (!Main.dedServ)
				{
					if (!Main.dedServ)
						SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.55f, Volume = 0.55f }, Owner.Center);
					for (int i = 0; i < 6; i++)
					{
						Vector2 burstVel = Main.rand.NextVector2Circular(3.2f, 3.2f);
						WeepParticles.Spawn<VoidSparkPRT>(Owner.MountedCenter + Main.rand.NextVector2Circular(8f, 12f), burstVel, new Color(255, 110, 145), 0.75f);
					}
				}
			}
		}
	}
}
