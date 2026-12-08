using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles.Charms
{
	public partial class BloodLotusShockwave
	{
		public override bool PreDraw(ref Color lightColor)
		{
			if (Main.dedServ)
				return false;

			float progress = MathHelper.Clamp(1f - (Projectile.timeLeft / (float)MaxLifetime), 0f, 1f);
			if (progress >= 0.995f)
				return false;

			Vector2 worldCenter = initialized ? anchorCenter : Projectile.Center;
			float intensity = 0.90f + KnotStacks * 0.045f;

			SpriteBatch sb = Main.spriteBatch;
			ChrysosRenderState.SpriteBatchSnapshot sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);

			// Layer 1: Anti-aliased procedural shockwave ring + analytical Blood Lotus aura
			bool drewShaderShockwave = DrawProceduralShockwaveQuad(sb, in sbState, worldCenter, progress, intensity);

			// Layer 2: High-res 512x512 Blood Lotus bloom (LinearClamp + CrimsonKnot unsharp/sheen + FlowerBloom rim flash)
			DrawHighResLotusBloom(sb, in sbState, worldCenter - Main.screenPosition, progress);

			if (!drewShaderShockwave)
			{
				DrawFallbackRing(sb, worldCenter - Main.screenPosition, progress);
			}

			return false;
		}

		private bool DrawProceduralShockwaveQuad(SpriteBatch sb, in ChrysosRenderState.SpriteBatchSnapshot sbState, Vector2 worldCenter, float progress, float intensity)
		{
			Effect fx = ShaderLoader.BloodLotusShader;
			Texture2D noise = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Projectiles/RiftNoise", AssetRequestMode.ImmediateLoad).Value;
			if (fx == null || noise == null)
				return false;

			GraphicsDevice device = Main.graphics.GraphicsDevice;
			sb.End();

			BlendState origBlend = device.BlendState;
			RasterizerState origRaster = device.RasterizerState;
			DepthStencilState origDepth = device.DepthStencilState;

			device.BlendState = BlendState.AlphaBlend;
			device.RasterizerState = RasterizerState.CullNone;
			device.DepthStencilState = DepthStencilState.None;

			Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, -4000f, 4000f);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0)) * Main.GameViewMatrix.TransformationMatrix;
			Matrix transformMatrix = view * projection;

			fx.Parameters["transformMatrix"]?.SetValue(transformMatrix);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uProgress"]?.SetValue(progress);
			fx.Parameters["uRingNorm"]?.SetValue(MathHelper.Clamp(currentRadius / quadHalfRadius, 0.01f, 0.92f));
			fx.Parameters["uIntensity"]?.SetValue(intensity);
			fx.Parameters["uRotation"]?.SetValue(baseRotation + progress * 0.35f);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);

			VertexPositionColorTexture[] verts = new VertexPositionColorTexture[4];
			verts[0] = new VertexPositionColorTexture(new Vector3(worldCenter.X - quadHalfRadius, worldCenter.Y - quadHalfRadius, 0f), Color.White, new Vector2(0f, 0f));
			verts[1] = new VertexPositionColorTexture(new Vector3(worldCenter.X + quadHalfRadius, worldCenter.Y - quadHalfRadius, 0f), Color.White, new Vector2(1f, 0f));
			verts[2] = new VertexPositionColorTexture(new Vector3(worldCenter.X - quadHalfRadius, worldCenter.Y + quadHalfRadius, 0f), Color.White, new Vector2(0f, 1f));
			verts[3] = new VertexPositionColorTexture(new Vector3(worldCenter.X + quadHalfRadius, worldCenter.Y + quadHalfRadius, 0f), Color.White, new Vector2(1f, 1f));

			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, 2);
			}

			device.BlendState = origBlend;
			device.RasterizerState = origRaster;
			device.DepthStencilState = origDepth;

			sbState.Restore(sb);
			return true;
		}

		private void DrawHighResLotusBloom(SpriteBatch sb, in ChrysosRenderState.SpriteBatchSnapshot sbState, Vector2 screenCenter, float progress)
		{
			Texture2D lotusTex = ModContent.Request<Texture2D>(Texture, AssetRequestMode.ImmediateLoad).Value;
			if (lotusTex == null)
				return;

			float fadeIn = MathHelper.Clamp(progress / 0.12f, 0f, 1f);
			float fadeOut = 1f - MathHelper.Clamp((progress - 0.35f) / 0.60f, 0f, 1f);
			float lotusAlpha = fadeIn * fadeOut * 0.88f;
			if (lotusAlpha <= 0.01f)
				return;

			Vector2 origin = lotusTex.Size() * 0.5f;
			// Map 512x512 texture radius (256px) cleanly inside currentRadius so petals track the wavefront
			float scale = (currentRadius / (lotusTex.Width * 0.5f)) * 0.94f;
			float rot = baseRotation + progress * 0.22f;

			sb.End();

			Effect knotShader = ShaderLoader.CrimsonKnotShader;
			if (knotShader != null)
			{
				knotShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				knotShader.Parameters["uTexSize"]?.SetValue(new Vector2(lotusTex.Width, lotusTex.Height));
				knotShader.Parameters["uEdgeSharpness"]?.SetValue(0.32f);
				knotShader.Parameters["uSheenIntensity"]?.SetValue(0.30f);

				sb.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, knotShader, sbState.TransformMatrix);
			}
			else
			{
				sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, sbState.TransformMatrix);
			}

			// Preserve full RGB while scaling alpha cleanly (CrimsonKnotShader premultiplies RGB by finalCol.a)
			Color tint = new Color(255, 255, 255, (int)(lotusAlpha * 255f));
			sb.Draw(lotusTex, screenCenter, null, tint, rot, origin, scale, SpriteEffects.None, 0f);
			sb.End();

			// Early white-hot unfurling rim highlight using FlowerBloomShader
			if (progress < 0.65f)
			{
				Effect bloomShader = ShaderLoader.FlowerBloomShader;
				if (bloomShader != null)
				{
					float bloomProgress = MathHelper.Clamp(progress / 0.65f, 0f, 1f);
					float rimAlpha = (1f - bloomProgress) * 0.50f;
					bloomShader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
					bloomShader.Parameters["uProgress"]?.SetValue(bloomProgress);
					bloomShader.Parameters["uBloomColor"]?.SetValue(new Vector3(1f, 0.18f, 0.32f));

					sb.Begin(SpriteSortMode.Immediate, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, bloomShader, sbState.TransformMatrix);
					sb.Draw(lotusTex, screenCenter, null, Color.White * rimAlpha, rot, origin, scale * 1.02f, SpriteEffects.None, 0f);
					sb.End();
				}
			}

			sbState.Restore(sb);
		}

		private void DrawFallbackRing(SpriteBatch sb, Vector2 screenCenter, float progress)
		{
			float alpha = (1f - progress) * 0.85f;
			if (alpha <= 0.01f)
				return;

			Texture2D pixel = TextureAssets.MagicPixel.Value;
			int segments = 72;
			Color ringColor = new Color(238, 26, 56) * alpha;

			for (int i = 0; i < segments; i++)
			{
				float a1 = MathHelper.TwoPi * (i / (float)segments);
				float a2 = MathHelper.TwoPi * ((i + 1) / (float)segments);
				Vector2 p1 = screenCenter + a1.ToRotationVector2() * currentRadius;
				Vector2 p2 = screenCenter + a2.ToRotationVector2() * currentRadius;

				Vector2 diff = p2 - p1;
				sb.Draw(pixel, p1, new Rectangle(0, 0, 1, 1), ringColor, diff.ToRotation(), Vector2.Zero, new Vector2(diff.Length(), 4f), SpriteEffects.None, 0f);
			}
		}
	}
}
