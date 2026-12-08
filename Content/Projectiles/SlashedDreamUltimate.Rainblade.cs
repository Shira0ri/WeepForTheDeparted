using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate : WeepProjectile
	{
		private void ExecutePreemptiveRainblade(int preIndex, float angle)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
				Cue(8, (byte)preIndex);

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				// Subtle ~30% directional recoil along the forward-depth cut vector (zero random shake)
				Vector2 preRecoil = new(LockedFacingDir * 4.5f, preIndex == 2 ? 4f : -1.5f);
				naughtPlayer.AddUltCameraRecoil(preRecoil);
				naughtPlayer.PunchUltCameraZoom(-0.08f);
			}

			NihilityDomainSystem.AnomalyPulse = Math.Max(NihilityDomainSystem.AnomalyPulse, 0.36f);
			hitstopFrames = 1;

			NPC primaryTarget = FindPrimaryTarget();
			Vector2 forwardAnchor = UltOrigin + new Vector2(LockedFacingDir * 120f, preIndex == 2 ? 28f : -6f);
			Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : forwardAnchor;
			SendImpact(8, (byte)preIndex, cutCenter, primaryTarget);

			if (!Main.dedServ)
				ActiveSeams.Add(new UltCleaveSeam3D
				{
					WorldCenter = cutCenter,
					Angle = angle,
					HalfLength = Main.screenWidth * 0.42f,
					HalfWidth = 8.5f,
					Seed = 0.13f * preIndex,
					Age = 0,
					MaxAge = 20,
					PersistUntilSnap = false
				});

			if (naughtPlayer != null)
			{
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			}

			NaughtBalanceProfile profile = WeepBalance.Active;
			int baseDamage = Projectile.damage > 0 ? Projectile.damage : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);
			float combinedBaseMult = (naughtPlayer != null && naughtPlayer.HasEidolon3) ? profile.E3RainbladeBaseMult : profile.RainbladeBaseMult;
			float preBaseMult = combinedBaseMult * 0.25f;
			int preDamage = Math.Max(1, (int)(baseDamage * preBaseMult));
			int enemiesHit = 0;

			// 25% base damage forward slash; consumes 0 Knots and avoids main-hit Ruin/Tide charm procs
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC target = Main.npc[i];
				if (IsValidUltimateTarget(target))
				{
					float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
					if (dist < 1800f)
					{
						if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
						{
							if (naughtPlayer != null)
							{
								naughtPlayer.StrikeNPC(
									target,
									preDamage,
									LockedFacingDir,
									crit: null,
									knockBack: 2f,
									sourceProj: Projectile,
									isUltimate: true);
							}
							else
							{
								target.SimpleStrikeNPC(preDamage, LockedFacingDir, false, 2f, WeepCompatibility.TrueMelee);
							}
						}

						SpawnPreemptiveImpactVisuals(target.Center, angle);
						enemiesHit++;
					}
				}
			}

			if (enemiesHit == 0)
			{
				SpawnPreemptiveImpactVisuals(cutCenter, angle);
			}
		}

		private void ExecuteRainblade(int index, float angle, float tilt)
		{
			var uniqueKnotRoots = new HashSet<int>();
			var cutRoots = new HashSet<int>();
			if (Main.netMode == NetmodeID.SinglePlayer)
				Cue(9, (byte)index);

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			if (naughtPlayer != null && Owner.whoAmI == Main.myPlayer && !Main.dedServ)
			{
				Vector2 recoilVec = index switch
				{
					1 => new Vector2(14f, 2f),
					2 => new Vector2(-12f, -15f),
					_ => new Vector2(16f, 22f)
				};
				naughtPlayer.AddUltCameraRecoil(recoilVec);
				naughtPlayer.PunchUltCameraZoom(index == 3 ? -0.45f : -0.28f);
			}

			NihilityDomainSystem.AnomalyPulse = index == 3 ? 1.0f : 0.90f;
			NihilityDomainSystem.NegativeFlash = index == 3 ? 0.50f : 0.38f;

			// Hardest hitstop of the 3 Rainblades on Rainblade 3
			hitstopFrames = index == 3 ? 5 : 3;

			NPC primaryTarget = FindPrimaryTarget();
			Vector2 lockedCenter = Main.netMode != NetmodeID.SinglePlayer ? UltOrigin + new Vector2(LockedFacingDir * 160f, 0f)
				: naughtPlayer.UltCameraLocked ? naughtPlayer.UltLockedScreenPos + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f)
				: Main.screenPosition + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
			Vector2 cutCenter = primaryTarget != null ? primaryTarget.Center : lockedCenter;
			SendImpact(9, (byte)index, cutCenter, primaryTarget);

			// Crisp shader-rendered dimensional scar across cut angle
			ActiveSeams.Add(new UltCleaveSeam3D
			{
				WorldCenter = cutCenter,
				Angle = angle,
				HalfLength = Main.screenWidth * 0.72f,
				HalfWidth = index == 3 ? 28f : 18f,
				Seed = 0.23f * index,
				Age = 0,
				MaxAge = 44,
				PersistUntilSnap = false
			});

			SpawnImpactVisuals(cutCenter, false);

			if (naughtPlayer != null)
			{
				Projectile.CritChance = naughtPlayer.GetNaughtCritChance();
			}

			NaughtBalanceProfile profile = WeepBalance.Active;
			int baseDamage = Projectile.damage > 0 ? Projectile.damage : (naughtPlayer?.GetNaughtAbilityDamage() ?? profile.BaseSwordDamage);
			int enemiesHit = 0;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC target = Main.npc[i];
				if (IsValidUltimateTarget(target))
				{
					float dist = Vector2.Distance(Owner.MountedCenter, target.Center);
					if (dist < 1800f)
					{
						NPC root = CrimsonKnotGlobalNPC.ResolveKnotAnchor(target) ?? target;
						var knotNPC = root.GetGlobalNPC<CrimsonKnotGlobalNPC>();
						int detonated = uniqueKnotRoots.Add(root.whoAmI) ? knotNPC.DetonateKnots(3) : 0;
						totalKnotsDetonatedInUlt += detonated;
						if (detonated > 0)
						{
							TryTriggerDepartedSiphon(naughtPlayer, target.Center, detonated);
						}

						if (naughtPlayer != null && naughtPlayer.HasBladesongRain && detonated > 0)
						{
							SpawnBladesongNeedles(naughtPlayer, profile, target, detonated);
						}

						// Rainblade 1 & 2 deal 75% base + 100% knot bonus here (paired with 25% preemptive slash); Rainblade 3 deals 100% base + 100% knot bonus
						bool hasE3 = naughtPlayer != null && naughtPlayer.HasEidolon3;
						float combinedBaseMult = hasE3 ? profile.E3RainbladeBaseMult : profile.RainbladeBaseMult;
						bool hasPreSplit = index <= 2;
						float rainbladeBaseMult = hasPreSplit ? combinedBaseMult * 0.75f : combinedBaseMult;
						float rainbladeKnotMult = hasE3 ? profile.E3RainbladeKnotMult : profile.RainbladeKnotMult;
						int strikeDamage = (int)(baseDamage * rainbladeBaseMult + detonated * baseDamage * rainbladeKnotMult);
						if (!target.dontTakeDamage || target.type == NPCID.TargetDummy)
						{
							if (naughtPlayer != null)
							{
								naughtPlayer.StrikeNPC(
									target,
									strikeDamage,
									LockedFacingDir,
									crit: null,
									knockBack: 4f,
									sourceProj: Projectile,
									isUltimate: true);
							}
							else
							{
								target.SimpleStrikeNPC(strikeDamage, LockedFacingDir, false, 4f, WeepCompatibility.TrueMelee);
							}
						}

						if (Main.netMode == NetmodeID.SinglePlayer || cutRoots.Add(root.whoAmI))
							DismemberNet.TriggerGroup(naughtPlayer, CastId, target, angle, 240, 14);

						for (int d = 0; d < 12 + detonated * 6; d++)
						{
							int dustType = detonated > 0 ? DustID.CrimsonTorch : DustID.Shadowflame;
							Vector2 vel = Main.rand.NextVector2Circular(6f, 6f);
							Dust dust = Dust.NewDustPerfect(target.Center, dustType, vel, 100, default, 1.5f);
							dust.noGravity = true;
						}

						enemiesHit++;
					}
				}
			}

			if (!Main.dedServ && enemiesHit == 0)
			{
				SpawnRainbladeEmptyDust(cutCenter, angle);
			}
		}

		private void SpawnBladesongNeedles(NaughtPlayer naughtPlayer, NaughtBalanceProfile profile, NPC target, int detonated)
		{
			int needleDamage = naughtPlayer.GetNaughtAbilityDamage(profile.BladesongNeedleMult);
			int needleCrit = naughtPlayer.GetNaughtCritChance();
			int originRootWhoAmI = BloodBlossomNeedle.GetRootNpcIndex(target);
			float encodedOrigin = originRootWhoAmI >= 0 ? originRootWhoAmI + 1f : 0f;
			float baseFanAngle = Main.rand.NextFloat(MathHelper.TwoPi);

			for (int n = 0; n < detonated; n++)
			{
				BloodBlossomNeedle.EnforceCap(Owner.whoAmI);
				float fanAngle = baseFanAngle + MathHelper.TwoPi * (n / (float)detonated) + Main.rand.NextFloat(-0.28f, 0.28f);
				Vector2 needleVel = fanAngle.ToRotationVector2() * Main.rand.NextFloat(12f, 16f);
				float launchUpdates = Main.rand.Next(30, 42);
				int nIdx = CasterProjectile.Spawn(
					Owner.GetSource_FromThis(),
					target.Center,
					needleVel,
					ModContent.ProjectileType<BloodBlossomNeedle>(),
					needleDamage,
					2f,
					Owner.whoAmI,
					ai0: encodedOrigin,
					ai1: launchUpdates);
				if (nIdx >= 0 && nIdx < Main.maxProjectiles)
				{
					Main.projectile[nIdx].CritChance = needleCrit;
				}
			}
		}

		private static void SpawnRainbladeEmptyDust(Vector2 cutCenter, float angle)
		{
			Vector2 dir = angle.ToRotationVector2();
			Vector2 slashStart = cutCenter - dir * (Main.screenWidth * 0.65f);
			Vector2 slashEnd = cutCenter + dir * (Main.screenWidth * 0.65f);
			for (int d = 0; !Main.dedServ && d < 20; d++)
			{
				Vector2 pos = Vector2.Lerp(slashStart, slashEnd, Main.rand.NextFloat());
				Dust dust = Dust.NewDustPerfect(pos, DustID.CrimsonTorch, Main.rand.NextVector2Circular(3f, 3f), 100, default, 1.4f);
				dust.noGravity = true;
			}
		}
	}
}
