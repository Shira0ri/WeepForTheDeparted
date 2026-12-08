using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		public void UpdateFromSystem(NPC npc)
		{
			if (npc == null || !npc.active)
				return;

			if (LastUpdatedFrame == (int)Main.GameUpdateCount)
				return;
			LastUpdatedFrame = (int)Main.GameUpdateCount;

			if (PopTimer > 0)
				PopTimer--;

			if (WitheredRiverFallbackTimer > 0 && !NihilityTimeStopSystem.IsFrozen)
				WitheredRiverFallbackTimer--;

			bool hasWitheredRiver = HasWitheredRiverDebuff(npc);
			WitheredRiverVisualFade = hasWitheredRiver
				? MathF.Min(WitheredRiverVisualFade + 1f / 14f, 1f)
				: MathF.Max(WitheredRiverVisualFade - 1f / 20f, 0f);
			if (WitheredRiverApplyFlash > 0f)
				WitheredRiverApplyFlash = MathF.Max(WitheredRiverApplyFlash - 1f / 18f, 0f);

			PruneExpiredMarionetteDebuffs(npc);

			if (!Main.dedServ && CrimsonKnotStacks > 0 && Main.rand.NextBool(6))
			{
				Vector2 dustPos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
				Dust d = Dust.NewDustPerfect(dustPos, DustID.Shadowflame, -Vector2.UnitY * Main.rand.NextFloat(0.4f, 1.0f), 120, default, 0.9f);
				d.noGravity = true;
			}

			if (!Main.dedServ && hasWitheredRiver)
			{
				if (Main.rand.NextBool(4))
				{
					Vector2 dustPos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
					bool crimsonMote = Main.rand.NextBool(3);
					int dustType = crimsonMote ? DustID.CrimsonTorch : DustID.Ash;
					Vector2 dustVel = new Vector2(Main.rand.NextFloat(-0.55f, 0.55f), Main.rand.NextFloat(0.35f, 1.15f));
					Color dustColor = crimsonMote ? new Color(195, 38, 62) : new Color(185, 168, 174);
					Dust d = Dust.NewDustPerfect(dustPos, dustType, dustVel, 120, dustColor, crimsonMote ? 0.95f : 1.05f);
					d.noGravity = true;
				}

				if (Main.rand.NextBool(12))
				{
					Vector2 sparkPos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
					Vector2 sparkVel = new Vector2(Main.rand.NextFloat(-0.6f, 0.6f), Main.rand.NextFloat(0.5f, 1.4f));
					Color sparkCol = Main.rand.NextBool(3) ? new Color(215, 195, 200) : new Color(210, 32, 60);
					WeepParticles.Spawn<VoidSparkPRT>(sparkPos, sparkVel, sparkCol, 0.55f);
				}
			}

			if (!Main.dedServ && HasAbyssGripDebuff(npc) && Main.rand.NextBool(8))
			{
				Vector2 dustPos = npc.position + new Vector2(Main.rand.NextFloat(npc.width), Main.rand.NextFloat(npc.height));
				bool violetMote = Main.rand.NextBool(3);
				int dustType = violetMote ? DustID.Shadowflame : DustID.CrimsonTorch;
				Vector2 dustVel = new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), Main.rand.NextFloat(-0.55f, 0.25f));
				Color dustColor = violetMote ? new Color(185, 75, 255) : new Color(235, 35, 75);
				Dust d = Dust.NewDustPerfect(dustPos, dustType, dustVel, 130, dustColor, violetMote ? 0.90f : 0.80f);
				d.noGravity = true;
			}

			if (WeepNet.Authority)
				SyncCrucibleState(npc);
		}

		public override void OnKill(NPC npc)
		{
			if (!WeepNet.Authority || npc == null)
				return;

			CrucibleAccumulatedDot = 0f;
			CrucibleOverlapCount = 0;
			CrucibleExposedThisCycle = false;
			CrucibleDisplayedChargeRatio = 0f;
			CrucibleOwnerWhoAmI = -1;
			WitheredRiverFallbackTimer = 0;
			WitheredRiverVisualFade = 0f;
			WitheredRiverApplyFlash = 0f;

			if (npc.lifeMax > 5 && IsBossTarget(npc) && !IsVanillaEoWSegment(npc) && (ResolveKnotAnchor(npc) ?? npc) == npc)
			{
				foreach (Player player in Main.ActivePlayers)
				{
					var naught = player.GetModPlayer<NaughtPlayer>();
					if (player.dead || !naught.HasRedOniTrace || !naught.HasNaughtInInventory()
						|| Vector2.DistanceSquared(player.Center, npc.Center) > 2400f * 2400f)
						continue;
					int crossed = EvaluateRedOniMilestones(0f, true, naught);
					if (crossed > 0)
					{
						int gain = crossed * WeepBalance.Active.RedOniMilestoneDream;
						naught.AddSlashedDream(gain);
						TriggerMilestoneFeedback(player, npc, gain);
					}
				}
			}

			NPC deadAnchor = ResolveKnotAnchor(npc) ?? npc;
			int deadAnchorId = deadAnchor.whoAmI;
			var naughtPlayer = contributor?.Player is { active: true, dead: false } && contributor.DebuffSession == contributorSession
				? contributor : null;
			var marionetteSurvivors = new HashSet<int>();
			int cloneProjType = ModContent.ProjectileType<NaughtClone>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == cloneProjType && p.ModProjectile is NaughtClone clone)
				{
					if (clone.MarionetteTetherNPCs.Remove(deadAnchorId) || (npc.whoAmI != deadAnchorId && clone.MarionetteTetherNPCs.Remove(npc.whoAmI)))
					{
						if (clone.Owner != naughtPlayer?.Player)
							continue;
						foreach (int tetherId in clone.MarionetteTetherNPCs)
						{
							if (tetherId >= 0 && tetherId < Main.maxNPCs && tetherId != deadAnchorId && tetherId != npc.whoAmI && Main.npc[tetherId].active)
							{
								marionetteSurvivors.Add(tetherId);
							}
						}
					}
				}
			}

			if (CrimsonKnotStacks <= 0)
				return;

			bool hasBloodLotus = naughtPlayer != null && naughtPlayer.HasBloodLotus;
			int basekitTargetWhoAmI = -1;

			if (hasBloodLotus)
			{
				List<NPC> targets = FindTopHpEnemies(npc.Center, 2, 1800f, npc.whoAmI);
				foreach (var target in targets)
				{
					AddKnot(target, CrimsonKnotStacks, target.Center, naughtPlayer);
					SendTransfer(naughtPlayer, npc, target);
				}

				var profile = WeepBalance.Active;
				float dmgMult = profile.BloodLotusBaseMult + profile.BloodLotusKnotMult * CrimsonKnotStacks;
				int shockDmg = naughtPlayer.GetNaughtDamage(dmgMult);
				int projIdx = CasterProjectile.Spawn(
					naughtPlayer.Player.GetSource_FromThis(),
					npc.Center,
					Vector2.Zero,
					ModContent.ProjectileType<BloodLotusShockwave>(),
					shockDmg,
					5f,
					naughtPlayer.Player.whoAmI,
					ai0: CrimsonKnotStacks);

				if (projIdx >= 0 && projIdx < Main.maxProjectiles)
				{
					Main.projectile[projIdx].CritChance = naughtPlayer.GetNaughtCritChance();
				}
			}
			else
			{
				NPC target = NaughtPlayer.FindHighestHpEnemy(npc.Center, 1800f, ignoreMaxedKnots: true);
				if (target != null && target.whoAmI != npc.whoAmI)
				{
					basekitTargetWhoAmI = target.whoAmI;
					AddKnot(target, CrimsonKnotStacks, target.Center, naughtPlayer);
					SendTransfer(naughtPlayer, npc, target);
				}
			}

			if (naughtPlayer != null && naughtPlayer.HasShadowMarionette && marionetteSurvivors.Count > 0)
			{
				foreach (int survivorId in marionetteSurvivors)
				{
					if (survivorId == basekitTargetWhoAmI)
						continue;

					NPC survivor = Main.npc[survivorId];
					if (survivor.active)
					{
						AddKnot(survivor, CrimsonKnotStacks, survivor.Center, naughtPlayer);
						SendTransfer(naughtPlayer, npc, survivor);
					}
				}
			}

			ClearCrimsonKnot();
		}

		private static void SendTransfer(NaughtPlayer source, NPC origin, NPC target)
		{
			if (Main.netMode == NetmodeID.SinglePlayer)
			{
				CrimsonKnotTransferBeam.SpawnBeam(origin.GetSource_FromThis(), origin.Center, target.whoAmI);
				return;
			}

			if (source == null)
				foreach (Player player in Main.ActivePlayers)
				{
					source = player.GetModPlayer<NaughtPlayer>();
					break;
				}
			if (source != null)
				DomainNet.SendCue(source, 16, origin.Center, target: (ushort)target.whoAmI,
					targetGeneration: target.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration);
		}

		public static List<NPC> FindTopHpEnemies(Vector2 searchOrigin, int count, float maxDistance = 1800f, int excludeWhoAmI = -1)
		{
			List<NPC> list = new List<NPC>();
			if (count <= 0)
				return list;

			int excludeAnchorWhoAmI = excludeWhoAmI;
			if (excludeWhoAmI >= 0 && excludeWhoAmI < Main.maxNPCs)
			{
				NPC excluded = Main.npc[excludeWhoAmI];
				if (excluded.realLife >= 0 && excluded.realLife < Main.maxNPCs)
				{
					excludeAnchorWhoAmI = excluded.realLife;
				}
			}

			var candidates = new List<(NPC Anchor, bool IsMaxed, int Priority, int Life)>();

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC other = Main.npc[i];
				if (other.active && other.whoAmI != excludeWhoAmI && other.life > 0 && !other.friendly && !other.isLikeATownNPC && other.lifeMax > 5)
				{
					bool isDummy = other.type == NPCID.TargetDummy;
					bool isBoss = IsBossTarget(other);

					if (!other.CanBeChasedBy() && !isDummy && !isBoss)
						continue;

					if (Vector2.Distance(searchOrigin, other.Center) >= maxDistance)
						continue;

					NPC anchor = ResolveKnotAnchor(other);
					if (anchor == null || !anchor.active || anchor.life <= 0 || anchor.whoAmI == excludeAnchorWhoAmI)
						continue;

					bool isMaxed = anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData) && knotData.CrimsonKnotStacks >= MaxKnotStacks;
					int priority = isBoss ? 2 : (!isDummy ? 1 : 0);
					int life = Math.Max(other.life, anchor.life);
					candidates.Add((anchor, isMaxed, priority, life));
				}
			}

			candidates.Sort((a, b) =>
			{
				if (a.IsMaxed != b.IsMaxed) return a.IsMaxed.CompareTo(b.IsMaxed);
				if (a.Priority != b.Priority) return b.Priority.CompareTo(a.Priority);
				return b.Life.CompareTo(a.Life);
			});

			for (int i = 0; i < candidates.Count && list.Count < count; i++)
			{
				NPC anchor = candidates[i].Anchor;
				if (!list.Contains(anchor))
				{
					list.Add(anchor);
				}
			}

			return list;
		}
	}
}
