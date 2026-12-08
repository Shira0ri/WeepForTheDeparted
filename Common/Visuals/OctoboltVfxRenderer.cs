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
	/// Handles SpriteBatch snapshot/restore (or direct pass execution), sampler/blend states, and janitoring.
	/// </summary>
	internal static class OctoboltVfxRenderer
	{
		private static readonly VertexPositionColorTexture[] quadScratch = new VertexPositionColorTexture[4];

		internal struct PassScope
		{
			private readonly SpriteBatch spriteBatch;
			private readonly GraphicsDevice device;
			private readonly ChrysosRenderState.SpriteBatchSnapshot snapshot;
			private readonly bool ownsSpriteBatch;
			private readonly BlendState origBlend;
			private readonly RasterizerState origRaster;
			private readonly DepthStencilState origDepth;
			private readonly SamplerState origS0;
			public readonly Matrix ViewProjection;

			public bool IsValid { get; }

			private PassScope(SpriteBatch sb, GraphicsDevice dev, ChrysosRenderState.SpriteBatchSnapshot snap, bool ownsSb,
				BlendState blend, RasterizerState raster, DepthStencilState depth, SamplerState s0, Matrix vp)
			{
				spriteBatch = sb;
				device = dev;
				snapshot = snap;
				ownsSpriteBatch = ownsSb;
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
				if (sb == null || dev == null || ChrysosShaderLoader.RiftNoise?.Value == null)
					return default;

				var snap = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
				sb.End();
				return BeginInternal(sb, dev, snap, ownsSb: true);
			}

			public static PassScope BeginDirect(GraphicsDevice dev)
			{
				if (Main.dedServ || dev == null || ChrysosShaderLoader.RiftNoise?.Value == null)
					return default;

				return BeginInternal(null, dev, default, ownsSb: false);
			}

			private static PassScope BeginInternal(SpriteBatch sb, GraphicsDevice dev, ChrysosRenderState.SpriteBatchSnapshot snap, bool ownsSb)
			{
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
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

				return new PassScope(sb, dev, snap, ownsSb, b, r, d, s0, view * proj);
			}

			public void DrawStarGlint(Vector2 worldCenter, float halfSize, float angle, float progress, float opacity, float seed = 0f)
			{
				Effect fx = ShaderLoader.OctoboltSlashShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetSlashCommon(fx, noise, progress, 1f, opacity, seed, angle, 0f, 0f, 1f, 1f);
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

				SetSlashCommon(fx, noise, progress, flash, opacity, seed, 0f, 0f, 0f, 1f, 1f);
				fx.CurrentTechnique = fx.Techniques["RazorBeamTech"];

				quadScratch[0] = new VertexPositionColorTexture(new Vector3(worldStart - perp, 0f), Color.White, new Vector2(0f, 0f));
				quadScratch[1] = new VertexPositionColorTexture(new Vector3(worldEnd - perp, 0f), Color.White, new Vector2(1f, 0f));
				quadScratch[2] = new VertexPositionColorTexture(new Vector3(worldStart + perp, 0f), Color.White, new Vector2(0f, 1f));
				quadScratch[3] = new VertexPositionColorTexture(new Vector3(worldEnd + perp, 0f), Color.White, new Vector2(1f, 1f));
				ApplyAndDraw(device, fx);
			}

			public void DrawCrescentArc(Vector2 worldCenter, float radius, float angle, float arcSpan, float thick, float flip,
				float progress, float flash, float opacity, float seed, float ellipseY = 1f)
			{
				Effect fx = ShaderLoader.OctoboltSlashShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f || radius <= 2f)
					return;

				SetSlashCommon(fx, noise, progress, flash, opacity, seed, angle, arcSpan, thick, flip, ellipseY);
				fx.CurrentTechnique = fx.Techniques["CrescentArcTech"];
				DrawCenteredQuad(device, fx, worldCenter, radius);
			}

			public void DrawAnimeLightningBolt(Vector2 start, Vector2 end, float halfWidth, float branchHalfWidth,
				float progress, float flash, float opacity, float seed, int jitterStep, bool includeBranches = true)
			{
				Vector2 span = end - start;
				float lenSq = span.LengthSquared();
				if (!IsValid || opacity <= 0.01f || lenSq < 64f)
					return;

				float len = MathF.Sqrt(lenSq);
				Vector2 dir = span / len;
				Vector2 perp = new(-dir.Y, dir.X);

				Span<Vector2> pts = stackalloc Vector2[7];
				pts[0] = start;
				pts[6] = end;

				float amp = MathHelper.Clamp(len * 0.105f, 8f, 24f);
				for (int i = 1; i < 6; i++)
				{
					float u = i / 6f;
					float envelope = MathF.Sin(u * MathHelper.Pi);
					float sign = (i & 1) == 0 ? 1f : -1f;
					float h = MathF.Sin(seed * 41.3f + i * 7.7f + jitterStep * 11.3f);
					float offset = sign * (0.45f + 0.55f * MathF.Abs(h)) * amp * envelope;
					pts[i] = Vector2.Lerp(start, end, u) + perp * offset;
				}

				for (int i = 0; i < 6; i++)
				{
					float segW = halfWidth * (1f - 0.30f * (i / 5f));
					Vector2 overlap = (pts[i + 1] - pts[i]).SafeNormalize(dir) * 2.5f;
					DrawRazorBeam(pts[i] - overlap, pts[i + 1] + overlap, segW, progress, flash, opacity, seed + i * 0.13f);
				}

				if (!includeBranches || branchHalfWidth <= 0.5f)
					return;

				for (int b = 0; b < 2; b++)
				{
					int nodeIdx = b == 0 ? 2 : 4;
					float branchSign = b == 0 ? 1f : -1f;
					float forkAngle = branchSign * (0.52f + 0.28f * MathF.Abs(MathF.Cos(seed * 23f + b * 4.1f + jitterStep * 3.7f)));
					Vector2 bDir = dir.RotatedBy(forkAngle);
					Vector2 bPerp = new(-bDir.Y, bDir.X);
					float bLen = len * (0.28f + 0.14f * MathF.Abs(MathF.Sin(seed * 19f + b * 2.9f)));
					Vector2 mid = pts[nodeIdx] + bDir * (bLen * 0.52f) + bPerp * (branchSign * 7f);
					Vector2 tip = pts[nodeIdx] + bDir * bLen;

					DrawRazorBeam(pts[nodeIdx], mid, branchHalfWidth, progress, flash * 0.85f, opacity * 0.88f, seed + 0.61f + b * 0.19f);
					DrawRazorBeam(mid, tip, branchHalfWidth * 0.72f, progress, flash * 0.70f, opacity * 0.72f, seed + 0.77f + b * 0.19f);
				}
			}

			public void DrawImpactShatter(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, progress, opacity, seed, tilt, 0f);
				fx.CurrentTechnique = fx.Techniques["ImpactShatterTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawMiniDomainPortal(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, progress, opacity, seed, tilt, 0f);
				fx.CurrentTechnique = fx.Techniques["MiniDomainPortalTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawCrossRiftOverlay(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed, float domainBoost)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, progress, opacity, seed, tilt, domainBoost);
				fx.CurrentTechnique = fx.Techniques["CrossRiftOverlayTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawImpactVignette(float opacity)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, Matrix.Identity, 0f, opacity, 0f, 0f, 0f);
				fx.CurrentTechnique = fx.Techniques["VignetteTech"];

				quadScratch[0] = new VertexPositionColorTexture(new Vector3(-1f, 1f, 0f), Color.White, new Vector2(0f, 0f));
				quadScratch[1] = new VertexPositionColorTexture(new Vector3(1f, 1f, 0f), Color.White, new Vector2(1f, 0f));
				quadScratch[2] = new VertexPositionColorTexture(new Vector3(-1f, -1f, 0f), Color.White, new Vector2(0f, 1f));
				quadScratch[3] = new VertexPositionColorTexture(new Vector3(1f, -1f, 0f), Color.White, new Vector2(1f, 1f));
				ApplyAndDraw(device, fx);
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
				if (ownsSpriteBatch)
					snapshot.Restore(spriteBatch);
			}

			private void SetSlashCommon(Effect fx, Texture2D noise, float progress, float flash, float opacity, float seed,
				float angle, float arcSpan, float thick, float flip, float ellipseY)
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
				fx.Parameters["uEllipseY"]?.SetValue(ellipseY);
				fx.Parameters["uColHot"]?.SetValue(WeepOctoboltTuning.ColHotVec);
				fx.Parameters["uColBright"]?.SetValue(WeepOctoboltTuning.ColBrightVec);
				fx.Parameters["uColDeep"]?.SetValue(WeepOctoboltTuning.ColDeepVec);
				fx.Parameters["uNoiseTex"]?.SetValue(noise);
			}

			private static void SetRiftCommon(Effect fx, Texture2D noise, Matrix vp, float progress, float opacity, float seed, float tilt, float domainBoost)
			{
				fx.Parameters["transformMatrix"]?.SetValue(vp);
				fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
				fx.Parameters["uSeed"]?.SetValue(seed);
				fx.Parameters["uOpacity"]?.SetValue(opacity);
				fx.Parameters["uTilt"]?.SetValue(tilt);
				fx.Parameters["uDomainBoost"]?.SetValue(domainBoost);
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
