using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Systems
{
	public partial class CrimsonKnotSystem : ModSystem
	{
		private static void UpdateCrucibleVisualHeatAndParticles(Player localPlayer, NaughtPlayer naughtPlayer)
		{
			if (Main.dedServ)
				return;

			int cloneType = ModContent.ProjectileType<NaughtClone>();
			float radiusSq = NaughtClone.CrucibleRadius * NaughtClone.CrucibleRadius;

			for (int pIdx = 0; pIdx < Main.maxProjectiles; pIdx++)
			{
				Projectile p = Main.projectile[pIdx];
				if (!p.active || p.type != cloneType || p.ModProjectile is not NaughtClone clone)
					continue;

				clone.CrucibleActiveOverlapMax = 0;
				clone.CrucibleHasBurningTarget = false;

				var ownerNaught = clone.Owner?.GetModPlayer<NaughtPlayer>();
				if (ownerNaught == null || !ownerNaught.HasShadowCrucible)
					continue;

				Vector2 clonePos = p.Center;
				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC npc = Main.npc[i];
					if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
						continue;

					if (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
						continue;

					if (Vector2.DistanceSquared(clonePos, npc.Hitbox.ClosestPointInRect(clonePos)) >= radiusSq)
						continue;

					NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(npc);
					if (anchor == null || !anchor.active || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
						continue;

					if (anchorData.CrucibleOverlapCount > clone.CrucibleActiveOverlapMax)
					{
						clone.CrucibleActiveOverlapMax = anchorData.CrucibleOverlapCount;
					}

					if (npc.lifeRegen < 0 || anchor.lifeRegen < 0)
					{
						clone.CrucibleHasBurningTarget = true;
					}
				}
			}

			if (NihilityTimeStopSystem.IsFrozen || naughtPlayer == null || !naughtPlayer.HasShadowCrucible)
				return;

			int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
					continue;

				if (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
					continue;

				NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(npc);
				if (anchor == null || !anchor.active || !anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
					continue;

				if (anchorData.CrucibleOverlapCount <= 0 && !anchor.HasBuff(crucibleDebuffType))
					continue;

				bool isBurning = npc.lifeRegen < 0 || anchor.lifeRegen < 0;
				if (anchorData.CrucibleOverlapCount > 0 && isBurning)
				{
					int chance = Math.Max(4, 14 - anchorData.CrucibleOverlapCount * 3);
					if (Main.rand.NextBool(chance))
					{
						Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
						Vector2 vel = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), -Main.rand.NextFloat(1.1f, 2.4f));
						Color col = Main.rand.NextBool() ? new Color(195, 55, 255) : new Color(255, 45, 95);
						WeepParticles.Spawn<VoidSparkPRT>(pos, vel, col, 0.65f + 0.1f * anchorData.CrucibleOverlapCount);
					}
				}
				else if (Main.rand.NextBool(18))
				{
					Vector2 pos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
					Dust d = Dust.NewDustPerfect(pos, DustID.Shadowflame, -Vector2.UnitY * Main.rand.NextFloat(0.35f, 0.85f), 130, default, 0.85f);
					d.noGravity = true;
				}
			}
		}

		private void ProcessRedOniBossPass(Player localPlayer, NaughtPlayer naughtPlayer)
		{
			if (naughtPlayer == null)
				return;

			bool hasRedOni = naughtPlayer.HasRedOniTrace;
			bool hasNaughtInInv = naughtPlayer.HasNaughtInInventory();
			bool canAward = hasRedOni && hasNaughtInInv;
			Vector2 playerCenter = localPlayer.MountedCenter;

			bool anyBossInRange = false;
			int vanillaEoWCurrentLife = 0;
			int vanillaEoWCount = 0;
			NPC vanillaEoWNearest = null;
			float vanillaEoWNearestDistSq = float.MaxValue;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.lifeMax <= 5 || !CrimsonKnotGlobalNPC.IsBossTarget(npc))
					continue;

				float distSq = Vector2.DistanceSquared(playerCenter, npc.Center);
				if (distSq < 1800f * 1800f)
				{
					anyBossInRange = true;
				}

				if (CrimsonKnotGlobalNPC.IsVanillaEoWSegment(npc))
				{
					vanillaEoWCount++;
					vanillaEoWCurrentLife += Math.Max(0, npc.life);
					if (distSq < vanillaEoWNearestDistSq)
					{
						vanillaEoWNearestDistSq = distSq;
						vanillaEoWNearest = npc;
					}
					continue;
				}

				NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(npc);
				if (anchor == null || anchor.whoAmI != npc.whoAmI || anchor.lifeMax <= 5)
					continue;

				if (!IsAnchorNearCombat(anchor, playerCenter))
					continue;

				if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData))
				{
					float currentRatio = MathHelper.Clamp(anchor.life / (float)anchor.lifeMax, 0f, 1f);
					int crossed = knotData.EvaluateRedOniMilestones(currentRatio, canAward, naughtPlayer);
					if (crossed > 0)
					{
						int dreamGain = crossed * WeepBalance.Active.RedOniMilestoneDream;
						naughtPlayer.AddSlashedDream(dreamGain);
						CrimsonKnotGlobalNPC.TriggerMilestoneFeedback(localPlayer, anchor, dreamGain);
					}
				}
			}

			if (vanillaEoWCount > 0)
			{
				if (vanillaEoWCurrentLife > vanillaEoWPeakTotalLife)
				{
					vanillaEoWPeakTotalLife = vanillaEoWCurrentLife;
				}

				if (vanillaEoWPeakTotalLife > 0 && vanillaEoWNearestDistSq < 2400f * 2400f)
				{
					float eowRatio = MathHelper.Clamp(vanillaEoWCurrentLife / (float)vanillaEoWPeakTotalLife, 0f, 1f);
					naughtPlayer.EnsureSession();
					vanillaEoWMilestones.TryGetValue(naughtPlayer.NetworkSession, out byte mask);
					int crossed = 0;
					for (int t = 0; t < CrimsonKnotGlobalNPC.RedOniThresholds.Length; t++)
					{
						byte bit = (byte)(1 << t);
						float threshold = CrimsonKnotGlobalNPC.RedOniThresholds[t];
						if ((mask & bit) == 0 && eowRatio <= threshold)
						{
							mask |= bit;
							if (canAward)
							{
								crossed++;
							}
						}
					}

					vanillaEoWMilestones[naughtPlayer.NetworkSession] = mask;
					if (crossed > 0)
					{
						int dreamGain = crossed * WeepBalance.Active.RedOniMilestoneDream;
						naughtPlayer.AddSlashedDream(dreamGain);
						CrimsonKnotGlobalNPC.TriggerMilestoneFeedback(localPlayer, vanillaEoWNearest, dreamGain);
					}
				}
			}
			else
			{
				vanillaEoWPeakTotalLife = 0;
				vanillaEoWMilestones.Clear();
			}

			if (anyBossInRange && canAward && naughtPlayer.CanTriggerRedOniBossEncounter())
			{
				naughtPlayer.MarkRedOniBossEncounterTriggered();
				naughtPlayer.TryTriggerRedOniOpener(applyKnots: true);
			}
		}

		private static bool IsAnchorNearCombat(NPC anchor, Vector2 playerCenter)
		{
			if (Vector2.DistanceSquared(playerCenter, anchor.Center) < 2400f * 2400f)
				return true;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC seg = Main.npc[i];
				if (seg.active && seg.realLife == anchor.whoAmI && Vector2.DistanceSquared(playerCenter, seg.Center) < 1800f * 1800f)
					return true;
			}

			return false;
		}
	}
}
