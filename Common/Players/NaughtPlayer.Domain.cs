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
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer : ModPlayer
	{
		private readonly Dictionary<int, (uint Generation, long Damage)> domainEchoDamage = new();

		internal bool IsFullDomainActive => Main.netMode == NetmodeID.SinglePlayer
			? NihilityDomainSystem.IsFullDomainActive
			: DomainNet.IsFullActive(Player.whoAmI);

		internal bool IsTargetInFullDomain(Vector2 worldPos) => Main.netMode == NetmodeID.SinglePlayer
			? NihilityDomainSystem.IsPositionInsideFullDomain(worldPos)
			: DomainNet.ContainsFull(Player.whoAmI, worldPos);

		internal bool IsTargetInAnyDomainForE4(Vector2 worldPos) => Main.netMode == NetmodeID.SinglePlayer
			? NihilityDomainSystem.IsPositionInsideDomain(worldPos)
			: DomainNet.Contains(Player.whoAmI, worldPos);

		public void ToggleDomain()
		{
			if (!WeepNet.Authority || !Player.active || Player.dead || Player.ghost)
				return;

			if (!IsNaughtActive)
				return;

			if (Main.netMode == NetmodeID.Server)
			{
				if (!IsInUltimate || ChrysosDebug.BypassActiveLocks)
					DomainNet.Toggle(this);
				return;
			}

			if (NihilityDomainSystem.IsDomainActive && !NihilityDomainSystem.IsPartialDomain && !NihilityDomainSystem.DomainClosingActive)
			{
				if (IsInUltimate && !ChrysosDebug.BypassActiveLocks)
					return;

				NihilityDomainSystem.StartDomainClosing(Player.Center);
			}
			else
			{
				if (NihilityDomainSystem.IsDomainActive && !ChrysosDebug.BypassActiveLocks)
					return;

				if (DomainCooldown > 0 && !ChrysosDebug.NoAbilityCooldowns)
					return;

				DomainHoldTimer = WeepBalance.Active.DomainHoldDurationTicks;
				NihilityDomainSystem.ActivateDomain(Player.Center);
				SoundEngine.PlaySound(SoundID.Item29 with { Pitch = -0.3f, Volume = 0.95f }, Player.Center);
				SoundEngine.PlaySound(SoundID.Item4 with { Pitch = -0.2f, Volume = 0.9f }, Player.Center);
			}
		}

		internal void RecordDomainEchoDamage(NPC target, int damageDone)
		{
			if (!WeepNet.Authority || damageDone <= 0 || TrueDamageHelper.IsDealingTrueDamage || isPropagatingMarionette)
				return;

			if (!IsFullDomainActive || target == null || !target.active || target.friendly || target.isLikeATownNPC)
				return;

			if (!IsTargetInFullDomain(target.Center))
				return;

			uint gen = target.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var data) ? data.SpawnGeneration : 0;
			if (domainEchoDamage.TryGetValue(target.whoAmI, out var existing) && existing.Generation == gen)
				domainEchoDamage[target.whoAmI] = (gen, existing.Damage + damageDone);
			else
				domainEchoDamage[target.whoAmI] = (gen, damageDone);
		}

		internal void DetonateDomainEchoAndStartCooldown()
		{
			if (!WeepNet.Authority)
				return;

			bool echoedAny = false;
			float echoRatio = WeepBalance.Active.DomainEchoRatio;
			if (domainEchoDamage.Count > 0 && echoRatio > 0f)
			{
				foreach (var (npcWhoAmI, entry) in domainEchoDamage)
				{
					if ((uint)npcWhoAmI >= Main.maxNPCs)
						continue;

					NPC npc = Main.npc[npcWhoAmI];
					if (!npc.active || npc.life <= 0 || npc.friendly || npc.isLikeATownNPC)
						continue;

					if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var data) && data.SpawnGeneration != entry.Generation)
						continue;

					int echoDmg = (int)MathF.Round(entry.Damage * echoRatio);
					if (echoDmg > 0)
					{
						TrueDamageHelper.DealTrueDamage(Player, npc, echoDmg);
						echoedAny = true;
					}
				}
			}

			domainEchoDamage.Clear();
			DomainCooldown = ChrysosDebug.AbilityCooldown(WeepBalance.Active.DomainCooldownTicks);
			DomainHoldTimer = 0;

			if (echoedAny)
			{
				if (Main.netMode == NetmodeID.Server)
					DomainNet.SendCue(this, 3, Player.Center);
				else if (!Main.dedServ)
					SoundEngine.PlaySound(SoundID.Item71 with { Pitch = -0.35f, Volume = 0.75f }, Player.Center);
			}
		}

		private void UpdateDomainAuraDebuff()
		{
			if (!WeepNet.Authority || !IsFullDomainActive || !Player.active || Player.dead || Player.ghost)
				return;

			if (Main.GameUpdateCount % 10 != 0)
				return;

			int debuffType = ModContent.BuffType<NihilityDomainDebuff>();
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (!CrimsonKnotGlobalNPC.IsDebuffTarget(npc) || !IsTargetInFullDomain(npc.Center))
					continue;

				bool hadBuff = npc.HasBuff(debuffType);
				npc.AddBuff(debuffType, 30, quiet: Main.netMode == NetmodeID.Server);
				if (!hadBuff && Main.netMode == NetmodeID.Server)
					NetMessage.SendData(MessageID.NPCBuffs, number: npc.whoAmI);
			}
		}
	}
}
