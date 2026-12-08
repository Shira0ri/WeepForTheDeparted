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
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Common.Visuals.Dismember;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate : WeepProjectile
	{
		private void ExecuteSheathingSnap(NaughtPlayer np)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				NihilityDismember.SnapBackAll();
			else
				DismemberNet.EndCast(CastId);

			// Shatter persistent dimensional cleave seams upon sheathing snap
			for (int i = ActiveSeams.Count - 1; i >= 0; i--)
			{
				UltCleaveSeam3D seam = ActiveSeams[i];
				if (seam.PersistUntilSnap)
				{
					seam.PersistUntilSnap = false;
					seam.Age = 0;
					seam.MaxAge = 18;
					ActiveSeams[i] = seam;
				}
			}

			Cue(13);

			bool hasThunder = np != null && np.HasThunderCore;
			bool hasSync = np != null && np.HasSynchronizedExecution;
			if (np != null)
			{
				Projectile.CritChance = np.GetNaughtCritChance();
			}

			NPC primaryTarget = null;

			for (int i = 0; i < pendingResurgeHits.Count; i++)
			{
				var hit = pendingResurgeHits[i];
				if (hit.NpcWhoAmI >= 0 && hit.NpcWhoAmI < Main.maxNPCs)
				{
					NPC target = Main.npc[hit.NpcWhoAmI];
					if (target.active && target.life > 0 && !target.friendly && (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
						&& target.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration == hit.Generation)
					{
						if (primaryTarget == null || target.boss)
							primaryTarget = target;

						if (np != null)
						{
							np.StrikeNPC(
								target,
								hit.Damage,
								LockedFacingDir,
								crit: true,
								knockBack: 10f,
								sourceProj: Projectile,
								isUltimate: true);
						}
						else
						{
							target.SimpleStrikeNPC(hit.Damage, LockedFacingDir, true, 10f, WeepCompatibility.TrueMelee);
						}

						SpawnImpactVisuals(target.Center, true);
					}
				}
			}
			pendingResurgeHits.Clear();
			if (primaryTarget is not { active: true, life: > 0 })
				primaryTarget = FindPrimaryTarget();

			if (hasThunder)
			{
				Vector2 strikeOrigin = primaryTarget != null ? primaryTarget.Center : Owner.Center + new Vector2(LockedFacingDir * 200f, 0f);
				np.QueueThunderCoreBarrage(primaryTarget?.whoAmI ?? -1, strikeOrigin);
			}

			if (np != null && np.HasVoidHorizon)
			{
				int fissureDmg = np.GetNaughtDamage(WeepBalance.Active.VoidHorizonDamageMult);
				int portalCount = 0;
				int cloneType = ModContent.ProjectileType<NaughtClone>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && CasterProjectile.Slot(p) == Owner.whoAmI && p.type == cloneType)
					{
						int fIdx = CasterProjectile.Spawn(Owner.GetSource_FromThis(), p.Center, Vector2.Zero, ModContent.ProjectileType<VoidFissure>(), fissureDmg, 0f, Owner.whoAmI, ai0: 0f);
						if (fIdx >= 0 && fIdx < Main.maxProjectiles && Main.projectile[fIdx].ModProjectile is VoidFissure vf)
						{
							vf.Init(p.Center, seed: 0.37f * (portalCount + 1), rotation: Main.rand.NextFloat(-0.35f, 0.35f), isFallbackPortal: false);
						}
						portalCount++;
					}
				}

				if (portalCount == 0)
				{
					Vector2 fallbackPos = primaryTarget != null
						? primaryTarget.Center
						: Owner.MountedCenter + new Vector2(LockedFacingDir * 160f, 0f);
					int fIdx = CasterProjectile.Spawn(Owner.GetSource_FromThis(), fallbackPos, Vector2.Zero, ModContent.ProjectileType<VoidFissure>(), fissureDmg, 0f, Owner.whoAmI, ai0: 1f);
					if (fIdx >= 0 && fIdx < Main.maxProjectiles && Main.projectile[fIdx].ModProjectile is VoidFissure vf)
					{
						vf.Init(fallbackPos, seed: 1.15f, rotation: Main.rand.NextFloat(-0.25f, 0.25f), isFallbackPortal: true);
					}
				}
			}

			if (hasSync)
			{
				if (primaryTarget == null || !primaryTarget.active)
					primaryTarget = FindPrimaryTarget();

				Vector2 fallbackCrossCenter = primaryTarget != null && primaryTarget.active
					? primaryTarget.Center
					: Owner.Center + new Vector2(LockedFacingDir * 200f, 0f);

				int cloneType = ModContent.ProjectileType<NaughtClone>();
				var syncClones = new List<NaughtClone>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && CasterProjectile.Slot(p) == Owner.whoAmI && p.type == cloneType && p.ModProjectile is NaughtClone clone)
					{
						syncClones.Add(clone);
					}
				}

				float syncScale = NaughtPlayer.GetSynchronizedCloneScale(syncClones.Count);
				for (int i = 0; i < syncClones.Count; i++)
				{
					syncClones[i].PerformSheathingCrossSlash(primaryTarget, fallbackCrossCenter, syncScale, emitRuptureFlash: i == 0);
				}
			}

			if (np != null && np.HasEmancipatorWill)
			{
				np.EmancipatorCritBuffTimer = 600;
			}

			if (np != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				np.AddUltCameraRecoil(new Vector2(LockedFacingDir * 14f, 2f));
				np.PunchUltCameraZoom(-0.24f);
			}
			NihilityDomainSystem.AnomalyPulse = 0.85f;
			SpawnWaterRipple(new UltCoord3D(0f, WaterPlaneU, 0f), 220f, 26, 0.85f, doubleRing: true);
			hitstopFrames = 8;
		}

		private void ExecuteStygianResurge(float resurgeAngle, float tilt)
		{
			var uniqueKnotRoots = new HashSet<int>();
			var cutRoots = new HashSet<int>();
			if (Main.netMode == NetmodeID.SinglePlayer)
				Cue(10);

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				naughtPlayer.AddUltCameraRecoil(new Vector2(-24f, -4f));
				naughtPlayer.PunchUltCameraZoom(-0.56f, -0.014f);
			}

			NihilityDomainSystem.NegativeFlash = 1.0f;
			NihilityDomainSystem.AnomalyPulse = 1.0f;
			hitstopFrames = 5;

			NPC primaryTarget = FindPrimaryTarget();
			Vector2 lockedCenter = Main.netMode != NetmodeID.SinglePlayer ? UltOrigin + new Vector2(LockedFacingDir * 160f, 0f)
				: naughtPlayer.UltCameraLocked ? naughtPlayer.UltLockedScreenPos + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
				: Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
			Vector2 cleaveCenter = primaryTarget != null ? primaryTarget.Center : lockedCenter;
			SendImpact(10, 0, cleaveCenter, primaryTarget);

			// Monumental screen-splitting horizontal cleave seam held until sheathing snap
			ActiveSeams.Add(new UltCleaveSeam3D
			{
				WorldCenter = cleaveCenter,
				Angle = resurgeAngle,
				HalfLength = Main.screenWidth * 0.95f,
				HalfWidth = 52f,
				Seed = 0.91f,
				Age = 0,
				MaxAge = 240,
				PersistUntilSnap = true
			});

			SpawnImpactVisuals(cleaveCenter, true);

			NaughtBalanceProfile profile = WeepBalance.Active;
			int baseDamage = Projectile.damage > 0 ? Projectile.damage : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC target = Main.npc[i];
				if (IsValidUltimateTarget(target))
				{
					float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
					if (dist < 2200f)
					{
						NPC root = CrimsonKnotGlobalNPC.ResolveKnotAnchor(target) ?? target;
						var knotNPC = root.GetGlobalNPC<CrimsonKnotGlobalNPC>();
						int remainingKnots = uniqueKnotRoots.Add(root.whoAmI) ? knotNPC.CrimsonKnotStacks : 0;
						if (remainingKnots > 0)
						{
							knotNPC.ClearCrimsonKnot();
						}

						totalKnotsDetonatedInUlt += remainingKnots;
						if (remainingKnots > 0)
						{
							TryTriggerDepartedSiphon(naughtPlayer, target.Center, remainingKnots);
						}

						bool hasE5 = naughtPlayer != null && naughtPlayer.HasEidolon5;
						bool hasKarma = naughtPlayer != null && naughtPlayer.HasKarmaSever;
						float resurgeBaseMult = hasE5 ? profile.E5ResurgeBaseMult : profile.ResurgeBaseMult;
						float resurgeKnotMult = hasE5 ? profile.E5ResurgeKnotMult : profile.ResurgeKnotMult;
						float resurgeKarmaScale = hasKarma ? profile.KarmaSeverResurgeBonusMult : 1f;
						int resurgeDamage = (int)((baseDamage * resurgeBaseMult + remainingKnots * baseDamage * resurgeKnotMult) * resurgeKarmaScale);

						pendingResurgeHits.Add(new PendingResurgeHit
						{
							NpcWhoAmI = target.whoAmI,
							Generation = target.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration,
							Damage = resurgeDamage,
							DetonatedKnots = remainingKnots
						});

						if (Main.netMode == NetmodeID.SinglePlayer || cutRoots.Add(root.whoAmI))
							DismemberNet.TriggerGroup(naughtPlayer, CastId, target, resurgeAngle, 280, 2);

						for (int d = 0; !Main.dedServ && d < 25; d++)
						{
							Vector2 vel = Main.rand.NextVector2Circular(8f, 8f);
							Dust dust = Dust.NewDustPerfect(target.Center, DustID.CrimsonTorch, vel, 100, default, 1.8f);
							dust.noGravity = true;
						}
					}
				}
			}

			if (naughtPlayer != null)
			{
				int refundedCharges = naughtPlayer.OverflowDream;
				naughtPlayer.SlashedDream = ChrysosDebug.InfiniteUltEnergy ? NaughtPlayer.MaxSlashedDream : refundedCharges;
				naughtPlayer.OverflowDream = 0;

				if (refundedCharges > 0)
				{
					if (!Main.dedServ)
						SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.35f, Volume = 0.85f }, Owner.Center);
				}

				if (naughtPlayer.HasEmancipatorWill)
				{
					int knotRefund = Math.Min(totalKnotsDetonatedInUlt / 3, profile.EmancipatorMaxDreamRefund);
					if (knotRefund > 0)
					{
						naughtPlayer.AddSlashedDream(knotRefund);
						if (refundedCharges == 0)
						{
							if (!Main.dedServ)
								SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.45f, Volume = 0.85f }, Owner.Center);
						}
						if (Owner.whoAmI == Main.myPlayer && !Main.dedServ)
						{
							CombatText.NewText(Owner.Hitbox, new Color(255, 195, 75), $"+{knotRefund} Slashed Dream", dramatic: true);
						}
					}
				}
			}
		}
	}
}
