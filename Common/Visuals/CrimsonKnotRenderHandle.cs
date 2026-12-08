using ChrysosLib.Rendering;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.GlobalNPCs;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// World render pass that renders Crimson Knot stack indicators directly after entities.
	/// This completely bypasses NPCLoader.PreDraw and NPCLoader.PostDraw, guaranteeing
	/// that Crimson Knots are rendered above all enemies and bosses, including bosses whose
	/// drawing is overridden or suppressed by other mods (such as Calamity Overhaul's Brutal NPCs).
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public class CrimsonKnotRenderHandle : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.BeforeInfernoRings,
				DrawBeforeInfernoRings,
				isActive: static () => !Main.gameMenu && !Main.dedServ,
				weight: 2.0f);
		}

		private static void DrawBeforeInfernoRings(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			if (Main.gameMenu || Main.dedServ)
				return;

			// ChrysosWorldRenderPass.BeforeInfernoRings ends SpriteBatch before invoking and restores it after.
			// CrimsonKnotGlobalNPC.DrawAllKnots expects an active default world SpriteBatch.
			spriteBatch.Begin(
				SpriteSortMode.Deferred,
				BlendState.AlphaBlend,
				Main.DefaultSamplerState,
				DepthStencilState.None,
				Main.Rasterizer,
				null,
				Main.GameViewMatrix.TransformationMatrix);
			try
			{
				CrimsonKnotGlobalNPC.DrawAllKnots(spriteBatch, Main.screenPosition);
			}
			finally
			{
				spriteBatch.End();
			}
		}
	}
}
