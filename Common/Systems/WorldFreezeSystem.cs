using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Projectiles.Charms;

namespace WeepForTheDeparted.Common.Systems
{
	/// <summary>
	/// Screen and world time-freeze system.
	/// Freezes liquid physics, hotbar scrolling, NPC physics/AI (including modded AI detours), and all hostile/environmental projectiles.
	/// </summary>
	public class WorldFreezeSystem : ModSystem
	{
		private static readonly HashSet<string> activeReasons = new HashSet<string>();

		public static bool IsActive => Main.netMode == NetmodeID.SinglePlayer && activeReasons.Count > 0;

		public static void Activate(string reason)
		{
			if (Main.netMode != NetmodeID.SinglePlayer || string.IsNullOrEmpty(reason))
				return;

			activeReasons.Add(reason);
		}

		public static void Deactivate(string reason)
		{
			if (Main.netMode != NetmodeID.SinglePlayer || string.IsNullOrEmpty(reason))
				return;

			if (activeReasons.Remove(reason) && activeReasons.Count == 0)
			{
				UnfreezeAllNPCs();
			}
		}

		public static void DeactivateAll()
		{
			if (activeReasons.Count > 0)
			{
				activeReasons.Clear();
				UnfreezeAllNPCs();
			}
		}

		private static void UnfreezeAllNPCs()
		{
			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC npc = Main.npc[i];
				if (npc != null && npc.active && npc.TryGetGlobalNPC<WorldFreezeNPC>(out var freezeData) && freezeData.wasFrozen)
				{
					freezeData.Unfreeze(npc);
				}
			}
		}

		public override void Load()
		{
			if (Main.dedServ)
				return;

			On_Liquid.UpdateLiquid += OnUpdateLiquidHook;
			On_Player.ScrollHotbar += OnScrollHotbarHook;
			On_NPC.AI += OnNPCAIHook;
		}

		public override void Unload()
		{
			if (!Main.dedServ)
			{
				On_Liquid.UpdateLiquid -= OnUpdateLiquidHook;
				On_Player.ScrollHotbar -= OnScrollHotbarHook;
				On_NPC.AI -= OnNPCAIHook;
			}
			DeactivateAll();
		}

		private static void OnUpdateLiquidHook(On_Liquid.orig_UpdateLiquid orig)
		{
			if (IsActive)
				return;
			orig();
		}

		private static void OnScrollHotbarHook(On_Player.orig_ScrollHotbar orig, Player self, int offset)
		{
			if (IsActive)
			{
				self.HotbarOffset = 0;
				self.changeItem = -1;
				return;
			}
			orig(self, offset);
		}

		private static void OnNPCAIHook(On_NPC.orig_AI orig, NPC self)
		{
			if (Main.netMode == NetmodeID.SinglePlayer && IsActive && self != null && self.active)
			{
				if (self.TryGetGlobalNPC<WorldFreezeNPC>(out var freezeData))
				{
					freezeData.Freeze(self);
				}
				else
				{
					self.velocity = Vector2.Zero;
				}
				return;
			}

			orig(self);
		}

		public override void OnWorldUnload()
		{
			DeactivateAll();
		}

		public static bool IsExempt(Projectile projectile)
		{
			if (projectile == null || !projectile.active)
				return false;

			int type = projectile.type;
			return type == ModContent.ProjectileType<SlashedDreamUltimate>()
				|| type == ModContent.ProjectileType<NaughtHeldSwing>()
				|| type == ModContent.ProjectileType<NaughtSlashVisual>()
				|| type == ModContent.ProjectileType<NaughtDash>()
				|| type == ModContent.ProjectileType<NaughtDashTrail>()
				|| type == ModContent.ProjectileType<NaughtClone>()
				|| type == ModContent.ProjectileType<CrimsonKnotTransferBeam>()
				|| type == ModContent.ProjectileType<MirageWeftThread>()
				|| type == ModContent.ProjectileType<BloodLotusShockwave>();
		}
	}
}
