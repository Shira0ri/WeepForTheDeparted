using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		public override void PostUpdate()
		{
			UpdateClientPresentation();
			if (Main.netMode == NetmodeID.Server && rainleafRescueFloor > 0)
			{
				Player.statLife = Math.Max(Player.statLife, rainleafRescueFloor);
				rainleafRescueFloor = 0;
				SendVitals(1, 0);
			}

			if (!WeepNet.Authority)
			{
				TickReplicaTimers();
				return;
			}

			UpdateCoreCooldowns();
			UpdateDomainAuraDebuff();
			UpdateRainleafPhasing();
			UpdateCharmBuffTimers();
			UpdateStillWaterFocus();
			UpdateMarionetteCycle();
			UpdatePendingVolleys();

			prevStatLife = Player.active && !Player.dead ? Player.statLife : -1;
			if (OverflowDream > CurrentMaxOverflowDream)
				OverflowDream = CurrentMaxOverflowDream;

			UpdateE2PassiveDream();
			if (ChrysosDebug.InfiniteUltEnergy && Player.active && !Player.dead && SlashedDream < MaxSlashedDream)
				SlashedDream = MaxSlashedDream;
		}

		private void UpdateCoreCooldowns()
		{
			if (!NihilityTimeStopSystem.IsFrozen)
			{
				ChrysosDebug.TickRecastDebounce(ref DashRecastCooldown);

				if (DashRecastWindow > 0)
				{
					DashRecastWindow--;
					if (DashRecastWindow == 0 && DashCharges > 0 && DashCharges < WeepBalance.Active.DashMaxCharges)
					{
						DashCharges = 0;
						StartCloneChainFuse();
					}
				}

				if (!ChrysosDebug.TickAbilityCooldown(ref DashCooldown) && DashCharges <= 0)
					DashCharges = WeepBalance.Active.DashMaxCharges;

				if (ChrysosDebug.NoAbilityCooldowns)
					DomainCooldown = 0;
				else if (DomainCooldown > 0 && !IsInUltimate && !IsFullDomainActive)
					DomainCooldown--;

				if (ChrysosDebug.NoAbilityCooldowns)
					UltimateRecastCooldown = 0;
				else if (UltimateRecastCooldown > 0)
					UltimateRecastCooldown--;
			}

			if (!redOniBossEncounterTriggered)
				return;

			if (IsAnyBossAliveInWorld())
			{
				noBossAliveTicks = 0;
			}
			else if (!NihilityTimeStopSystem.IsFrozen)
			{
				noBossAliveTicks++;
				if (noBossAliveTicks >= RedOniEncounterResetTicks)
				{
					redOniBossEncounterTriggered = false;
					noBossAliveTicks = 0;
				}
			}
		}

		private void UpdateRainleafPhasing()
		{
			if (VoidPhasingTimer > 0)
			{
				VoidPhasingTimer--;
				Player.immuneNoBlink = true;

				if (!Main.dedServ && VoidPhasingTimer % 4 == 0)
				{
					Vector2 offset = Main.rand.NextVector2Circular(14f, 20f);
					Vector2 vel = -Player.velocity * 0.25f + Main.rand.NextVector2Circular(0.8f, 0.8f);
					Color col = Main.rand.NextBool() ? new Color(185, 95, 255, 210) : new Color(245, 55, 110, 200);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + offset, vel, col, 0.7f);
				}
			}

			if (ChrysosDebug.NoPassiveCooldowns)
				VoidPhasingCooldown = 0;
			else if (VoidPhasingCooldown > 0 && !NihilityTimeStopSystem.IsFrozen)
			{
				VoidPhasingCooldown--;
				if (VoidPhasingCooldown == 0 && HasRainleafPhasing && Player.whoAmI == Main.myPlayer && !Main.dedServ)
					SoundEngine.PlaySound(SoundID.MaxMana with { Pitch = 0.25f, Volume = 0.65f }, Player.Center);
			}

			if (HasRainleafPhasing && VoidPhasingCooldown <= 0 && VoidPhasingTimer <= 0 && !IsInUltimate
				&& Player.active && !Player.dead && !Player.ghost && prevStatLife > 0)
			{
				int thresholdHp = GetRainleafThresholdHp();
				bool crossedThreshold = prevStatLife > thresholdHp && Player.statLife <= thresholdHp;
				bool drainingAtThreshold = Player.statLife <= thresholdHp && Player.statLife < prevStatLife;
				if (crossedThreshold || drainingAtThreshold)
				{
					TriggerVoidPhasing();
				}
			}
		}

		private void UpdateCharmBuffTimers()
		{
			if (ThunderCoreBuffTimer > 0 && !NihilityTimeStopSystem.IsFrozen) ThunderCoreBuffTimer--;

			if (!Player.active || Player.dead || Player.ghost || !HasEmancipatorWill)
			{
				EmancipatorCritBuffTimer = 0;
			}
			else if (EmancipatorCritBuffTimer > 0 && !IsInUltimate && !NihilityTimeStopSystem.IsFrozen)
			{
				EmancipatorCritBuffTimer--;
				if (!Main.dedServ && Player.whoAmI == Main.myPlayer && EmancipatorCritBuffTimer % 10 == 0)
				{
					Vector2 offset = Main.rand.NextVector2Circular(26f, 34f);
					Vector2 vel = new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-1.4f, -0.5f));
					Color col = Main.rand.NextBool() ? new Color(255, 45, 75) : new Color(255, 195, 75);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + offset, vel, col, 0.58f);
				}
			}

			if (!Player.active || Player.dead || Player.ghost || !HasDepartedSiphon)
			{
				SiphonMoveSpeedTimer = 0;
			}
			else if (SiphonMoveSpeedTimer > 0 && !IsInUltimate && !NihilityTimeStopSystem.IsFrozen)
			{
				SiphonMoveSpeedTimer--;
				if (!Main.dedServ && Player.whoAmI == Main.myPlayer && Player.velocity.LengthSquared() > 4f && SiphonMoveSpeedTimer % 5 == 0)
				{
					Vector2 offset = Main.rand.NextVector2Circular(12f, 16f);
					Vector2 vel = -Player.velocity * 0.2f + Main.rand.NextVector2Circular(0.6f, 0.6f);
					Color col = Main.rand.NextBool() ? new Color(255, 75, 115, 220) : new Color(235, 30, 65, 210);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + offset, vel, col, 0.65f);
				}
			}

			if (!NihilityTimeStopSystem.IsFrozen)
				ChrysosDebug.TickPassiveCooldown(ref FleetingStepDreamCooldown);

			if (!Player.active || Player.dead || Player.ghost || !HasFleetingStep)
			{
				FleetingStepSlowTimer = 0;
			}
			else if (FleetingStepSlowTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
			{
				if (--FleetingStepSlowTimer == 0)
					GlobalProjectiles.FleetingStepSystem.WindowExpired();

				if (!Main.dedServ && Player.whoAmI == Main.myPlayer && FleetingStepSlowTimer % 8 == 0)
				{
					Vector2 offset = Main.rand.NextVector2Circular(34f, 38f);
					Vector2 vel = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(-1.2f, -0.3f));
					Color col = Main.rand.NextBool() ? new Color(238, 26, 56, 220) : new Color(185, 45, 255, 210);
					WeepParticles.Spawn<CrimsonPetalPRT>(Player.MountedCenter + offset, vel, col, 0.65f);
				}
			}
		}

		private void UpdateStillWaterFocus()
		{
			if (!HasStillWater || !Player.active || Player.dead || Player.ghost)
			{
				StillWaterFocusTimer = 0;
				return;
			}

			if (!IsNaughtActive)
				return;

			bool wasActive = StillWaterFocusTimer >= StillWaterFocusDuration;
			if (StillWaterFocusTimer < StillWaterFocusDuration)
				StillWaterFocusTimer++;

			if (!wasActive && StillWaterFocusTimer >= StillWaterFocusDuration
				&& Player.whoAmI == Main.myPlayer && !Main.dedServ && !IsInUltimate)
			{
				SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.45f, Volume = 0.55f }, Player.Center);
				for (int i = 0; i < 12; i++)
				{
					float ang = MathHelper.TwoPi * i / 12f;
					Vector2 dir = ang.ToRotationVector2();
					Color col = i % 2 == 0 ? new Color(150, 230, 255) : new Color(210, 175, 255);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + dir * 10f, dir * 3.2f, col, 0.70f);
				}
			}
		}

		private void UpdateMarionetteCycle()
		{
			if (!Player.active || Player.dead || Player.ghost || !HasShadowMarionette)
			{
				marionetteCycleTimer = 0;
				return;
			}

			int activeClones = 0;
			uint latestSeq = 0;
			Vector2 pulseOrigin = Player.MountedCenter;
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == Player.whoAmI && p.type == cloneType && p.ModProjectile is NaughtClone clone)
				{
					activeClones++;
					if (clone.SpawnSequence >= latestSeq)
					{
						latestSeq = clone.SpawnSequence;
						pulseOrigin = clone.Projectile.Center;
					}
				}
			}

			if (activeClones <= 0)
			{
				marionetteCycleTimer = 0;
			}
			else if (!NihilityTimeStopSystem.IsFrozen)
			{
				marionetteCycleTimer++;
				if (marionetteCycleTimer >= MarionetteCycleIntervalTicks)
				{
					marionetteCycleTimer = 0;
					OnCloneCycleComplete(pulseOrigin, activeClones);
				}
			}
		}

		private void UpdatePendingVolleys()
		{
			if (!Player.active || Player.dead || Player.ghost)
			{
				ClearPendingCycleVolley();
				ClearPendingThunderBarrage();
				return;
			}

			UpdatePendingCycleVolley();

			if (pendingThunderBolts > 0 && !NihilityTimeStopSystem.IsFrozen)
			{
				if (!ChrysosDebug.TickPassiveCooldown(ref thunderBoltCooldown))
					TryDispatchNextThunderBolt();
			}
		}

		private void UpdateE2PassiveDream()
		{
			if (!Player.active || Player.dead || Player.ghost || !HasEidolon2)
			{
				e2CombatActivityTimer = 0;
				e2PassiveDreamTimer = 0;
				return;
			}

			if (NihilityTimeStopSystem.IsFrozen)
				return;

			if (e2CombatActivityTimer > 0)
				e2CombatActivityTimer--;

			bool inCombat = e2CombatActivityTimer > 0 || IsAnyBossAliveNearby(3600f);
			if (IsNaughtActive && inCombat)
			{
				e2PassiveDreamTimer++;
				if (e2PassiveDreamTimer >= E2SlashedDreamInterval)
				{
					e2PassiveDreamTimer = 0;
					AddSlashedDream(1);
					if (Main.netMode == NetmodeID.Server)
						DomainNet.SendCue(this, 31, Player.Center, value: 1);
					if (!Main.dedServ)
					{
						SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.3f, Volume = 0.35f }, Player.MountedCenter);
						for (int i = 0; i < 6; i++)
						{
							Vector2 dir = Main.rand.NextVector2CircularEdge(1f, 1f);
							Color col = i % 2 == 0 ? new Color(185, 65, 255) : new Color(245, 35, 75);
							WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + dir * 10f, dir * Main.rand.NextFloat(1.8f, 3.8f), col, 0.72f);
						}
					}
				}
			}
			else
			{
				e2PassiveDreamTimer = 0;
			}
		}
	}
}
