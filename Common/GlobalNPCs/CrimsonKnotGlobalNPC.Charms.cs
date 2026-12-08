using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		public static float GetCrucibleDotMultiplier(int overlapCount)
		{
			if (overlapCount <= 0)
				return 1f;

			var amps = WeepBalance.Active.CrucibleDotAmps;
			int idx = Math.Clamp(overlapCount, 1, amps.Length) - 1;
			return amps[idx];
		}

		public static void RefreshCrucibleOverlapsIfNeeded()
		{
			if (!WeepNet.Authority || lastCrucibleOverlapFrame == Main.GameUpdateCount)
				return;

			lastCrucibleOverlapFrame = Main.GameUpdateCount;
			crucibleActiveClones.Clear();

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (n.active && n.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var kd))
				{
					kd.CrucibleOverlapCount = 0;
				}
			}

			int cloneProjType = ModContent.ProjectileType<NaughtClone>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (!p.active || p.type != cloneProjType || p.ModProjectile is not NaughtClone clone)
					continue;

				Player owner = clone.Owner;
				if (owner == null || !owner.active || owner.dead)
					continue;

				var ownerNaught = owner.GetModPlayer<NaughtPlayer>();
				if (ownerNaught == null || !ownerNaught.HasShadowCrucible)
					continue;

				clone.CrucibleActiveOverlapMax = 0;
				clone.CrucibleHasBurningTarget = false;
				crucibleActiveClones.Add(clone);
			}

			if (crucibleActiveClones.Count == 0)
				return;

			float radiusSq = NaughtClone.CrucibleRadius * NaughtClone.CrucibleRadius;
			int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();

			for (int c = 0; c < crucibleActiveClones.Count; c++)
			{
				NaughtClone clone = crucibleActiveClones[c];
				Vector2 clonePos = clone.Projectile.Center;
				int ownerWhoAmI = clone.Owner.whoAmI;
				int desiredBuffTicks = Math.Max(15, clone.Projectile.timeLeft + 15);
				crucibleTouchedAnchors.Clear();

				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC npc = Main.npc[i];
					if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
						continue;

					if (npc.dontTakeDamage && npc.type != NPCID.TargetDummy)
						continue;

					Vector2 closestPt = npc.Hitbox.ClosestPointInRect(clonePos);
					if (Vector2.DistanceSquared(clonePos, closestPt) >= radiusSq)
						continue;

					NPC anchor = ResolveKnotAnchor(npc);
					if (anchor == null || !anchor.active)
						continue;

					if (anchor.dontTakeDamage && anchor.type != NPCID.TargetDummy)
						continue;

					if (!crucibleTouchedAnchors.Add(anchor.whoAmI))
						continue;

					if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
						continue;

					if (anchorData.CrucibleOverlapCount == 0 || ownerWhoAmI < anchorData.CrucibleOwnerWhoAmI)
						anchorData.CrucibleOwnerWhoAmI = ownerWhoAmI;
					anchorData.CrucibleOverlapCount = Math.Min(NaughtClone.MaxCrucibleClones, anchorData.CrucibleOverlapCount + 1);
					anchorData.CrucibleExposedThisCycle = true;

					if (Main.netMode != NetmodeID.MultiplayerClient
						&& AttributedNpcDebuffSystem.ReadRemaining(anchor, crucibleDebuffType) < clone.Projectile.timeLeft + 2)
					{
						AttributedNpcDebuffSystem.Apply(clone.Owner, anchor, crucibleDebuffType, desiredBuffTicks);
					}
				}
			}
		}

		private void SyncCrucibleState(NPC npc)
		{
			NPC anchor = ResolveKnotAnchor(npc);
			if (anchor == null || anchor.whoAmI != npc.whoAmI)
				return;

			int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
			bool hasDebuff = npc.HasBuff(crucibleDebuffType);

			NaughtPlayer naughtPlayer = (uint)CrucibleOwnerWhoAmI < Main.maxPlayers
				&& Main.player[CrucibleOwnerWhoAmI] is { active: true } owner
				? owner.GetModPlayer<NaughtPlayer>() : null;
			if (Main.netMode != NetmodeID.MultiplayerClient && naughtPlayer != null && !naughtPlayer.HasShadowCrucible)
			{
				ClearCrucibleOnAnchorAndSegments(npc, crucibleDebuffType);
				return;
			}

			if (!hasDebuff && CrucibleOverlapCount == 0)
			{
				CrucibleAccumulatedDot = 0f;
				CrucibleExposedThisCycle = false;
				CrucibleDisplayedChargeRatio = 0f;
				CrucibleOwnerWhoAmI = -1;
				return;
			}

			if (hasDebuff && naughtPlayer != null && naughtPlayer.HasShadowCrucible)
			{
				var profile = WeepBalance.Active;
				int maxCap = Math.Max(1, naughtPlayer.GetNaughtDamage(profile.CrucibleWeaponCapMult));
				int otherDebuffs = naughtPlayer.CountUniqueDebuffsAcrossTarget(npc, crucibleDebuffType);
				int floorBurst = Math.Min(otherDebuffs, 4) * naughtPlayer.GetNaughtDamage(profile.CrucibleFloorPerDebuff);
				float projected = Math.Max(CrucibleAccumulatedDot * profile.CruciblePopRatio, floorBurst);
				CrucibleDisplayedChargeRatio = MathHelper.Clamp(projected / maxCap, 0f, 1f);
			}
		}

		public static void ClearCrucibleOnAnchorAndSegments(NPC anchor, int crucibleDebuffType)
		{
			if (anchor == null)
				return;

			if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
			{
				anchorData.CrucibleAccumulatedDot = 0f;
				anchorData.CrucibleOverlapCount = 0;
				anchorData.CrucibleExposedThisCycle = false;
				anchorData.CrucibleDisplayedChargeRatio = 0f;
				anchorData.CrucibleOwnerWhoAmI = -1;
			}

			int anchorIdx = anchor.FindBuffIndex(crucibleDebuffType);
			if (anchorIdx >= 0)
			{
				anchor.DelBuff(anchorIdx);
			}

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC seg = Main.npc[i];
				if (seg.active && seg.realLife == anchor.whoAmI)
				{
					int segIdx = seg.FindBuffIndex(crucibleDebuffType);
					if (segIdx >= 0)
					{
						seg.DelBuff(segIdx);
					}
				}
			}
		}

		public static void DetonateShadowCrucibles(NaughtPlayer naughtPlayer)
		{
			if (naughtPlayer == null || !naughtPlayer.HasShadowCrucible)
				return;

			int ownerWhoAmI = naughtPlayer.Player.whoAmI;
			if (!WeepNet.Authority)
				return;

			var profile = WeepBalance.Active;
			int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();
			int maxCap = Math.Max(1, naughtPlayer.GetNaughtDamage(profile.CrucibleWeaponCapMult));
			int floorPerDebuff = naughtPlayer.GetNaughtDamage(profile.CrucibleFloorPerDebuff);
			bool playedAudio = false;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!npc.active || npc.friendly || npc.isLikeATownNPC || npc.lifeMax <= 5)
					continue;

				NPC anchor = ResolveKnotAnchor(npc);
				if (anchor == null || anchor.whoAmI != npc.whoAmI)
					continue;

				if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
					continue;

				bool hasDebuff = anchor.HasBuff(crucibleDebuffType);
				if (!hasDebuff && anchorData.CrucibleAccumulatedDot <= 0f && !anchorData.CrucibleExposedThisCycle)
					continue;

				if (anchorData.CrucibleOwnerWhoAmI >= 0 && anchorData.CrucibleOwnerWhoAmI != ownerWhoAmI)
					continue;

				float accumulatedDot = anchorData.CrucibleAccumulatedDot;
				bool wasExposed = hasDebuff || anchorData.CrucibleExposedThisCycle;

				int otherDebuffs = naughtPlayer.CountUniqueDebuffsAcrossTarget(anchor, crucibleDebuffType);
				ClearCrucibleOnAnchorAndSegments(anchor, crucibleDebuffType);

				if (!wasExposed && accumulatedDot <= 0f)
					continue;

				int dotBurst = (int)MathF.Round(accumulatedDot * profile.CruciblePopRatio);
				int floorBurst = Math.Min(otherDebuffs, 4) * floorPerDebuff;
				int rawBurst = Math.Max(dotBurst, floorBurst);
				if (rawBurst <= 0)
					continue;

				int finalBurst = Math.Min(rawBurst, maxCap);
				if (IsBossTarget(anchor) && anchor.type != NPCID.TargetDummy)
				{
					int bossHpCap = Math.Max(1, (int)(anchor.lifeMax * profile.CrucibleBossHpCapRatio));
					finalBurst = Math.Min(finalBurst, bossHpCap);
				}

				NPC hitTarget = FindBestDamageableSegment(anchor, Main.screenPosition);
				if (hitTarget == null)
					continue;

				int dealt = naughtPlayer.StrikeNPC(
					hitTarget,
					finalBurst,
					hitDirection: 0,
					crit: false,
					knockBack: 0f,
					damageType: WeepCompatibility.TrueMelee,
					damageVariation: false,
					applyHitModifiers: false,
					allowDamageShare: false,
					modifyHit: static (ref NPC.HitModifiers modifiers) =>
					{
						modifiers.DefenseEffectiveness *= 0f;
					});

				if (dealt > 0 && !Main.dedServ)
				{
					float intensity = MathHelper.Clamp(finalBurst / (float)maxCap, 0.25f, 1f);
					Vector2 fxPos = hitTarget.Center;

					Color explosionTint = Color.Lerp(new Color(195, 55, 255), new Color(255, 45, 95), intensity);
					WeepParticles.Spawn<DimensionalExplosionPRT>(fxPos, Vector2.Zero, Color.White, 0.85f + 0.45f * intensity)
						?.Configure(22, explosionTint);

					int sparkCount = 8 + (int)MathF.Round(8f * intensity);
					for (int s = 0; s < sparkCount; s++)
					{
						float ang = MathHelper.TwoPi * s / sparkCount + Main.rand.NextFloat(-0.2f, 0.2f);
						Vector2 vel = ang.ToRotationVector2() * Main.rand.NextFloat(3.5f, 7.5f);
						Color col = s % 2 == 0 ? new Color(205, 60, 255) : new Color(255, 45, 90);
						WeepParticles.Spawn<VoidSparkPRT>(fxPos, vel, col, 0.85f + 0.25f * intensity);
					}

					int petalCount = 3 + (int)MathF.Round(3f * intensity);
					for (int p = 0; p < petalCount; p++)
					{
						Vector2 pVel = Main.rand.NextVector2Circular(4.2f, 4.2f) - Vector2.UnitY * 1.2f;
						WeepParticles.Spawn<CrimsonPetalPRT>(fxPos, pVel, new Color(245, 30, 55, 225), 0.85f);
					}

					if (!playedAudio)
					{
						playedAudio = true;
						SoundEngine.PlaySound(SoundID.Item74 with { Pitch = 0.22f, Volume = 0.72f }, fxPos);
					}
				}
			}
		}

		public override void UpdateLifeRegen(NPC npc, ref int damage)
		{
			if (!WeepNet.Authority)
				return;
			if (NihilityTimeStopSystem.IsFrozen || npc == null || !npc.active || npc.friendly || npc.isLikeATownNPC)
				return;

			bool isDummy = npc.type == NPCID.TargetDummy;
			if (npc.dontTakeDamage && !isDummy)
				return;

			RefreshCrucibleOverlapsIfNeeded();

			NPC targetAnchor = ResolveKnotAnchor(npc);
			if (targetAnchor != null && targetAnchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData)
				&& anchorData.CrucibleOverlapCount > 0 && npc.lifeRegen < 0)
			{
				float dotMult = GetCrucibleDotMultiplier(anchorData.CrucibleOverlapCount);
				int baseNegRegen = -npc.lifeRegen;
				int amplifiedNegRegen = Math.Max(baseNegRegen, (int)MathF.Round(baseNegRegen * dotMult));
				npc.lifeRegen = -amplifiedNegRegen;

				if (damage > 0)
				{
					damage = Math.Max(1, (int)MathF.Round(damage * dotMult));
				}

				anchorData.CrucibleAccumulatedDot += amplifiedNegRegen / 120f;
			}
		}
	}
}
