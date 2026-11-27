using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer
	{
		private sealed class UltimateArmPose
		{
			public Player.CompositeArmData Front;
			public Player.CompositeArmData Back;
		}

		private static readonly ConditionalWeakTable<SlashedDreamUltimate, UltimateArmPose> ultimateArmPoses = new();

		public override void Load()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal += DrawWithNaughtArmPose;
			On_Projectile.AI += CaptureUltimateArmPose;
		}

		public override void Unload()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal -= DrawWithNaughtArmPose;
			On_Projectile.AI -= CaptureUltimateArmPose;
			ultimateArmPoses.Clear();
		}

		private static bool IsWorldPlayer(Player player) =>
			player != null && (uint)player.whoAmI < Main.maxPlayers
			&& ReferenceEquals(Main.player[player.whoAmI], player);

		private static bool IsHoldingNaught(Player player) =>
			player != null && player.active && !player.dead && !player.ghost
			&& player.HeldItem?.type == ModContent.ItemType<Naught>();

		private static bool IsIdleSheathPose(Player player, ModProjectile controller) =>
			player.itemAnimation <= 0 && controller == null;

		internal static bool CanDrawIdleSheath(Player player)
		{
			if (!IsHoldingNaught(player))
				return false;

			if (IsWorldPlayer(player))
				return IsIdleSheathPose(player, FindArmPoseController(player));

			// Keep the existing sheath visibility for dummy players.
			return player.itemAnimation <= 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtHeldSwing>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtDash>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<SlashedDreamUltimate>()] == 0;
		}

		private static ModProjectile FindArmPoseController(Player player)
		{
			NaughtDash dash = null;
			NaughtHeldSwing swing = null;

			// Projectile counts can lag spawns and kills. Check live instances on each draw.
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile projectile = Main.projectile[i];
				if (!projectile.active || projectile.owner != player.whoAmI)
					continue;

				switch (projectile.ModProjectile)
				{
					case SlashedDreamUltimate ultimate:
						return ultimate;
					case NaughtDash activeDash:
						dash ??= activeDash;
						break;
					case NaughtHeldSwing activeSwing:
						if (swing == null || i == player.heldProj)
							swing = activeSwing;
						break;
				}
			}

			return (ModProjectile)dash ?? swing;
		}

		private static void CaptureUltimateArmPose(On_Projectile.orig_AI orig, Projectile projectile)
		{
			if (projectile.ModProjectile is not SlashedDreamUltimate ultimate
				|| (uint)projectile.owner >= Main.maxPlayers)
			{
				orig(projectile);
				return;
			}

			Player owner = Main.player[projectile.owner];
			var frontArm = owner.compositeFrontArm;
			var backArm = owner.compositeBackArm;
			try
			{
				// The Ultimate writes both arms after advancing its choreography. Hitstop writes neither.
				owner.compositeFrontArm.enabled = false;
				owner.compositeBackArm.enabled = false;
				orig(projectile);
				if (projectile.active && owner.compositeFrontArm.enabled && owner.compositeBackArm.enabled)
				{
					UltimateArmPose pose = ultimateArmPoses.GetValue(ultimate, static _ => new UltimateArmPose());
					pose.Front = owner.compositeFrontArm;
					pose.Back = owner.compositeBackArm;
				}
			}
			finally
			{
				owner.compositeFrontArm = frontArm;
				owner.compositeBackArm = backArm;
			}
		}

		private static void DrawWithNaughtArmPose(On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
			LegacyPlayerRenderer renderer, Camera camera, Player drawPlayer, Vector2 position,
			float rotation, Vector2 rotationOrigin, float shadow, float alpha, float scale, bool headOnly)
		{
			if (headOnly || !IsWorldPlayer(drawPlayer) || !IsHoldingNaught(drawPlayer))
			{
				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
				return;
			}

			ModProjectile controller = FindArmPoseController(drawPlayer);
			var frontArm = drawPlayer.compositeFrontArm;
			var backArm = drawPlayer.compositeBackArm;
			try
			{
				if (controller is SlashedDreamUltimate ultimate)
				{
					if (ultimateArmPoses.TryGetValue(ultimate, out UltimateArmPose pose))
					{
						drawPlayer.compositeFrontArm = pose.Front;
						drawPlayer.compositeBackArm = pose.Back;
					}
				}
				else if (controller is NaughtHeldSwing swing && swing.TryGetFrontArmRotation(out float swingRotation))
				{
					drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, swingRotation);
				}
				else if (IsIdleSheathPose(drawPlayer, controller))
				{
					float idleRotation = -drawPlayer.direction * 0.28f * drawPlayer.gravDir;
					drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, idleRotation);
				}

				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
			}
			finally
			{
				drawPlayer.compositeFrontArm = frontArm;
				drawPlayer.compositeBackArm = backArm;
			}
		}
	}
}
