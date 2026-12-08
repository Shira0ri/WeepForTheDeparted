using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		public override void ModifyHitByProjectile(NPC npc, Projectile projectile, ref NPC.HitModifiers modifiers)
		{
			ClearPendingWitheredDrPeel();
		}

		public override void ModifyHitByItem(NPC npc, Player player, Item item, ref NPC.HitModifiers modifiers)
		{
			ClearPendingWitheredDrPeel();
		}

		public override void OnHitByProjectile(NPC npc, Projectile projectile, NPC.HitInfo hit, int damageDone)
		{
			if (damageDone <= 0 || projectile == null || !WeepCompatibility.IsNaughtDamageClass(projectile.DamageType))
				return;

			if (!WeepNet.Authority)
				return;

			Player owner = CasterProjectile.GetCaster(projectile);
			var naughtPlayer = (owner != null && owner.active) ? owner.GetModPlayer<NaughtPlayer>() : null;
			if (naughtPlayer != null && naughtPlayer.HasShadowMarionette && !naughtPlayer.IsPropagatingMarionette)
			{
				naughtPlayer.RunMarionetteDamageShare(npc, damageDone, naughtPlayer.IsTrueUltimateStrike(projectile));
			}
		}

		public override void OnHitByItem(NPC npc, Player player, Item item, NPC.HitInfo hit, int damageDone)
		{
			if (!WeepNet.Authority || damageDone <= 0 || item == null || !WeepCompatibility.IsNaughtDamageClass(item.DamageType))
				return;

			var naughtPlayer = (player != null && player.active) ? player.GetModPlayer<NaughtPlayer>() : null;
			if (naughtPlayer != null && naughtPlayer.HasShadowMarionette && !naughtPlayer.IsPropagatingMarionette)
			{
				naughtPlayer.RunMarionetteDamageShare(npc, damageDone, isTrueUltimateStrike: false);
			}
		}

		public static void PropagateMarionetteDamage(NaughtPlayer naughtPlayer, NPC sourceNpc, int damageDone, bool isTrueUltimateStrike = false)
		{
			if (naughtPlayer == null || !naughtPlayer.HasShadowMarionette || sourceNpc == null || !sourceNpc.active || damageDone <= 0)
				return;

			NPC sourceAnchor = ResolveKnotAnchor(sourceNpc) ?? sourceNpc;
			int sourceAnchorId = sourceAnchor.whoAmI;
			int ownerWhoAmI = naughtPlayer.Player.whoAmI;
			int cloneProjType = ModContent.ProjectileType<NaughtClone>();

			marionetteShareCounts.Clear();

			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || CasterProjectile.Slot(p) != ownerWhoAmI || p.type != cloneProjType || p.ModProjectile is not NaughtClone clone)
					continue;

				if (!clone.MarionetteTetherNPCs.Contains(sourceAnchorId))
					continue;

				for (int t = 0; t < clone.MarionetteTetherNPCs.Count; t++)
				{
					int targetId = clone.MarionetteTetherNPCs[t];
					if (targetId == sourceAnchorId || targetId < 0 || targetId >= Main.maxNPCs)
						continue;

					NPC target = Main.npc[targetId];
					if (!target.active || target.friendly || target.isLikeATownNPC)
						continue;

					if (target.dontTakeDamage && target.type != NPCID.TargetDummy)
						continue;

					marionetteShareCounts.TryGetValue(targetId, out int count);
					marionetteShareCounts[targetId] = count + 1;
				}
			}

			var profile = WeepBalance.Active;
			foreach (var kvp in marionetteShareCounts)
			{
				NPC target = Main.npc[kvp.Key];
				if (!target.active)
					continue;

				int effectiveClones = Math.Min(kvp.Value, NaughtClone.MaxMarionetteClones);
				float shareRatio = Math.Min(profile.MarionetteShareCap, profile.MarionetteSharePerClone * effectiveClones);
				if (isTrueUltimateStrike)
				{
					shareRatio *= profile.MarionetteUltShareScale;
				}

				int sharedDmg = (int)MathF.Round(damageDone * shareRatio);
				if (sharedDmg <= 0)
					continue;

				naughtPlayer.StrikeNPC(
					target,
					sharedDmg,
					hitDirection: 0,
					crit: false,
					knockBack: 0f,
					damageType: WeepCompatibility.TrueMelee,
					damageVariation: false,
					applyHitModifiers: false,
					allowDamageShare: false);

				if (!IsBossTarget(target) && target.type != NPCID.TargetDummy && target.knockBackResist > 0f)
				{
					target.velocity.X *= 0.65f;
				}

				if (!Main.dedServ)
				{
					for (int s = 0; s < 3; s++)
					{
						Vector2 vel = Main.rand.NextVector2Circular(3.2f, 3.2f);
						WeepParticles.Spawn<VoidSparkPRT>(target.Center, vel, new Color(245, 30, 65), 0.72f);
					}
				}
			}
		}

		public int EvaluateRedOniMilestones(float currentRatio, bool canAward, NaughtPlayer player)
		{
			if (currentRatio > HighestObservedHpRatio)
			{
				HighestObservedHpRatio = currentRatio;
			}

			player.EnsureSession();
			redOniBySession.TryGetValue(player.NetworkSession, out byte mask);
			int newlyCrossed = 0;
			for (int i = 0; i < RedOniThresholds.Length; i++)
			{
				byte bit = (byte)(1 << i);
				float threshold = RedOniThresholds[i];
				if ((mask & bit) == 0 && HighestObservedHpRatio > threshold && currentRatio <= threshold)
				{
					mask |= bit;
					if (canAward)
					{
						newlyCrossed++;
					}
				}
			}

			redOniBySession[player.NetworkSession] = mask;
			return newlyCrossed;
		}

		public static void TriggerMilestoneFeedback(Player player, NPC bossAnchor, int dreamGain)
		{
			if (player == null || !player.active)
				return;
			if (Main.netMode == NetmodeID.Server)
			{
				DomainNet.SendCue(player.GetModPlayer<NaughtPlayer>(), 18, bossAnchor.Center, value: dreamGain,
					target: (ushort)bossAnchor.whoAmI, targetGeneration: bossAnchor.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration);
				return;
			}

			SoundEngine.PlaySound(SoundID.Item4 with { Pitch = 0.45f, Volume = 0.85f }, player.MountedCenter);
			SoundEngine.PlaySound(WeepSound.KatanaHitB with { Pitch = 0.25f, Volume = 0.65f }, player.MountedCenter);

			WeepParticles.Spawn<CrimsonBloomPRT>(player.MountedCenter, Vector2.Zero, Color.White, 0.55f)
				?.Configure(26, new Color(255, 70, 95));
			for (int i = 0; i < 10; i++)
			{
				Vector2 vel = Main.rand.NextVector2Circular(4.5f, 4.5f);
				Color col = i % 2 == 0 ? new Color(255, 195, 70) : new Color(255, 45, 80);
				WeepParticles.Spawn<VoidSparkPRT>(player.MountedCenter, vel, col, 0.9f);
			}

			CombatText.NewText(player.Hitbox, new Color(255, 195, 75), $"+{dreamGain} Slashed Dream", dramatic: true);

			if (bossAnchor != null && bossAnchor.active)
			{
				NPC visualTarget = FindBestVisibleSegment(bossAnchor, Main.screenPosition) ?? bossAnchor;
				Vector2 bossPos = visualTarget.Center;

				WeepParticles.Spawn<DimensionalExplosionPRT>(bossPos, Vector2.Zero, Color.White, 1.1f)
					?.Configure(22, new Color(255, 65, 95));
				WeepParticles.Spawn<CrimsonBloomPRT>(bossPos, Vector2.Zero, Color.White, 0.85f)
					?.Configure(28, new Color(255, 45, 75));

				for (int i = 0; i < 8; i++)
				{
					Vector2 pVel = Main.rand.NextVector2Circular(5f, 5f);
					WeepParticles.Spawn<CrimsonPetalPRT>(bossPos, pVel, new Color(245, 30, 55, 230), 0.9f);
				}
			}
		}
	}
}
