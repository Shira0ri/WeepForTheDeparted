using System;
using System.IO;
using Terraria.ModLoader.IO;
using WeepForTheDeparted.Common.Networking;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;
using WeepForTheDeparted.Content.Shaders;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		public static float PeekPendingWitheredDrPeel(int npcWhoAmI) =>
			pendingWitheredDrPeelNpc == npcWhoAmI ? pendingWitheredDrPeel : 0f;

		public static float ConsumePendingWitheredDrPeel(int npcWhoAmI)
		{
			if (pendingWitheredDrPeelNpc != npcWhoAmI)
				return 0f;

			float peel = pendingWitheredDrPeel;
			pendingWitheredDrPeelNpc = -1;
			pendingWitheredDrPeel = 0f;
			return peel;
		}

		public static void ClearPendingWitheredDrPeel()
		{
			pendingWitheredDrPeelNpc = -1;
			pendingWitheredDrPeel = 0f;
		}

		internal static bool IsDebuffTarget(NPC npc)
		{
			return npc is { active: true, life: > 0 }
				&& (uint)npc.whoAmI < Main.maxNPCs && ReferenceEquals(Main.npc[npc.whoAmI], npc)
				&& (npc.type == NPCID.TargetDummy || (!npc.friendly && !npc.isLikeATownNPC && !npc.CountsAsACritter));
		}

		internal static bool NotifyDebuffApplied(Player inflictor, NPC target, int debuffType, int before, int after,
			DebuffRewardSource source = DebuffRewardSource.Normal, int barrageId = 0, ulong? applicationTick = null)
		{
			if (Main.netMode == NetmodeID.MultiplayerClient || !IsDebuffTarget(target)
				|| inflictor is not { active: true, dead: false, ghost: false }
				|| (uint)inflictor.whoAmI >= Main.maxPlayers || !ReferenceEquals(Main.player[inflictor.whoAmI], inflictor)
				|| debuffType <= 0 || debuffType >= Main.debuff.Length || !Main.debuff[debuffType]
				|| debuffType == ModContent.BuffType<NihilityDomainDebuff>()
				|| before < 0 || after <= before
				|| !target.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var targetData))
				return false;

			NaughtPlayer inflictorData = inflictor.GetModPlayer<NaughtPlayer>();
			if (before == 0)
				targetData.debuffOwners[debuffType] = (inflictorData, inflictorData.DebuffSession);

			// The owner changes only when a competing application actually earns a reward.
			bool isCompetingShortRefresh = targetData.debuffOwners.TryGetValue(debuffType, out var previous)
				&& previous.Source != inflictorData && previous.Session == previous.Source.DebuffSession
				&& previous.Source.Player.active
				&& (uint)previous.Source.Player.whoAmI < Main.maxPlayers
				&& ReferenceEquals(Main.player[previous.Source.Player.whoAmI], previous.Source.Player)
				&& after - before <= 60;

			ulong now = applicationTick ?? CrimsonKnotSystem.DebuffTick;
			if ((source == DebuffRewardSource.MirageWeft && now < inflictorData.MirageWeftDebuffReadyAt)
				|| (source == DebuffRewardSource.ThunderCore && barrageId <= inflictorData.LastRewardedThunderBarrage))
				return false;

			NPC anchor = ResolveKnotAnchor(target) ?? target;
			if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
				return false;

			bool awarded = false;
			bool charmCapped = source != DebuffRewardSource.Normal;

			// A capped cast can pay one Dream. Prefer its caster, then the first eligible ally.
			if (charmCapped)
				awarded = TryRewardReceiver(inflictor, inflictorData, target, anchor, debuffType, isCompetingShortRefresh, now);

			for (int i = 0; i < Main.maxPlayers && (!charmCapped || !awarded); i++)
			{
				if (charmCapped && i == inflictor.whoAmI)
					continue;
				awarded |= TryRewardReceiver(Main.player[i], inflictorData, target, anchor, debuffType, isCompetingShortRefresh, now);
			}

			if (!awarded)
				return false;

			if (!isCompetingShortRefresh)
				targetData.debuffOwners[debuffType] = (inflictorData, inflictorData.DebuffSession);
			if (source == DebuffRewardSource.MirageWeft)
				inflictorData.MirageWeftDebuffReadyAt = now + (uint)NaughtPlayer.SelfDebuffCooldownTicks;
			else if (source == DebuffRewardSource.ThunderCore)
				inflictorData.LastRewardedThunderBarrage = barrageId;

			anchorData.SetContributor(inflictorData);
			anchorData.AddCrimsonKnot(1, target.Center);
			anchor.netUpdate = Main.netMode == NetmodeID.Server || anchor.netUpdate;
			return true;
		}

		private static bool TryRewardReceiver(Player receiver, NaughtPlayer source, NPC target, NPC anchor,
			int debuffType, bool isCompetingShortRefresh, ulong applicationTick)
		{
			if (receiver is not { active: true, dead: false, ghost: false })
				return false;

			Player inflictor = source.Player;
			if (isCompetingShortRefresh && receiver != inflictor)
				return false;
			if (receiver != inflictor && receiver.hostile && inflictor.hostile
				&& (receiver.team == 0 || receiver.team != inflictor.team))
				return false;

			const float rangeSquared = 1800f * 1800f;
			if (Vector2.DistanceSquared(receiver.Center, target.Center) > rangeSquared
				&& Vector2.DistanceSquared(receiver.Center, anchor.Center) > rangeSquared)
				return false;

			NaughtPlayer recipient = receiver.GetModPlayer<NaughtPlayer>();
			if (!recipient.IsNaughtActive || !recipient.TryAwardDebuffDream(source, debuffType, applicationTick))
				return false;

			WeepNet.SendDebuff(recipient, anchor, debuffType, 1);
			return true;
		}

		/// <summary>
		/// Registered with ChrysosVulnerabilitySystem so Grip of the Abyss participates in the shared 35% Vulnerability cap.
		/// </summary>
		public static float GetAbyssGripVulnerability(NPC npc)
		{
			if (!HasAbyssGripDebuff(npc))
				return 0f;

			int debuffCount = CountUniqueDebuffs(npc);
			if (debuffCount <= 0)
				return 0f;

			NaughtPlayer.GetAbyssGripScaling(out float perDebuff, out int maxDebuffs);
			return Math.Min(debuffCount, maxDebuffs) * perDebuff;
		}

		public override void ModifyIncomingHit(NPC npc, ref NPC.HitModifiers modifiers)
		{
			// Record pre-hit peak HP ratio on the resolved boss anchor so tick-0 one-shots still capture 100% HP
			NPC anchor = ResolveKnotAnchor(npc);
			if (anchor != null && anchor.active && anchor.lifeMax > 5 && IsBossTarget(anchor) && !IsVanillaEoWSegment(anchor))
			{
				if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData))
				{
					float preHitRatio = MathHelper.Clamp(anchor.life / (float)anchor.lifeMax, 0f, 1f);
					if (preHitRatio > anchorData.HighestObservedHpRatio)
					{
						anchorData.HighestObservedHpRatio = preHitRatio;
					}
				}
			}

			ClearPendingWitheredDrPeel();

			if (HasWitheredRiverDebuff(npc))
			{
				float witheredBypass = WeepBalance.Active.WitheredRiverDrPeel;
				WeepCompatibility.ApplyProportionalDrBypass(attacker: null, npc, ref modifiers, witheredBypass);
				pendingWitheredDrPeelNpc = npc.whoAmI;
				pendingWitheredDrPeel = witheredBypass;
			}
		}

		private static bool HasAnchorOrSelfDebuff(NPC npc, int debuffType)
		{
			if (npc == null || !npc.active)
				return false;

			if (npc.HasBuff(debuffType))
				return true;

			NPC anchor = ResolveKnotAnchor(npc);
			return anchor != null && anchor.active && anchor.whoAmI != npc.whoAmI && anchor.HasBuff(debuffType);
		}

		public static bool HasWitheredRiverDebuff(NPC npc)
		{
			if (npc == null || !npc.active)
				return false;

			if (npc.HasBuff(ModContent.BuffType<WitheredRiverDebuff>()))
				return true;

			if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var selfData) && selfData.WitheredRiverFallbackTimer > 0)
				return true;

			NPC anchor = ResolveKnotAnchor(npc);
			if (anchor != null && anchor.active && anchor.whoAmI != npc.whoAmI)
			{
				if (anchor.HasBuff(ModContent.BuffType<WitheredRiverDebuff>()))
					return true;

				if (anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData) && anchorData.WitheredRiverFallbackTimer > 0)
					return true;
			}

			return false;
		}

		public static bool HasAbyssGripDebuff(NPC npc) => HasAnchorOrSelfDebuff(npc, ModContent.BuffType<AbyssGripDebuff>());

		private static void CollectUniqueDebuffsOnNpc(NPC npc, HashSet<int> output, int excludeBuffType = -1)
		{
			if (npc == null || !npc.active)
				return;

			int buffSlots = Math.Min(npc.buffType.Length, npc.buffTime.Length);
			for (int b = 0; b < buffSlots; b++)
			{
				int buff = npc.buffType[b];
				if (buff > 0 && buff != excludeBuffType && buff < Main.debuff.Length && Main.debuff[buff] && npc.buffTime[b] > 0)
				{
					output.Add(buff);
				}
			}
		}

		public static int CountUniqueDebuffs(NPC target, int excludeBuffType = -1)
		{
			if (target == null || !target.active)
				return 0;

			uniqueDebuffScratch.Clear();

			NPC anchor = ResolveKnotAnchor(target);
			int anchorWhoAmI = anchor != null && anchor.active ? anchor.whoAmI : target.whoAmI;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (!n.active)
					continue;

				if (n.whoAmI == target.whoAmI || n.whoAmI == anchorWhoAmI || (n.realLife >= 0 && n.realLife == anchorWhoAmI))
				{
					CollectUniqueDebuffsOnNpc(n, uniqueDebuffScratch, excludeBuffType);
				}
			}

			return uniqueDebuffScratch.Count;
		}
	}
}
