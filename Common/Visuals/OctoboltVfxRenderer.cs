using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	/// <summary>
	/// Shared client-only GPU primitive renderer for OctoboltSlash.fx and OctoboltRift.fx.
	/// Handles SpriteBatch snapshot/restore, sampler/blend states, and primitive janitoring.
	/// </summary>
	internal static class OctoboltVfxRenderer
	{
		private static readonly VertexPositionColorTexture[] quadScratch = new VertexPositionColorTexture[4];

		internal struct PassScope
		{
			private readonly SpriteBatch spriteBatch;
			private readonly GraphicsDevice device;
			private readonly ChrysosRenderState.SpriteBatchSnapshot snapshot;
			private readonly BlendState origBlend;
			private readonly RasterizerState origRaster;
			private readonly DepthStencilState origDepth;
			private readonly SamplerState origS0;
			public readonly Matrix ViewProjection;

			public bool IsValid { get; }

			private PassScope(SpriteBatch sb, GraphicsDevice dev, ChrysosRenderState.SpriteBatchSnapshot snap,
				BlendState blend, RasterizerState raster, DepthStencilState depth, SamplerState s0, Matrix vp)
			{
				spriteBatch = sb;
				device = dev;
				snapshot = snap;
				origBlend = blend;
				origRaster = raster;
				origDepth = depth;
				origS0 = s0;
				ViewProjection = vp;
				IsValid = true;
			}

			public static PassScope Begin()
			{
				if (Main.dedServ)
					return default;

				SpriteBatch sb = Main.spriteBatch;
				GraphicsDevice dev = Main.graphics?.GraphicsDevice;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (sb == null || dev == null || noise == null)
					return default;

				var snap = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
				sb.End();

				BlendState b = dev.BlendState;
				RasterizerState r = dev.RasterizerState;
				DepthStencilState d = dev.DepthStencilState;
				SamplerState s0 = dev.SamplerStates[0];

				dev.BlendState = BlendState.AlphaBlend;
				dev.RasterizerState = RasterizerState.CullNone;
				dev.DepthStencilState = DepthStencilState.None;
				dev.Textures[0] = noise;
				dev.SamplerStates[0] = SamplerState.LinearWrap;

				Matrix proj = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, -4000f, 4000f);
				Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0)) * Main.GameViewMatrix.TransformationMatrix;

				return new PassScope(sb, dev, snap, b, r, d, s0, view * proj);
			}

			public void DrawStarGlint(Vector2 worldCenter, float halfSize, float angle, float progress, float opacity, float seed = 0f)
			{
				Effect fx = ShaderLoader.OctoboltSlashShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetSlashCommon(fx, noise, progress, 1f, opacity, seed, angle, 0f, 0f, 1f);
				fx.CurrentTechnique = fx.Techniques["StarGlintTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawRazorBeam(Vector2 worldStart, Vector2 worldEnd, float halfWidth, float progress, float flash, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltSlashShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				Vector2 span = worldEnd - worldStart;
				float lenSq = span.LengthSquared();
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f || lenSq < 16f)
					return;

				Vector2 dir = span / MathF.Sqrt(lenSq);
				Vector2 perp = new Vector2(-dir.Y, dir.X) * halfWidth;

				SetSlashCommon(fx, noise, progress, flash, opacity, seed, 0f, 0f, 0f, 1f);
				fx.CurrentTechnique = fx.Techniques["RazorBeamTech"];

				quadScratch[0] = new VertexPositionColorTexture(new Vector3(worldStart - perp, 0f), Color.White, new Vector2(0f, 0f));
				quadScratch[1] = new VertexPositionColorTexture(new Vector3(worldEnd - perp, 0f), Color.White, new Vector2(1f, 0f));
				quadScratch[2] = new VertexPositionColorTexture(new Vector3(worldStart + perp, 0f), Color.White, new Vector2(0f, 1f));
				quadScratch[3] = new VertexPositionColorTexture(new Vector3(worldEnd + perp, 0f), Color.White, new Vector2(1f, 1f));
				ApplyAndDraw(device, fx);
			}

			public void DrawCrescentArc(Vector2 worldCenter, float radius, float angle, float arcSpan, float thick, float flip, float progress, float flash, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltSlashShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f || radius <= 2f)
					return;

				SetSlashCommon(fx, noise, progress, flash, opacity, seed, angle, arcSpan, thick, flip);
				fx.CurrentTechnique = fx.Techniques["CrescentArcTech"];
				DrawCenteredQuad(device, fx, worldCenter, radius);
			}

			public void DrawImpactShatter(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, progress, opacity, seed, tilt);
				fx.CurrentTechnique = fx.Techniques["ImpactShatterTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawCrossRift(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, progress, opacity, seed, tilt);
				fx.CurrentTechnique = fx.Techniques["CrossRiftTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void End()
			{
				if (!IsValid)
					return;

				ChrysosRenderState.JanitorAfterPrimitives(device);
				device.BlendState = origBlend;
				device.RasterizerState = origRaster;
				device.DepthStencilState = origDepth;
				device.SamplerStates[0] = origS0;
				snapshot.Restore(spriteBatch);
			}

			private void SetSlashCommon(Effect fx, Texture2D noise, float progress, float flash, float opacity, float seed, float angle, float arcSpan, float thick, float flip)
			{
				fx.Parameters["transformMatrix"]?.SetValue(ViewProjection);
				fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
				fx.Parameters["uSeed"]?.SetValue(seed);
				fx.Parameters["uOpacity"]?.SetValue(opacity);
				fx.Parameters["uFlash"]?.SetValue(flash);
				fx.Parameters["uAngle"]?.SetValue(angle);
				fx.Parameters["uArcSpan"]?.SetValue(arcSpan);
				fx.Parameters["uThick"]?.SetValue(thick);
				fx.Parameters["uFlip"]?.SetValue(flip);
				fx.Parameters["uColHot"]?.SetValue(WeepOctoboltTuning.ColHotVec);
				fx.Parameters["uColBright"]?.SetValue(WeepOctoboltTuning.ColBrightVec);
				fx.Parameters["uColDeep"]?.SetValue(WeepOctoboltTuning.ColDeepVec);
				fx.Parameters["uNoiseTex"]?.SetValue(noise);
			}

			private void SetRiftCommon(Effect fx, Texture2D noise, float progress, float opacity, float seed, float tilt)
			{
				fx.Parameters["transformMatrix"]?.SetValue(ViewProjection);
				fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
				fx.Parameters["uSeed"]?.SetValue(seed);
				fx.Parameters["uOpacity"]?.SetValue(opacity);
				fx.Parameters["uTilt"]?.SetValue(tilt);
				fx.Parameters["uColHot"]?.SetValue(WeepOctoboltTuning.ColHotVec);
				fx.Parameters["uColBright"]?.SetValue(WeepOctoboltTuning.ColBrightVec);
				fx.Parameters["uColDeep"]?.SetValue(WeepOctoboltTuning.ColDeepVec);
				fx.Parameters["uColAbyss"]?.SetValue(WeepOctoboltTuning.ColAbyssVec);
				fx.Parameters["uNoiseTex"]?.SetValue(noise);
			}

			private static void DrawCenteredQuad(GraphicsDevice dev, Effect fx, Vector2 center, float halfSize)
			{
				quadScratch[0] = new VertexPositionColorTexture(new Vector3(center.X - halfSize, center.Y - halfSize, 0f), Color.White, new Vector2(0f, 0f));
				quadScratch[1] = new VertexPositionColorTexture(new Vector3(center.X + halfSize, center.Y - halfSize, 0f), Color.White, new Vector2(1f, 0f));
				quadScratch[2] = new VertexPositionColorTexture(new Vector3(center.X - halfSize, center.Y + halfSize, 0f), Color.White, new Vector2(0f, 1f));
				quadScratch[3] = new VertexPositionColorTexture(new Vector3(center.X + halfSize, center.Y + halfSize, 0f), Color.White, new Vector2(1f, 1f));
				ApplyAndDraw(dev, fx);
			}

			private static void ApplyAndDraw(GraphicsDevice dev, Effect fx)
			{
				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					dev.DrawUserPrimitives(PrimitiveType.TriangleStrip, quadScratch, 0, 2);
				}
			}
		}
	}
}
