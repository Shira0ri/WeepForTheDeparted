using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Client world render passes for the giant Black Hole domain background.
	/// Renders once per frame in BeforeTiles (and over tiles in NPCsOverTiles during Ultimate terrain darkening).
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public class NihilityDomainRender : ModSystem
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.BeforeTiles,
				DrawBeforeTiles,
				isActive: static () => !Main.dedServ && NihilityDomainSystem.IsDomainActive && NihilityDomainSystem.DomainIntensity > 0.005f,
				weight: 1.1f);

			ChrysosWorldRenderSystem.Register(
				ChrysosWorldRenderPass.NPCsOverTiles,
				DrawNPCsOverTiles,
				isActive: static () => !Main.dedServ && NihilityDomainSystem.WorldDarkenAmount > 0.005f,
				weight: 1.1f);
		}

		public override void Unload()
		{
		}

		private static void DrawBeforeTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			if (Main.dedServ || !NihilityDomainSystem.IsDomainActive || NihilityDomainSystem.DomainIntensity <= 0.005f)
				return;

			Vector2 screenSize = new Vector2(Main.screenWidth, Main.screenHeight);
			Matrix matrix = Main.GameViewMatrix.TransformationMatrix;

			// Wave 1: Domain Activation Reveal & Reverse Closing Wave (or Partial Domain circle)
			bool revealActive = NihilityDomainSystem.DomainRevealActive || NihilityDomainSystem.DomainClosingActive || NihilityDomainSystem.IsPartialDomain;
			var (revealUV, revealRadiusNorm) = NihilityDomainSystem.ProjectMask(NihilityDomainSystem.DomainRevealOrigin,
				NihilityDomainSystem.DomainRevealRadius, Main.screenPosition, screenSize, matrix);
			var audience = AudienceMask(Main.screenPosition, screenSize, matrix);

			float resIntensity = NihilityDomainSystem.ResonanceIntensity;
			bool resWaveActive = resIntensity > 0.005f && NihilityDomainSystem.ResonanceWaveActive;
			var (resUV, resRadiusNorm) = NihilityDomainSystem.ProjectResonanceMask(NihilityDomainSystem.ResonanceOrigin,
				NihilityDomainSystem.ResonanceWaveRadius, Main.screenPosition, screenSize, matrix);

			// ChrysosWorldRenderPass.BeforeTiles ends SpriteBatch before invoking and restores it after.
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearWrap, DepthStencilState.None, RasterizerState.CullNone, ShaderLoader.BlackHoleSkyShader, Matrix.Identity);
			DrawBlackHole(spriteBatch, screenSize, NihilityDomainSystem.DomainIntensity, revealUV, revealRadiusNorm, revealActive, audience,
				resIntensity, resUV, resRadiusNorm, resWaveActive);
			spriteBatch.End();

			// Draw persistent celestial stars with Additive blend (masked by reveal wave if active)
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
			DomainStarSystem.Draw(spriteBatch, screenSize, NihilityDomainSystem.DomainIntensity, revealUV, revealRadiusNorm, revealActive, audience,
				resIntensity, resUV, resRadiusNorm, resWaveActive);
			spriteBatch.End();
		}

		private static void DrawNPCsOverTiles(SpriteBatch spriteBatch, GraphicsDevice graphicsDevice)
		{
			// When blade is drawn in the Ultimate, darken and unrender mundane tiles/walls,
			// replacing the terrain with the cosmic domain void and water reflection.
			if (Main.dedServ || NihilityDomainSystem.WorldDarkenAmount <= 0.005f)
				return;

			float darkenAlpha = NihilityDomainSystem.WorldDarkenAmount;
			Vector2 screenSize = new Vector2(Main.screenWidth, Main.screenHeight);

			// Wave 2: Ultimate Terrain Darkening Wave (expands on unsheath, contracts on sheath to restore terrain)
			bool ultWaveActive = NihilityDomainSystem.IsPartialDomain
				|| (NihilityDomainSystem.UltWaveActive && NihilityDomainSystem.UltWaveProgress < 0.98f)
				|| NihilityDomainSystem.UltWaveClosingActive;
			Matrix matrix = Main.GameViewMatrix.TransformationMatrix;
			var (ultUV, ultRadiusNorm) = NihilityDomainSystem.ProjectMask(NihilityDomainSystem.UltWaveOrigin,
				NihilityDomainSystem.UltWaveRadius, Main.screenPosition, screenSize, matrix);
			var audience = AudienceMask(Main.screenPosition, screenSize, matrix);

			// 1. Draw Black Hole Sky directly over tiles, dynamically masked by the expanding ult wave (resonance suppressed for pure Ult crimson/B&W)
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearWrap, DepthStencilState.None, RasterizerState.CullNone, ShaderLoader.BlackHoleSkyShader, Matrix.Identity);
			DrawBlackHole(spriteBatch, screenSize, darkenAlpha, ultUV, ultRadiusNorm, ultWaveActive, audience,
				0f, Vector2.Zero, 0f, false);
			spriteBatch.End();

			// 2. Draw Stars over the void
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.PointClamp, DepthStencilState.None, RasterizerState.CullNone, null, Matrix.Identity);
			DomainStarSystem.Draw(spriteBatch, screenSize, darkenAlpha, ultUV, ultRadiusNorm, ultWaveActive, audience,
				0f, Vector2.Zero, 0f, false);
			spriteBatch.End();
		}

		private static (Vector2 Center, float Radius)? AudienceMask(Vector2 screenPosition, Vector2 screenSize, Matrix matrix) =>
			Main.netMode == NetmodeID.MultiplayerClient ? NihilityDomainSystem.ProjectMask(NihilityDomainSystem.DomainRevealOrigin,
				NihilityDomainSystem.ActiveAudienceMaxRadius, screenPosition, screenSize, matrix) : null;

		private static void DrawBlackHole(SpriteBatch sb, Vector2 screenSize, float opacity, Vector2 rippleCenter,
			float rippleRadius, bool rippleActive, (Vector2 Center, float Radius)? audience,
			float purpleResonance, Vector2 resWaveCenter, float resWaveRadius, bool resWaveActive)
		{
			Effect shader = ShaderLoader.BlackHoleSkyShader;
			if (shader == null)
				return;

			Texture2D noiseTex = ChrysosShaderLoader.NoiseSoft01?.Value;

			shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
			shader.Parameters["uResolution"]?.SetValue(screenSize);
			shader.Parameters["uCenter"]?.SetValue(new Vector2(0.65f, 0.45f)); // Offset upper right
			shader.Parameters["uOpacity"]?.SetValue(opacity);
			shader.Parameters["uFallbackGrade"]?.SetValue(WeepCompatibility.HasNotQuiteNitrate ? 0f : 1f);
			shader.Parameters["uAudienceActive"]?.SetValue(audience.HasValue ? 1f : 0f);
			shader.Parameters["uAudienceCenter"]?.SetValue(audience?.Center ?? Vector2.Zero);
			shader.Parameters["uAudienceRadius"]?.SetValue(audience?.Radius ?? 0f);
			shader.Parameters["uRippleCenter"]?.SetValue(rippleCenter);
			shader.Parameters["uRippleRadius"]?.SetValue(rippleRadius);
			shader.Parameters["uRippleActive"]?.SetValue(rippleActive ? 1.0f : 0.0f);
			shader.Parameters["uPurpleResonance"]?.SetValue(purpleResonance);
			shader.Parameters["uResWaveCenter"]?.SetValue(resWaveCenter);
			shader.Parameters["uResWaveRadius"]?.SetValue(resWaveRadius);
			shader.Parameters["uResWaveActive"]?.SetValue(resWaveActive ? 1.0f : 0.0f);

			shader.CurrentTechnique.Passes[0].Apply();
			Texture2D canvas = noiseTex ?? TextureAssets.MagicPixel.Value;
			sb.Draw(canvas, new Rectangle(0, 0, (int)screenSize.X, (int)screenSize.Y), Color.White);
		}
	}
}
