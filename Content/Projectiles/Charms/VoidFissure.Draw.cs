using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles.Charms
{
	public partial class VoidFissure
	{
		public override bool PreDraw(ref Color lightColor)
		{
			Vector2 drawCenter = initialized ? anchorCenter : Projectile.Center;

			float openIn = age == 0 ? 0.24f : MathHelper.Clamp(age / 18f, 0f, 1f);
			openIn = openIn * openIn * (3f - 2f * openIn);
			float closeOut = MathHelper.Clamp(Projectile.timeLeft / 22f, 0f, 1f);
			float openScale = openIn * closeOut;
			float fade = (age == 0 ? 0.6f : MathHelper.Clamp(age / 10f, 0f, 1f)) * closeOut;

			if (openScale <= 0.01f || fade <= 0.01f)
				return false;

			SpriteBatch sb = Main.spriteBatch;
			ChrysosRenderState.SpriteBatchSnapshot sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);

			float damageRadius = WeepBalance.Active.VoidHorizonRadiusPx;
			float quadHalfSize = damageRadius * QuadToRadiusRatio;

			if (!DrawPortalShaderQuad(sb, in sbState, drawCenter, openScale, fade, quadHalfSize))
			{
				Vector2 screenCenter = drawCenter - Main.screenPosition;
				NihilityLedgerTheme.DrawCircle(sb, screenCenter, damageRadius * openScale, new Color(185, 45, 255) * (0.65f * fade), 2.5f);
				NihilityLedgerTheme.DrawCircle(sb, screenCenter, damageRadius * 0.65f * openScale, new Color(238, 26, 56) * (0.8f * fade), 2f);
			}

			return false;
		}

		private bool DrawPortalShaderQuad(SpriteBatch sb, in ChrysosRenderState.SpriteBatchSnapshot sbState, Vector2 worldCenter, float openScale, float fade, float quadHalfSize)
		{
			Effect fx = ShaderLoader.VoidHorizonShader;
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
			fx.Parameters["uOpen"]?.SetValue(openScale);
			fx.Parameters["uFade"]?.SetValue(fade);
			fx.Parameters["uAspect"]?.SetValue(0.78f);
			fx.Parameters["uSeed"]?.SetValue(portalSeed);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);

			float cosR = (float)Math.Cos(portalRotation);
			float sinR = (float)Math.Sin(portalRotation);
			Vector2 right = new Vector2(cosR, sinR) * quadHalfSize;
			Vector2 down = new Vector2(-sinR, cosR) * quadHalfSize;

			Vector2 pTL = worldCenter - right - down;
			Vector2 pTR = worldCenter + right - down;
			Vector2 pBL = worldCenter - right + down;
			Vector2 pBR = worldCenter + right + down;

			VertexPositionColorTexture[] verts = new VertexPositionColorTexture[4];
			verts[0] = new VertexPositionColorTexture(new Vector3(pTL.X, pTL.Y, 0f), Color.White, new Vector2(0f, 0f));
			verts[1] = new VertexPositionColorTexture(new Vector3(pTR.X, pTR.Y, 0f), Color.White, new Vector2(1f, 0f));
			verts[2] = new VertexPositionColorTexture(new Vector3(pBL.X, pBL.Y, 0f), Color.White, new Vector2(0f, 1f));
			verts[3] = new VertexPositionColorTexture(new Vector3(pBR.X, pBR.Y, 0f), Color.White, new Vector2(1f, 1f));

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
	}
}
