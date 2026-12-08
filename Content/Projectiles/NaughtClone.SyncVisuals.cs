using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtClone
	{
		private void DrawSyncCrossSlashShaderEffects()
		{
			Effect fx = ShaderLoader.SyncCrossSlashShader;
			Texture2D brush = ChrysosShaderLoader.SlashBrush01?.Value;
			Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
			if (fx == null || brush == null || noise == null)
				return;

			float progress = 1f - MathHelper.Clamp(syncCrossSlashTimer / (float)SyncCrossSlashDuration, 0f, 1f);
			SpriteBatch sb = Main.spriteBatch;
			GraphicsDevice device = Main.graphics.GraphicsDevice;
			var state = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
			sb.End();

			BlendState origBlend = device.BlendState;
			RasterizerState origRaster = device.RasterizerState;
			device.BlendState = BlendState.AlphaBlend;
			device.RasterizerState = RasterizerState.CullNone;

			Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0)) * Main.GameViewMatrix.TransformationMatrix;

			fx.Parameters["transformMatrix"]?.SetValue(view * projection);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uBrushTex"]?.SetValue(brush);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);
			fx.Parameters["uSeed"]?.SetValue(syncShaderSeed);
			fx.Parameters["uColHot"]?.SetValue(new Vector3(1.0f, 0.94f, 0.98f));
			fx.Parameters["uColBright"]?.SetValue(new Vector3(0.96f, 0.14f, 0.34f));
			fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.54f, 0.05f, 0.68f));
			fx.Parameters["uColDark"]?.SetValue(new Vector3(0.10f, 0.01f, 0.14f));
			fx.Parameters["uProgress"]?.SetValue(progress);
			fx.Parameters["uFlash"]?.SetValue(MathF.Max(0f, 1f - progress * 3.5f));

			Vector2 span = syncCrossSlashEnd - syncCrossSlashStart;
			float len = span.Length();
			if (len > 4f)
			{
				Vector2 dir = span / len;
				Vector2 perp = new Vector2(-dir.Y, dir.X);

				fx.Parameters["uMode"]?.SetValue(1f);
				fx.Parameters["uOpacity"]?.SetValue(0.75f);
				DrawQuadStrip(device, fx, syncCrossSlashStart, syncCrossSlashEnd, perp * 26f);

				fx.Parameters["uMode"]?.SetValue(0f);
				fx.Parameters["uOpacity"]?.SetValue(1.0f);
				DrawQuadStrip(device, fx, syncCrossSlashStart - dir * 30f, syncCrossSlashEnd + dir * 30f, perp * 34f);
			}

			if (syncEmitRuptureFlash)
			{
				float r = 175f;
				fx.Parameters["uMode"]?.SetValue(2f);
				fx.Parameters["uOpacity"]?.SetValue(0.95f);
				Vector2 c = syncCrossSlashTargetCenter;
				VertexPositionColorTexture[] flashVerts = new VertexPositionColorTexture[4]
				{
					new VertexPositionColorTexture(new Vector3(c.X - r, c.Y - r, 0f), Color.White, new Vector2(0f, 0f)),
					new VertexPositionColorTexture(new Vector3(c.X + r, c.Y - r, 0f), Color.White, new Vector2(1f, 0f)),
					new VertexPositionColorTexture(new Vector3(c.X - r, c.Y + r, 0f), Color.White, new Vector2(0f, 1f)),
					new VertexPositionColorTexture(new Vector3(c.X + r, c.Y + r, 0f), Color.White, new Vector2(1f, 1f))
				};
				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					device.DrawUserPrimitives(PrimitiveType.TriangleStrip, flashVerts, 0, 2);
				}
			}

			device.BlendState = origBlend;
			device.RasterizerState = origRaster;
			state.Restore(sb);
		}

		private static void DrawQuadStrip(GraphicsDevice device, Effect fx, Vector2 start, Vector2 end, Vector2 halfNormal)
		{
			VertexPositionColorTexture[] verts = new VertexPositionColorTexture[4]
			{
				new VertexPositionColorTexture(new Vector3(start - halfNormal, 0f), Color.White, new Vector2(0f, 0f)),
				new VertexPositionColorTexture(new Vector3(end - halfNormal, 0f), Color.White, new Vector2(1f, 0f)),
				new VertexPositionColorTexture(new Vector3(start + halfNormal, 0f), Color.White, new Vector2(0f, 1f)),
				new VertexPositionColorTexture(new Vector3(end + halfNormal, 0f), Color.White, new Vector2(1f, 1f))
			};
			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, 2);
			}
		}
	}
}
