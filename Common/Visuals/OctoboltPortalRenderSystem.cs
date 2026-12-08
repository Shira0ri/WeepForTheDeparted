using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Client-only split-depth render coordinator for the Octobolt Cross-Rift finale:
	/// - NPCsOverTiles: Purple Nihility Black Hole portal & floating portal-window shards (smoothly cross-faded out inside Domain).
	/// - BeforePlayers: Impact shatter, X-fracture rim, shockwave, crystalline shard rims/glass, perimeter lightning & collapse glint.
	/// - AfterPlayers: Caster-only impact edge vignette.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public sealed class OctoboltPortalRenderSystem : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.NPCsOverTiles,
				DrawMiniDomainPortals,
				isActive: static () => !Main.dedServ && HasAnyPortalBackground(),
				weight: 1.15f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.BeforePlayers,
				DrawRiftForegrounds,
				isActive: static () => !Main.dedServ && HasAnyForegroundRift(),
				weight: 1.20f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.AfterPlayers,
				DrawCasterImpactVignette,
				isActive: static () => !Main.dedServ && GetLocalVignetteAlpha() > 0.01f,
				weight: 2.5f);
		}

		public override void Unload() { }
		public override void OnWorldLoad() { }
		public override void OnWorldUnload() { }
		public override void ClearWorld() { }

		private static bool IsWithinViewport(Vector2 worldCenter, float pad)
		{
			float zoomX = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.X), 0.25f, 4f);
			float zoomY = MathHelper.Clamp(MathF.Abs(Main.GameViewMatrix.Zoom.Y), 0.25f, 4f);
			float halfW = Main.screenWidth * 0.5f / zoomX + pad;
			float halfH = Main.screenHeight * 0.5f / zoomY + pad;
			float camCenterX = Main.screenPosition.X + Main.screenWidth * 0.5f;
			float camCenterY = Main.screenPosition.Y + Main.screenHeight * 0.5f;
			return MathF.Abs(worldCenter.X - camCenterX) <= halfW && MathF.Abs(worldCenter.Y - camCenterY) <= halfH;
		}

		private static bool HasAnyPortalBackground()
		{
			int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift
					&& rift.IsPortalVisible && rift.PortalBackgroundFactor > 0.01f
					&& IsWithinViewport(p.Center, rift.VisualHalfSize * 1.65f))
				{
					return true;
				}
			}

			return false;
		}

		private static bool HasAnyForegroundRift()
		{
			int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift
					&& rift.IsAnyVisualVisible
					&& IsWithinViewport(p.Center, rift.VisualHalfSize * 1.65f))
				{
					return true;
				}
			}

			return false;
		}

		private static float GetLocalVignetteAlpha()
		{
			Player local = Main.LocalPlayer;
			if (local == null || !local.active || !local.TryGetModPlayer<NaughtPlayer>(out var np))
				return 0f;

			return np.OctoboltVignetteAlpha;
		}

		private static void DrawMiniDomainPortals(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
			if (!scope.IsValid)
				return;

			try
			{
				int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift
						&& rift.IsPortalVisible && rift.PortalBackgroundFactor > 0.01f
						&& IsWithinViewport(p.Center, rift.VisualHalfSize * 1.65f))
					{
						rift.DrawPortalBackground(ref scope);
					}
				}
			}
			finally
			{
				scope.End();
			}
		}

		private static void DrawRiftForegrounds(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
			if (!scope.IsValid)
				return;

			try
			{
				int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift
						&& rift.IsAnyVisualVisible
						&& IsWithinViewport(p.Center, rift.VisualHalfSize * 1.65f))
					{
						rift.DrawForegroundOverlay(ref scope);
					}
				}
			}
			finally
			{
				scope.End();
			}
		}

		private static void DrawCasterImpactVignette(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			float alpha = GetLocalVignetteAlpha();
			if (alpha <= 0.01f)
				return;

			var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
			if (!scope.IsValid)
				return;

			try
			{
				scope.DrawImpactVignette(alpha);
			}
			finally
			{
				scope.End();
			}
		}
	}
}
