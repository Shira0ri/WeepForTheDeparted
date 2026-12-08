using System;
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
	public partial class BloodBlossomNeedle
	{
		public override bool PreDraw(ref Color lightColor)
		{
			if (Main.dedServ || trailPoints.Count < 2)
				return false;

			float lifeFade = MathHelper.Clamp(Projectile.timeLeft / 20f, 0f, 1f);
			if (lifeFade <= 0.01f)
				return false;

			Effect fx = ShaderLoader.BloodBlossomNeedleShader;
			Texture2D noise = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Projectiles/NoiseSoft01", AssetRequestMode.ImmediateLoad).Value;

			if (fx != null && noise != null)
			{
				DrawShaderRibbon(fx, noise, lifeFade);
			}
			else
			{
				DrawFallbackNeedle(lifeFade);
			}

			return false;
		}

		private void DrawShaderRibbon(Effect fx, Texture2D noise, float lifeFade)
		{
			SpriteBatch sb = Main.spriteBatch;
			GraphicsDevice device = Main.graphics.GraphicsDevice;
			var sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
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
			fx.Parameters["uSeed"]?.SetValue(shaderSeed);
			fx.Parameters["uIntensity"]?.SetValue(1.15f);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);

			int count = trailPoints.Count;
			// Extend the needle tip slightly ahead of Projectile.Center along velocity/rotation
			Vector2 headDir = Projectile.rotation.ToRotationVector2();
			Vector2 tipPos = trailPoints[0] + headDir * 16f;

			int totalNodes = count + 1;
			VertexPositionColorTexture[] verts = new VertexPositionColorTexture[totalNodes * 2];
			Color vertColor = new Color(255, 255, 255, (int)(lifeFade * 255f));

			for (int i = 0; i < totalNodes; i++)
			{
				// Index 0 = tail, totalNodes - 1 = tip
				float u = i / (float)(totalNodes - 1);
				Vector2 pos = i == totalNodes - 1 ? tipPos : trailPoints[count - 1 - i];

				Vector2 tangent;
				if (i == totalNodes - 1)
				{
					tangent = headDir;
				}
				else if (i == 0)
				{
					Vector2 nextPos = i + 1 == totalNodes - 1 ? tipPos : trailPoints[count - 2];
					tangent = (nextPos - pos).SafeNormalize(headDir);
				}
				else
				{
					Vector2 prevPos = trailPoints[count - i];
					Vector2 nextPos = i + 1 == totalNodes - 1 ? tipPos : trailPoints[count - 2 - i];
					tangent = (nextPos - prevPos).SafeNormalize(headDir);
				}

				Vector2 normal = new Vector2(-tangent.Y, tangent.X);
				float halfWidth = MathHelper.Lerp(8f, 13f, MathF.Sin(u * MathHelper.Pi * 0.85f));

				verts[i * 2] = new VertexPositionColorTexture(new Vector3(pos - normal * halfWidth, 0f), vertColor, new Vector2(u, 0f));
				verts[i * 2 + 1] = new VertexPositionColorTexture(new Vector3(pos + normal * halfWidth, 0f), vertColor, new Vector2(u, 1f));
			}

			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, totalNodes * 2 - 2);
			}

			device.BlendState = origBlend;
			device.RasterizerState = origRaster;
			device.DepthStencilState = origDepth;

			sbState.Restore(sb);
		}

		private void DrawFallbackNeedle(float lifeFade)
		{
			Texture2D pixel = TextureAssets.MagicPixel.Value;
			Vector2 drawPos = Projectile.Center - Main.screenPosition;
			Vector2 needleSize = new Vector2(28f, 3f);
			Color col = new Color(255, 230, 240) * lifeFade;
			Color glow = new Color(238, 26, 56) * (0.9f * lifeFade);

			Main.spriteBatch.Draw(pixel, drawPos, new Rectangle(0, 0, 1, 1), glow, Projectile.rotation, new Vector2(0.5f, 0.5f), needleSize + new Vector2(6f, 3f), SpriteEffects.None, 0f);
			Main.spriteBatch.Draw(pixel, drawPos, new Rectangle(0, 0, 1, 1), col, Projectile.rotation, new Vector2(0.5f, 0.5f), needleSize, SpriteEffects.None, 0f);
		}
	}
}
