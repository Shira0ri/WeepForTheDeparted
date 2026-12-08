using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Client-only split-depth render system for the Octobolt Cross-Rift mini purple Nihility Domain
	/// portal (drawn behind enemies in NPCsOverTiles when main Domain is inactive) and the
	/// 3-tick caster-only impact edge vignette (AfterPlayers).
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
				isActive: static () => !Main.dedServ && ShouldDrawPortalBackground(),
				weight: 1.15f);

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

		private static bool ShouldDrawPortalBackground()
		{
			if (NihilityDomainSystem.IsDomainActive && NihilityDomainSystem.DomainIntensity >= WeepOctoboltTuning.RiftDomainSkipThreshold)
				return false;

			int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift && rift.IsPortalVisible)
					return true;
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
			if (!ShouldDrawPortalBackground())
				return;

			var scope = OctoboltVfxRenderer.PassScope.BeginDirect(graphicsDevice);
			if (!scope.IsValid)
				return;

			try
			{
				int riftType = ModContent.ProjectileType<OctoboltCrossRift>();
				for (int i = 0; i < Main.maxProjectiles; i++)
				{
					Projectile p = Main.projectile[i];
					if (p.active && p.type == riftType && p.ModProjectile is OctoboltCrossRift rift && rift.IsPortalVisible)
						rift.DrawPortalBackground(ref scope);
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
