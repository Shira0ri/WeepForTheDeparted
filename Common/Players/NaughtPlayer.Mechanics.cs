using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		public void StartUltimateRecastCooldown()
		{
			UltimateRecastCooldown = WeepBalance.Active.UltimateRecastCooldownTicks;
		}

		public int GetEffectiveDashCooldownTicks()
		{
			NaughtBalanceProfile profile = WeepBalance.Active;
			float mult = 1f;
			if (HasFleetingStep)
				mult = MathF.Min(mult, profile.FleetingStepDashCdMult);
			if (HasMirageWeft)
				mult = MathF.Min(mult, profile.MirageWeftDashCdMult);
			return Math.Max(1, (int)MathF.Round(profile.DashCooldownTicks * mult));
		}

		public bool CanCastFlashStep()
		{
			if (IsInUltimate || DashCharges <= 0 || DashRecastCooldown > 0)
				return false;

			bool fullCharges = DashCharges >= WeepBalance.Active.DashMaxCharges;
			if (fullCharges ? DashCooldown > 0 : DashRecastWindow <= 0)
				return false;

			return CasterProjectile.Find<NaughtDash>(Player.whoAmI) == null;
		}

		internal int ConsumeDashCharge()
		{
			NaughtBalanceProfile profile = WeepBalance.Active;
			int maxCharges = Math.Max(1, profile.DashMaxCharges);
			int chargeIndex = Math.Clamp(maxCharges - DashCharges, 0, maxCharges - 1);
			DashCharges = Math.Max(0, DashCharges - 1);
			DashCooldown = GetEffectiveDashCooldownTicks();

			if (DashCharges > 0)
			{
				DashRecastCooldown = profile.DashRecastCooldownTicks;
				DashRecastWindow = profile.DashRecastWindowTicks;
			}
			else
			{
				DashRecastCooldown = 0;
				DashRecastWindow = 0;
			}

			return chargeIndex;
		}

		internal void StartCloneChainFuse(int triggerProjWhoAmI = -1)
		{
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			int fuseTicks = Math.Max(1, WeepBalance.Active.CloneExpiryDelayTicks);
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && CasterProjectile.Slot(p) == Player.whoAmI && p.type == cloneType
					&& p.ModProjectile is NaughtClone clone && !clone.IsMarionetteIndefinite && !clone.SyncDissipating)
				{
					clone.AwaitingChainEnd = false;
					int offset = triggerProjWhoAmI >= 0 && i > triggerProjWhoAmI ? 1 : 0;
					p.timeLeft = fuseTicks + offset;
					if (Main.netMode == NetmodeID.Server)
						p.netUpdate = true;
				}
			}
		}

		public bool CanTriggerRedOniBossEncounter() => !redOniBossEncounterTriggered;

		public void MarkRedOniBossEncounterTriggered()
		{
			redOniBossEncounterTriggered = true;
			noBossAliveTicks = 0;
		}

		private static bool IsAnyBossAliveInWorld()
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (npc.active && npc.lifeMax > 5 && CrimsonKnotGlobalNPC.IsBossTarget(npc))
					return true;
			}
			return false;
		}

		/// <summary>
		/// Mark of the Red Oni opener: floors Slashed Dream and Crimson Knots on the highest-HP
		/// valid target within 1800f px to RedOniOpenerFloor stacks.
		/// </summary>
		public void TryTriggerRedOniOpener(bool applyKnots = true)
		{
			if (!WeepNet.Authority || !HasRedOniTrace)
				return;

			int floor = WeepBalance.Active.RedOniOpenerFloor;
			bool gainedDream = false;
			if (SlashedDream < floor)
			{
				SlashedDream = floor;
				gainedDream = true;
			}

			bool appliedKnots = false;
			if (applyKnots)
			{
				NPC target = FindHighestHpEnemy(Player.MountedCenter, 1800f, ignoreMaxedKnots: true);
				if (target != null && target.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData))
				{
					int toAdd = Math.Max(0, floor - knotData.CrimsonKnotStacks);
					if (toAdd > 0)
					{
						CrimsonKnotGlobalNPC.AddKnot(target, toAdd, target.Center, this);
						CrimsonKnotTransferBeam.SpawnBeam(Player.GetSource_FromThis(), Player.MountedCenter, target.whoAmI);
						appliedKnots = true;
					}
				}
			}

			if (gainedDream || appliedKnots)
			{
				SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.25f, Volume = 0.8f }, Player.MountedCenter);
			}
		}

		private void TriggerVoidPhasing()
		{
			VoidPhasingTimer = VoidPhasingDuration;
			VoidPhasingCooldown = VoidPhasingCooldownDuration;
			AddSlashedDream(WeepBalance.Active.RainleafDreamGrant);
			if (Main.netMode == NetmodeID.Server)
				DomainNet.SendCue(this, 25, Player.Center, variant: 1);

			if (!Main.dedServ)
			{
				SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.5f, Volume = 0.95f }, Player.Center);

				for (int i = 0; i < 16; i++)
				{
					float ang = MathHelper.TwoPi * i / 16f + Main.rand.NextFloat(-0.12f, 0.12f);
					Vector2 dir = ang.ToRotationVector2();
					Color sparkCol = i % 2 == 0 ? new Color(185, 95, 255) : new Color(255, 65, 110);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + dir * 10f, dir * Main.rand.NextFloat(3.5f, 7.5f), sparkCol, 0.9f);
				}

				for (int i = 0; i < 8; i++)
				{
					Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f) + new Vector2(0f, -1.0f);
					Color petalCol = Main.rand.NextBool() ? new Color(210, 120, 255, 225) : new Color(245, 45, 85, 225);
					WeepParticles.Spawn<CrimsonPetalPRT>(Player.MountedCenter + Main.rand.NextVector2Circular(16f, 22f), vel, petalCol, 0.75f);
				}
			}
		}

		private void ResetStillWaterOnDamage()
		{
			bool wasActive = StillWaterFocusTimer >= StillWaterFocusDuration;
			StillWaterFocusTimer = 0;

			if (wasActive && Player.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				SoundEngine.PlaySound(SoundID.Item27 with { Pitch = -0.25f, Volume = 0.55f }, Player.Center);
				for (int i = 0; i < 8; i++)
				{
					float ang = MathHelper.TwoPi * i / 8f + Main.rand.NextFloat(-0.2f, 0.2f);
					Vector2 dir = ang.ToRotationVector2();
					Color col = i % 2 == 0 ? new Color(140, 220, 255) : new Color(195, 165, 255);
					WeepParticles.Spawn<VoidSparkPRT>(Player.MountedCenter + dir * 8f, dir * Main.rand.NextFloat(2.5f, 4.5f), col, 0.65f);
				}
			}
		}

		private bool IsAnyBossAliveNearby(float maxDist)
		{
			float maxDistSq = maxDist * maxDist;
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (npc.active && CrimsonKnotGlobalNPC.IsBossTarget(npc) && Vector2.DistanceSquared(Player.MountedCenter, npc.Center) <= maxDistSq)
					return true;
			}
			return false;
		}

		internal void MarkE2CombatActivity(NPC target, int damageDone)
		{
			if (damageDone <= 0)
				return;

			if (target != null && (target.type == NPCID.TargetDummy || target.friendly))
				return;

			e2CombatActivityTimer = E2CombatTimeoutTicks;
		}

		internal int TrySelectNaughtHotbarSlot()
		{
			int naughtType = ModContent.ItemType<Naught>();
			if (Player.inventory != null)
			{
				for (int i = 0; i < 10 && i < Player.inventory.Length; i++)
				{
					Item item = Player.inventory[i];
					if (item != null && !item.IsAir && item.type == naughtType)
					{
						Player.selectedItem = i;
						return i;
					}
				}
			}

			return Player.selectedItem;
		}

		public bool TryActivateUltimate()
		{
			if (!WeepNet.Authority)
				return false;

			if (!Player.active || Player.dead || Player.ghost || Player.CCed)
				return false;

			if (!IsNaughtActive)
				return false;

			if (SlashedDream < MaxSlashedDream || UltimateRecastCooldown > 0)
				return false;

			if (IsInUltimate)
				return false;

			bool isPartial;
			if (Main.netMode == NetmodeID.Server)
			{
				isPartial = DomainNet.BeginUlt(this);
			}
			else if (NihilityDomainSystem.IsFullDomainActive)
			{
				NihilityDomainSystem.HoldFullDomainForUlt(Player.Center);
				isPartial = false;
			}
			else
			{
				NihilityDomainSystem.StartPartialDomainUlt(Player.MountedCenter);
				isPartial = true;
			}

			ultLockedSlot = IsNaughtHeld ? Player.selectedItem : TrySelectNaughtHotbarSlot();
			ChrysosUltLockHelper.BeginCinematicRelease(Player);

			int damage = GetNaughtAbilityDamage();
			float knockback = 8f;
			int projIdx = CasterProjectile.Spawn(Player.GetSource_FromThis(), Player.MountedCenter, Vector2.Zero, ModContent.ProjectileType<SlashedDreamUltimate>(), damage, knockback, Player.whoAmI);
			if (projIdx >= 0 && projIdx < Main.maxProjectiles)
			{
				Projectile proj = Main.projectile[projIdx];
				proj.CritChance = GetNaughtCritChance();
				if (proj.ModProjectile is SlashedDreamUltimate ult)
					ult.IsPartialDomain = isPartial;
				ChrysosAuthoritySystem.NotifyUltCastServer(Player.whoAmI, NihilityProgression.AcheronHeirKey);
				if (bladeUltimateCastId < int.MaxValue)
				{
					bladeUltimateCastId++;
					if (ModLoader.TryGetMod("NowIAmBecomeBlade", out Mod blade))
					{
						try { _ = blade.Call("NotifyAllyUltimateCastV2", Player, Player.Center, bladeUltimateCastId); }
						catch (Exception) { }
					}
				}
				return true;
			}

			if (Main.netMode == NetmodeID.Server)
				DomainNet.EndUlt(this, isPartial);
			else if (isPartial)
				NihilityDomainSystem.DeactivateDomain();

			ultLockedSlot = -1;
			return false;
		}

		public void AddSlashedDream(int amount = 1)
		{
			if (!WeepNet.Authority || amount <= 0)
				return;

			int prevDream = SlashedDream;

			for (int i = 0; i < amount; i++)
			{
				if (SlashedDream < MaxSlashedDream)
				{
					SlashedDream++;
				}
				else if (OverflowDream < CurrentMaxOverflowDream)
				{
					OverflowDream++;
				}
			}

			if (!Main.dedServ && prevDream < MaxSlashedDream && SlashedDream >= MaxSlashedDream)
			{
				SoundEngine.PlaySound(SoundID.Item4 with { Volume = 0.85f, Pitch = 0.15f }, Player.MountedCenter);
			}
		}

		internal bool TryAwardDebuffDream(NaughtPlayer inflictor, int debuffType, ulong applicationTick)
		{
			bool isSelf = ReferenceEquals(inflictor, this);
			int cooldown = AttributedNpcDebuffSystem.IsBalefireBind(debuffType)
				? BalefireBindCooldownTicks
				: (isSelf ? SelfDebuffCooldownTicks : AlliedDebuffCooldownTicks);
			Dictionary<int, ulong> pool = isSelf ? selfDebuffCooldowns : alliedDebuffCooldowns;

			if (pool.TryGetValue(debuffType, out ulong readyAt) && applicationTick < readyAt)
				return false;

			pool[debuffType] = applicationTick + (uint)cooldown;
			AddSlashedDream(1);
			return true;
		}
	}
}
