using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		public void TryApplyTideHitDebuffs(NPC target)
		{
			if (!WeepNet.Authority)
				return;
			TryApplyAbyssGripDebuff(target);
			TryApplyWitheredRiverDebuff(target);
		}

		public void TryApplyAbyssGripDebuff(NPC target)
		{
			if (!WeepNet.Authority || !HasAbyssGrip || !CrimsonKnotGlobalNPC.IsDebuffTarget(target))
				return;

			NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(target) ?? target;
			AttributedNpcDebuffSystem.Apply(Player, anchor, ModContent.BuffType<AbyssGripDebuff>(), AbyssGripDebuffDuration);
		}

		public void TryApplyWitheredRiverDebuff(NPC target)
		{
			if (!WeepNet.Authority || !HasWitheredRiver || !CrimsonKnotGlobalNPC.IsDebuffTarget(target))
				return;

			NPC anchor = CrimsonKnotGlobalNPC.ResolveKnotAnchor(target) ?? target;
			if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
				return;

			int debuffType = ModContent.BuffType<WitheredRiverDebuff>();
			int nativeBefore = AttributedNpcDebuffSystem.ReadRemaining(anchor, debuffType);
			int before = Math.Max(nativeBefore, anchorData.WitheredRiverFallbackTimer);
			int after = AttributedNpcDebuffSystem.Apply(Player, anchor, debuffType, WitheredRiverDebuffDuration);

			if (Main.netMode != NetmodeID.MultiplayerClient)
			{
				if (after > 0)
				{
					// The native slot takes over when it can represent the full remaining duration.
					if (after >= anchorData.WitheredRiverFallbackTimer)
						anchorData.WitheredRiverFallbackTimer = 0;
					else
						after = anchorData.WitheredRiverFallbackTimer;
				}
				else
				{
					int duration = WitheredRiverDebuffDuration;
					if (before == 0 && CrimsonKnotGlobalNPC.IsBossTarget(anchor))
						duration = (int)MathF.Round(duration * WeepBalance.Active.WitheredRiverBossDurationMult);

					after = Math.Max(before, duration);
					anchorData.WitheredRiverFallbackTimer = after;
					AttributedNpcDebuffSystem.NotifyEffectiveApplication(Player, anchor, debuffType, before, after);
				}
			}

			if (after > before && !Main.dedServ)
			{
				anchorData.WitheredRiverApplyFlash = 1f;
				SpawnWitheredRiverApplyBurst(target, before == 0);
			}
		}

		private static void SpawnWitheredRiverApplyBurst(NPC target, bool isFirstApply)
		{
			int sparkCount = isFirstApply ? 9 : 5;
			for (int i = 0; i < sparkCount; i++)
			{
				Vector2 vel = Main.rand.NextVector2Circular(4.2f, 4.2f) + new Vector2(0f, 0.8f);
				Color col = i % 3 == 0 ? new Color(215, 195, 200) : new Color(215, 32, 60);
				WeepParticles.Spawn<VoidSparkPRT>(target.Center, vel, col, isFirstApply ? 0.85f : 0.70f);
			}

			int petalCount = isFirstApply ? 3 : 1;
			for (int p = 0; p < petalCount; p++)
			{
				Vector2 pVel = Main.rand.NextVector2Circular(2.6f, 2.2f) + Vector2.UnitY * 0.9f;
				WeepParticles.Spawn<CrimsonPetalPRT>(target.Center, pVel, new Color(185, 32, 54, 215), 0.78f);
			}
		}

		public bool IsTrueUltimateStrike(Projectile sourceProj)
		{
			if (sourceProj != null)
			{
				int type = sourceProj.type;
				if (type == ModContent.ProjectileType<SlashedDreamUltimate>()
					|| type == ModContent.ProjectileType<ThunderCoreBolt>()
					|| type == ModContent.ProjectileType<BloodBlossomNeedle>()
					|| type == ModContent.ProjectileType<VoidFissure>())
				{
					return true;
				}

				if (IsE6InheritedUltimateStrike(sourceProj))
					return false;

				if (activeStrikeIsUltimate && type == ModContent.ProjectileType<NaughtClone>())
					return true;

				return false;
			}

			return activeStrikeIsUltimate;
		}

		public bool IsE6InheritedUltimateStrike(Projectile sourceProj)
		{
			if (!HasEidolon6 || sourceProj == null)
				return false;

			int type = sourceProj.type;
			return type == ModContent.ProjectileType<NaughtHeldSwing>()
				|| type == ModContent.ProjectileType<NaughtSlashVisual>()
				|| type == ModContent.ProjectileType<NaughtCycleSlash>()
				|| type == ModContent.ProjectileType<NaughtExWave>();
		}

		public float GetKarmaSeverEffectiveness(Projectile sourceProj)
		{
			if (IsTrueUltimateStrike(sourceProj))
				return 1.0f;

			if (IsE6InheritedUltimateStrike(sourceProj))
				return WeepBalance.Active.KarmaSeverE6Scale;

			return 0f;
		}

		public bool IsUltimateProjectile(Projectile proj) =>
			IsTrueUltimateStrike(proj) || IsE6InheritedUltimateStrike(proj);

		public bool IsCurrentStrikeUltimate(Projectile proj = null) =>
			IsTrueUltimateStrike(proj) || IsE6InheritedUltimateStrike(proj);

		/// <summary>
		/// Central hit-time modifier choke point for Naught attacks (StillWater, E1, E4, and KarmaSever DR bypass / def pen).
		/// Invoked once by standard item/projectile ModifyHit hooks and once by StrikeNPC.
		/// </summary>
		public void ApplyNaughtHitModifiers(
			NPC target,
			ref NPC.HitModifiers modifiers,
			DamageClass damageType,
			Projectile sourceProj = null,
			int baseCritChanceForNative = 0)
		{
			if (suppressNaughtHitModifiers || target == null || !target.active || !WeepCompatibility.IsNaughtDamageClass(damageType))
			{
				CrimsonKnotGlobalNPC.ClearPendingWitheredDrPeel();
				return;
			}

			float pendingWitheredPeel = CrimsonKnotGlobalNPC.ConsumePendingWitheredDrPeel(target.whoAmI);
			float bridgePeel = ConsumeBladeIncomingPeel(target);
			float priorPeel = bridgePeel >= 0f ? bridgePeel : pendingWitheredPeel;
			NaughtBalanceProfile profile = WeepBalance.Active;

			if (IsStillWaterActive)
			{
				modifiers.CritDamage += profile.StillWaterCritDamage;
			}

			bool isTrueUlt = IsTrueUltimateStrike(sourceProj);
			bool isE6InheritedUlt = IsE6InheritedUltimateStrike(sourceProj);
			bool isAnyUlt = isTrueUlt || isE6InheritedUlt;
			var bladeBonuses = GetBladeDomainBonuses();
			if (isInsideStrikeNPC) modifiers.SourceDamage += bladeBonuses.additive;

			if (Main.netMode != NetmodeID.SinglePlayer && isTrueUlt)
			{
				float liveUltMult = profile.MultiplayerLiveUltMult + bladeBonuses.ultimate * profile.MultiplayerBladeUltWeight;
				modifiers.FinalDamage *= liveUltMult;
			}
			else if (isTrueUlt)
			{
				modifiers.FinalDamage *= 1f + bladeBonuses.ultimate;
			}
			else if (isE6InheritedUlt)
			{
				modifiers.FinalDamage *= 1f + bladeBonuses.ultimate * profile.BladeE6UltScale;
			}

			// E4 (Shrine in Flame): +8% Ultimate damage inside Nihility Domain (full 1.08x on both true Ult & E6-inherited strikes)
			if (HasEidolon4 && isAnyUlt && (Main.netMode == NetmodeID.SinglePlayer ? NihilityDomainSystem.IsPositionInsideDomain(target.Center) : DomainNet.Contains(Player.whoAmI, target.Center)))
			{
				modifiers.FinalDamage *= 1.08f;
			}

			// Karma Sever: Scaling defense penetration on all true Ultimate strikes + ChrysosLib proportional Boss DR bypass
			if (HasKarmaSever)
			{
				if (isTrueUlt)
				{
					modifiers.ScalingArmorPenetration += profile.KarmaSeverUltDefPen;
				}

				float karmaEffectiveness = GetKarmaSeverEffectiveness(sourceProj);
				if (karmaEffectiveness > 0f && CrimsonKnotGlobalNPC.IsBossTarget(target))
				{
					float karmaBypass = profile.KarmaSeverBossDrPeel * karmaEffectiveness;
					WeepCompatibility.ApplyProportionalDrBypass(Player, target, ref modifiers, karmaBypass, priorPeel);
				}
			}

			// E1 (Silenced Sky): True Melee Crit Chance against debuffed targets for native colliding hits
			if (!isInsideStrikeNPC
				&& HasEidolon1
				&& WeepCompatibility.IsTrueMeleeDamageClass(damageType)
				&& CrimsonKnotGlobalNPC.CountUniqueDebuffs(target) > 0
				&& damageType.UseStandardCritCalcs
				&& baseCritChanceForNative < 100)
			{
				float baseCritProb = Math.Clamp(baseCritChanceForNative / 100f, 0f, 0.99f);
				float extraRollChance = Math.Min(1f, (profile.E1CritBonus / 100f) / (1f - baseCritProb));
				if (Main.rand.NextFloat() < extraRollChance)
				{
					modifiers.SetCrit();
				}
			}
		}
	}
}
