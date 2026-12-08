using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.Visuals
{
	internal static partial class OctoboltVfxRenderer
	{
		internal partial struct PassScope
		{
			public void DrawImpactShatter(Vector2 worldCenter, float halfSize, float tilt, float progress, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, progress, opacity, seed, tilt, Vector4.Zero);
				fx.CurrentTechnique = fx.Techniques["ImpactShatterTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawMiniDomainPortal(Vector2 worldCenter, float halfSize, float tilt, Vector4 phase, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase);
				fx.CurrentTechnique = fx.Techniques["MiniDomainPortalTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawPortalShards(VertexPositionColorTexture[] vertices, int triangleCount, float tilt, Vector4 phase,
				float opacity, float seed, float shardPass)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f || triangleCount <= 0)
					return;

				SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase);
				fx.CurrentTechnique = fx.Techniques[shardPass < 0.5f ? "PortalShardSkyTech" : "PortalShardCrystalTech"];
				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, 0, triangleCount);
				}
			}

			public void DrawCrossRiftOverlay(Vector2 worldCenter, float halfSize, float tilt, Vector4 phase, float opacity, float seed)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, ViewProjection, 0f, opacity, seed, tilt, phase);
				fx.CurrentTechnique = fx.Techniques["CrossRiftOverlayTech"];
				DrawCenteredQuad(device, fx, worldCenter, halfSize);
			}

			public void DrawImpactVignette(float opacity)
			{
				Effect fx = ShaderLoader.OctoboltRiftShader;
				Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
				if (!IsValid || fx == null || noise == null || opacity <= 0.01f)
					return;

				SetRiftCommon(fx, noise, Matrix.Identity, 0f, opacity, 0f, 0f, Vector4.Zero);
				fx.CurrentTechnique = fx.Techniques["VignetteTech"];

				quadScratch[0] = new VertexPositionColorTexture(new Vector3(-1f, 1f, 0f), Color.White, new Vector2(0f, 0f));
				quadScratch[1] = new VertexPositionColorTexture(new Vector3(1f, 1f, 0f), Color.White, new Vector2(1f, 0f));
				quadScratch[2] = new VertexPositionColorTexture(new Vector3(-1f, -1f, 0f), Color.White, new Vector2(0f, 1f));
				quadScratch[3] = new VertexPositionColorTexture(new Vector3(1f, -1f, 0f), Color.White, new Vector2(1f, 1f));
				ApplyAndDraw(device, fx);
			}

			private static void SetRiftCommon(Effect fx, Texture2D noise, Matrix vp, float progress, float opacity,
				float seed, float tilt, Vector4 phase)
			{
				fx.Parameters["transformMatrix"]?.SetValue(vp);
				fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				fx.Parameters["uProgress"]?.SetValue(MathHelper.Clamp(progress, 0f, 1f));
				fx.Parameters["uSeed"]?.SetValue(seed);
				fx.Parameters["uOpacity"]?.SetValue(opacity);
				fx.Parameters["uTilt"]?.SetValue(tilt);
				fx.Parameters["uPhase"]?.SetValue(phase);
				fx.Parameters["uColHot"]?.SetValue(WeepOctoboltTuning.ColHotVec);
				fx.Parameters["uColBright"]?.SetValue(WeepOctoboltTuning.ColBrightVec);
				fx.Parameters["uColDeep"]?.SetValue(WeepOctoboltTuning.ColDeepVec);
				fx.Parameters["uColAbyss"]?.SetValue(WeepOctoboltTuning.ColAbyssVec);
				fx.Parameters["uNoiseTex"]?.SetValue(noise);
			}
		}
	}
}
