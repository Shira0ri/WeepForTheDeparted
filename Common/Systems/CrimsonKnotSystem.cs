using System;
using System.Collections.Generic;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems
{
	/// <summary>
	/// ModSystem that ensures Crimson Knot debuff tracking, pop animation timers,
	/// ambient particles, and Red Oni boss openers/milestones update reliably for ALL NPCs every frame.
	/// Running in PostUpdateNPCs guarantees it cannot be skipped or bypassed by any
	/// NPCLoader.NPCAI or custom AI detour hooks (such as Calamity Overhaul's Brutal NPCs).
	/// </summary>
	public partial class CrimsonKnotSystem : ModSystem
	{
		internal static ulong DebuffTick { get; private set; }

		private int vanillaEoWPeakTotalLife = 0;
		private readonly Dictionary<uint, byte> vanillaEoWMilestones = new();

		public override void PostSetupContent()
		{
			ChrysosVulnerabilitySystem.RegisterCappedVulnerability(CrimsonKnotGlobalNPC.GetAbyssGripVulnerability);
		}

		public override void ClearWorld()
		{
			vanillaEoWPeakTotalLife = 0;
			vanillaEoWMilestones.Clear();
			DebuffTick = 0;
			BloodLotusShockwave.ResetGlobalHitCooldowns();
		}

		public override void OnWorldUnload()
		{
			BloodLotusShockwave.ResetGlobalHitCooldowns();
		}

		public override void PreUpdateEntities()
		{
			if (Main.netMode != NetmodeID.MultiplayerClient && !NihilityTimeStopSystem.IsFrozen)
				DebuffTick++;
		}

		public override void PostUpdateNPCs()
		{
			CrimsonKnotGlobalNPC.RefreshCrucibleOverlapsIfNeeded();

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active)
					continue;

				if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData))
				{
					if (WeepNet.Authority)
					{
						knotData.MarionetteTetherCount = 0;
						knotData.MarionetteTetherAnchorSum = Vector2.Zero;
					}

					knotData.UpdateFromSystem(npc);
				}
			}

			if (WeepNet.Authority)
			{
				PropagateMarionetteDebuffs();
				UpdateMarionetteTetherCrowdControl();
				foreach (Player player in Main.ActivePlayers)
					if (!player.dead && !player.ghost)
						ProcessRedOniBossPass(player, player.GetModPlayer<NaughtPlayer>());
				foreach (NPC npc in Main.ActiveNPCs)
					npc.GetGlobalNPC<CrimsonKnotGlobalNPC>().MarkNetChanges(npc);
			}

			if (!Main.dedServ && Main.LocalPlayer is { active: true, dead: false } listener)
				UpdateCrucibleVisualHeatAndParticles(listener, listener.GetModPlayer<NaughtPlayer>());
		}

		private static bool IsInternalWeepDebuff(int buffType)
		{
			return buffType == ModContent.BuffType<AbyssGripDebuff>()
				|| buffType == ModContent.BuffType<WitheredRiverDebuff>()
				|| buffType == ModContent.BuffType<ShadowCrucibleDebuff>()
				|| buffType == ModContent.BuffType<RainleafCooldownBuff>()
				|| AttributedNpcDebuffSystem.IsBalefireBind(buffType);
		}

		private static void PropagateMarionetteDebuffs()
		{
			if (NihilityTimeStopSystem.IsFrozen)
				return;

			int cloneType = ModContent.ProjectileType<NaughtClone>();

			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || p.type != cloneType || p.ModProjectile is not NaughtClone clone)
					continue;

				Player owner = clone.Owner;
				if (owner is not { active: true, dead: false, ghost: false }
					|| !owner.GetModPlayer<NaughtPlayer>().HasShadowMarionette || clone.MarionetteTetherNPCs.Count < 2)
					continue;

				for (int s = 0; s < clone.MarionetteTetherNPCs.Count; s++)
				{
					int sourceId = clone.MarionetteTetherNPCs[s];
					if (sourceId < 0 || sourceId >= Main.maxNPCs)
						continue;

					NPC sourceNpc = Main.npc[sourceId];
					if (!sourceNpc.active || sourceNpc.friendly || sourceNpc.isLikeATownNPC)
						continue;

					if (!sourceNpc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var sourceData))
						continue;

					sourceData.PruneExpiredMarionetteDebuffs(sourceNpc);

					for (int b = 0; b < NPC.maxBuffs; b++)
					{
						int debuffType = sourceNpc.buffType[b];
						int duration = sourceNpc.buffTime[b];

						if (debuffType <= 0 || debuffType >= Main.debuff.Length || !Main.debuff[debuffType] || duration <= 0)
							continue;

						if (IsInternalWeepDebuff(debuffType) || sourceData.MarionetteSharedDebuffs.Contains(debuffType))
							continue;

						for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
						{
							int targetId = clone.MarionetteTetherNPCs[t];
							if (targetId == sourceId || targetId < 0 || targetId >= Main.maxNPCs)
								continue;

							NPC targetNpc = Main.npc[targetId];
							if (!targetNpc.active || targetNpc.friendly || targetNpc.isLikeATownNPC)
								continue;

							if (targetNpc.dontTakeDamage && targetNpc.type != NPCID.TargetDummy)
								continue;

							if (debuffType < targetNpc.buffImmune.Length && targetNpc.buffImmune[debuffType])
								continue;

							if (!targetNpc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var targetData))
								continue;

							targetData.PruneExpiredMarionetteDebuffs(targetNpc);

							int before = AttributedNpcDebuffSystem.ReadRemaining(targetNpc, debuffType);
							if (before > 0 && !targetData.MarionetteSharedDebuffs.Contains(debuffType))
								continue;

							if (AttributedNpcDebuffSystem.Apply(owner, targetNpc, debuffType, duration) > 0)
								targetData.MarionetteSharedDebuffs.Add(debuffType);
						}
					}
				}
			}
		}

		private static void UpdateMarionetteTetherCrowdControl()
		{
			int cloneType = ModContent.ProjectileType<NaughtClone>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || p.type != cloneType || p.ModProjectile is not NaughtClone clone
					|| clone.Owner is not { active: true, dead: false } caster || !caster.GetModPlayer<NaughtPlayer>().HasShadowMarionette)
					continue;

				for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
				{
					int tetherId = clone.MarionetteTetherNPCs[t];
					if (tetherId >= 0 && tetherId < Main.maxNPCs && Main.npc[tetherId].active && Main.npc[tetherId].TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var kd))
					{
						kd.MarionetteTetherCount++;
						kd.MarionetteTetherAnchorSum += clone.Projectile.Center;
					}
				}
			}

			if (NihilityTimeStopSystem.IsFrozen)
				return;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.immortal || npc.CountsAsACritter || npc.type == NPCID.TargetDummy || CrimsonKnotGlobalNPC.IsBossTarget(npc))
					continue;

				if (!npc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var kd) || kd.MarionetteTetherCount <= 0)
					continue;

				if (Main.netMode == NetmodeID.Server && WeepNet.Tick % 10 == 0)
					npc.netUpdate = true;
				int effectiveClones = Math.Min(kd.MarionetteTetherCount, NaughtClone.MaxMarionetteClones);

				float slowRatio = 0.25f + 0.05f * (effectiveClones - 1);
				Vector2 moveDelta = npc.position - npc.oldPosition;
				if (moveDelta.LengthSquared() < 1600f)
				{
					npc.position.X -= moveDelta.X * slowRatio;
					if (npc.noGravity)
					{
						npc.position.Y -= moveDelta.Y * slowRatio;
					}
				}

				if (npc.knockBackResist > 0f)
				{
					Vector2 centroid = kd.MarionetteTetherAnchorSum / kd.MarionetteTetherCount;
					Vector2 toAnchor = centroid - npc.Center;
					float dist = toAnchor.Length();
					if (dist > NaughtClone.MarionetteSlackRadius && dist < NaughtClone.MarionetteTetherRange * 1.25f)
					{
						float stretch = MathHelper.Clamp((dist - NaughtClone.MarionetteSlackRadius) / (NaughtClone.MarionetteTetherRange - NaughtClone.MarionetteSlackRadius), 0f, 1f);
						float pullAccel = (0.18f + 0.08f * effectiveClones) * stretch * MathHelper.Clamp(npc.knockBackResist, 0.25f, 1f);
						Vector2 pullDir = toAnchor / dist;

						npc.velocity.X += pullDir.X * pullAccel;
						if (npc.noGravity)
						{
							npc.velocity.Y += pullDir.Y * pullAccel;
						}
						else if (pullDir.Y < 0f && npc.velocity.Y < 0f)
						{
							npc.velocity.Y += pullDir.Y * pullAccel * 0.45f;
						}
					}
				}
			}
		}
	}
}
