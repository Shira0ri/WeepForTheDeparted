using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Microsoft.Xna.Framework;
using MonoMod.RuntimeDetour;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Common.Networking
{
	public sealed class CritFeedbackSystem : ModSystem
	{
		private static readonly Dictionary<ushort, Queue<(uint Generation, int Tier, uint Tick)>> cues = new();
		private static ModPlayer template;
		private static FieldInfo tierField, configField, enableField, indicatorField;
		private Hook headlessHook;
		internal static bool DispatchingWeepHit;

		public override void PostSetupContent()
		{
			if (!ModLoader.TryGetMod("ImprovedCrits", out Mod improvedCrits)
				|| !improvedCrits.TryFind("CustomCritPlayer", out template))
				return;

			const BindingFlags privateField = BindingFlags.Instance | BindingFlags.NonPublic;
			Type type = template.GetType();
			tierField = type.GetField("lastHitCritTier", privateField);
			configField = type.GetField("config", privateField);
			enableField = configField?.FieldType.GetField("EnableTierIndicator");
			indicatorField = configField?.FieldType.GetField("TierIndicatorText");

			if (!Main.dedServ)
				On_NPC.StrikeNPC_HitInfo_bool_bool += AddIndicator;
			else if (type.GetMethod(nameof(ModPlayer.OnHitNPC)) is { } hitMethod)
				headlessHook = new Hook(hitMethod, SkipHeadlessIndicator);
		}

		private static void SkipHeadlessIndicator(Action<ModPlayer, NPC, NPC.HitInfo, int> orig,
			ModPlayer self, NPC target, NPC.HitInfo hit, int damageDone)
		{
			if (!DispatchingWeepHit)
				orig(self, target, hit, damageDone);
		}

		public override void Unload()
		{
			if (template != null && !Main.dedServ)
				On_NPC.StrikeNPC_HitInfo_bool_bool -= AddIndicator;
			headlessHook?.Dispose();
			template = null;
			tierField = configField = enableField = indicatorField = null;
			ClearWorld();
		}

		public override void ClearWorld()
		{
			cues.Clear();
			DispatchingWeepHit = false;
		}

		internal static void Send(NaughtPlayer caster, NPC target)
		{
			ModPlayer improved = template == null ? null : caster.Player.GetModPlayer(template);
			int tier = improved != null && tierField?.GetValue(improved) is int resolved ? Math.Clamp(resolved, 0, 100) : 0;
			DomainNet.SendCue(caster, 28, target.Center, value: tier, target: (ushort)target.whoAmI,
				targetGeneration: target.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration);
		}

		internal static void Receive(ushort slot, uint generation, int tier)
		{
			if (template == null || slot >= Main.maxNPCs || generation == 0 || tier is < 0 or > 100)
				return;
			if (!cues.TryGetValue(slot, out var queue))
				cues[slot] = queue = new();
			if (queue.Count >= 64) queue.Dequeue();
			queue.Enqueue((generation, tier, WeepNet.Tick));
		}

		private static int AddIndicator(On_NPC.orig_StrikeNPC_HitInfo_bool_bool orig, NPC npc, NPC.HitInfo hit,
			bool fromNet, bool noPlayerInteraction)
		{
			int tier = 0;
			if (Main.netMode == NetmodeID.MultiplayerClient && fromNet && hit.Crit && cues.TryGetValue((ushort)npc.whoAmI, out var queue))
			{
				uint generation = npc.GetGlobalNPC<CrimsonKnotGlobalNPC>().SpawnGeneration;
				while (queue.TryDequeue(out var queued))
				{
					if (queued.Generation != generation || unchecked(WeepNet.Tick - queued.Tick) > 30)
						continue;
					tier = queued.Tier;
					break;
				}
			}

			if (tier == 0 || hit.HideCombatText || Main.LocalPlayer is not { active: true } player
				|| configField?.GetValue(player.GetModPlayer(template)) is not { } config
				|| enableField?.GetValue(config) is not true || indicatorField?.GetValue(config) is not string { Length: > 0 } indicator)
				return orig(npc, hit, fromNet, noPlayerInteraction);

			Span<bool> occupied = stackalloc bool[Main.combatText.Length];
			for (int i = 0; i < occupied.Length; i++)
				occupied[i] = Main.combatText[i]?.active == true;
			int result = orig(npc, hit, fromNet, noPlayerInteraction);
			string damage = hit.Damage.ToString();
			for (int i = 0; i < occupied.Length; i++)
			{
				CombatText text = Main.combatText[i];
				if (occupied[i] || text == null || !text.active || text.lifeTime != 120 || text.text != damage
					|| Vector2.DistanceSquared(text.position, npc.Center) > 100000f)
					continue;

				var decorated = new StringBuilder(text.text);
				for (int n = 0; n < tier; n++) decorated.Append(indicator);
				text.text = decorated.ToString();
				break;
			}
			return result;
		}
	}
}
