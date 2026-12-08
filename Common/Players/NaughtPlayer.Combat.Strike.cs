using System;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		/// <summary>
		/// Unified strike helper replacing raw SimpleStrikeNPC calls for Naught abilities and charms.
		/// Defaults to WeepCompatibility.TrueMelee, runs standard tModLoader hit-modifier hooks and standard crit rolls,
		/// and prevents double-scaling or damage-share recursion.
		/// </summary>
		public int StrikeNPC(
			NPC target,
			int damage,
			int hitDirection = 0,
			bool? crit = null,
			float knockBack = 0f,
			DamageClass damageType = null,
			bool damageVariation = false,
			bool applyHitModifiers = true,
			bool allowDamageShare = true,
			Projectile sourceProj = null,
			HitModifierCallback modifyHit = null,
			bool noPlayerInteraction = false,
			bool isUltimate = false,
			bool nativeProjectileHit = false)
		{
			if (target == null || !target.active || target.friendly || damage <= 0)
				return 0;

			if (target.dontTakeDamage && target.type != NPCID.TargetDummy)
				return 0;

			if (!WeepNet.Authority)
				return 0;

			damageType ??= sourceProj?.DamageType ?? WeepCompatibility.TrueMelee;

			using var debuffSource = AttributedNpcDebuffSystem.EnterSource(Player);
			bool prevActiveStrikeIsUlt = activeStrikeIsUltimate;
			bool prevInsideStrikeNPC = isInsideStrikeNPC;
			activeStrikeIsUltimate = isUltimate || IsUltimateProjectile(sourceProj);
			isInsideStrikeNPC = true;
			bool isTrueUltForShare = IsTrueUltimateStrike(sourceProj);

			int damageDone = 0;
			try
			{
				NPC.HitModifiers modifiers = target.GetIncomingStrikeModifiers(damageType, hitDirection);
				modifiers.ArmorPenetration += Player.GetTotalArmorPenetration(damageType);

				int critChance = ResolveStrikeModifiersAndCrit(target, damageType, crit, applyHitModifiers, sourceProj, ref modifiers);
				bool resolvedCrit = crit ?? (damageType.UseStandardCritCalcs && Main.rand.Next(100) < critChance);
				if (crit == true)
					modifiers.SetCrit();

				modifyHit?.Invoke(ref modifiers);

				NPC.HitInfo hit = modifiers.ToHitInfo(damage, resolvedCrit, knockBack, damageVariation, Player.luck);
				if (Main.netMode == NetmodeID.Server && !noPlayerInteraction)
					target.PlayerInteraction(Player.whoAmI);
				if (nativeProjectileHit)
					CasterProjectile.ApplyNativeContactEffects(sourceProj, Player, target);
				damageDone = target.StrikeNPC(hit, fromNet: false, noPlayerInteraction: noPlayerInteraction);
				if (Main.netMode == NetmodeID.Server)
				{
					if (damageDone > 0 && hit.Crit) CritFeedbackSystem.Send(this, target);
					NetMessage.SendStrikeNPC(target, in hit);
				}

				if (damageDone > 0)
					DispatchStrikeOnHit(target, damageType, applyHitModifiers, sourceProj, nativeProjectileHit, in hit, damageDone);
			}
			finally
			{
				activeStrikeIsUltimate = prevActiveStrikeIsUlt;
				isInsideStrikeNPC = prevInsideStrikeNPC;
			}

			if (!nativeProjectileHit && allowDamageShare && !isPropagatingMarionette && damageDone > 0 && HasShadowMarionette && WeepCompatibility.IsNaughtDamageClass(damageType))
				RunMarionetteDamageShare(target, damageDone, isTrueUltForShare);

			return damageDone;
		}

		private int ResolveStrikeModifiersAndCrit(
			NPC target,
			DamageClass damageType,
			bool? crit,
			bool applyHitModifiers,
			Projectile sourceProj,
			ref NPC.HitModifiers modifiers)
		{
			bool e1Applies = applyHitModifiers
				&& crit == null
				&& damageType.UseStandardCritCalcs
				&& HasEidolon1
				&& WeepCompatibility.IsTrueMeleeDamageClass(damageType)
				&& CrimsonKnotGlobalNPC.CountUniqueDebuffs(target) > 0;
			int e1Bonus = (int)MathF.Round(WeepBalance.Active.E1CritBonus);

			if (sourceProj != null)
			{
				modifiers.ArmorPenetration += sourceProj.ArmorPenetration;
				if (sourceProj.CritChance <= 0)
					sourceProj.CritChance = GetNaughtCritChance();

				if (e1Applies)
					sourceProj.CritChance += e1Bonus;

				try
				{
					if (applyHitModifiers)
					{
						ModifyProjectileStrike(sourceProj, target, ref modifiers);
					}
					else
					{
						suppressNaughtHitModifiers = true;
						try { ModifyProjectileStrike(sourceProj, target, ref modifiers); }
						finally { suppressNaughtHitModifiers = false; }
					}

					return sourceProj.CritChance;
				}
				finally
				{
					if (e1Applies)
						sourceProj.CritChance -= e1Bonus;
					CrimsonKnotGlobalNPC.ClearPendingWitheredDrPeel();
				}
			}

			try
			{
				if (applyHitModifiers)
				{
					PlayerLoader.ModifyHitNPCWithItem(Player, ResolveNaughtItem(), target, ref modifiers);
				}
				else
				{
					suppressNaughtHitModifiers = true;
					try { PlayerLoader.ModifyHitNPCWithItem(Player, ResolveNaughtItem(), target, ref modifiers); }
					finally { suppressNaughtHitModifiers = false; }
				}
			}
			finally
			{
				CrimsonKnotGlobalNPC.ClearPendingWitheredDrPeel();
			}

			return GetNaughtCritChance() + (e1Applies ? e1Bonus : 0);
		}

		private void DispatchStrikeOnHit(
			NPC target,
			DamageClass damageType,
			bool applyHitModifiers,
			Projectile sourceProj,
			bool nativeProjectileHit,
			in NPC.HitInfo hit,
			int damageDone)
		{
			MarkE2CombatActivity(target, damageDone);

			if (!nativeProjectileHit && applyHitModifiers && WeepCompatibility.IsNaughtDamageClass(damageType))
				TryApplyTideHitDebuffs(target);
			if (!nativeProjectileHit && WeepCompatibility.IsNaughtDamageClass(damageType))
				RecordDomainEchoDamage(target, damageDone);

			bool previousDispatch = CritFeedbackSystem.DispatchingWeepHit;
			CritFeedbackSystem.DispatchingWeepHit = Main.dedServ;
			try
			{
				if (nativeProjectileHit)
				{
					ProjectileLoader.OnHitNPC(sourceProj, target, hit, damageDone);
					NPCLoader.OnHitByProjectile(target, sourceProj, hit, damageDone);
					PlayerLoader.OnHitNPCWithProj(Player, sourceProj, target, in hit, damageDone);
				}
				else
				{
					PlayerLoader.OnHitNPC(Player, target, in hit, damageDone);
				}
			}
			finally
			{
				CritFeedbackSystem.DispatchingWeepHit = previousDispatch;
			}
		}

		private void ModifyProjectileStrike(Projectile projectile, NPC target, ref NPC.HitModifiers modifiers)
		{
			if (Main.netMode != NetmodeID.Server || !CasterProjectile.IsWeep(projectile.ModProjectile))
			{
				CombinedHooks.ModifyHitNPCWithProj(projectile, target, ref modifiers);
				return;
			}

			ProjectileLoader.ModifyHitNPC(projectile, target, ref modifiers);
			NPCLoader.ModifyHitByProjectile(target, projectile, ref modifiers);
			PlayerLoader.ModifyHitNPCWithProj(Player, projectile, target, ref modifiers);
		}

		public void RunMarionetteDamageShare(NPC sourceNpc, int damageDone, bool isTrueUltimateStrike = false)
		{
			if (isPropagatingMarionette || damageDone <= 0 || !HasShadowMarionette || sourceNpc == null || !sourceNpc.active)
				return;

			isPropagatingMarionette = true;
			try
			{
				CrimsonKnotGlobalNPC.PropagateMarionetteDamage(this, sourceNpc, damageDone, isTrueUltimateStrike);
			}
			finally
			{
				isPropagatingMarionette = false;
			}
		}
	}
}
