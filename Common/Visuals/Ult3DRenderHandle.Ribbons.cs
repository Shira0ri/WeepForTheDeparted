using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
	public sealed partial class Ult3DRenderHandle
	{
		private static void DrawSlashRibbonsSplit(
			GraphicsDevice gd,
			Matrix transformMatrix,
			SlashedDreamUltimate ult,
			Vector2 origin,
			int facing,
			float playerZ,
			bool drawNearHalf)
		{
			Effect fx = ChrysosShaderLoader.SlashShader?.Value;
			if (fx == null || cachedBrushTex == null || cachedNoiseTex == null || ult.ActiveRibbons.Count == 0)
				return;

			gd.BlendState = BlendState.AlphaBlend;
			gd.RasterizerState = RasterizerState.CullNone;
			gd.DepthStencilState = DepthStencilState.None;
			gd.Textures[0] = cachedBrushTex;
			gd.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
			gd.Textures[1] = cachedNoiseTex;
			gd.SamplerStates[1] = SamplerState.LinearWrap;

			fx.Parameters["uWorldViewProjection"]?.SetValue(transformMatrix);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uFarSel"]?.SetValue(0f);
			fx.Parameters["uFarDim"]?.SetValue(0f);
			fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
			fx.Parameters["uFrontGlow"]?.SetValue(0.85f);
			fx.Parameters["uFlip"]?.SetValue(1f);
			fx.Parameters["uGlint"]?.SetValue(0f);
			fx.Parameters["uColBurn"]?.SetValue(new Vector3(1.15f, 0.24f, 0.36f));

			for (int r = 0; r < ult.ActiveRibbons.Count; r++)
			{
				UltSlashRibbon3D rib = ult.ActiveRibbons[r];
				float progress = MathHelper.Clamp(rib.Age / (float)Math.Max(1, rib.MaxAge), 0f, 1f);
				if (progress >= 1f)
					continue;

				float opacity = (1f - progress * progress) * rib.Opacity;
				if (opacity <= 0.01f)
					continue;

				SampleRibbonGeometry(in rib, origin, facing, playerZ);
				var activeVerts = drawNearHalf ? nearRibbonVertsScratch : farRibbonVertsScratch;
				if (activeVerts.Count < 3)
					continue;

				ApplyRibbonShaderParams(fx, in rib, progress, opacity, drawNearHalf);

				if (ribbonDrawBuffer.Length < activeVerts.Count)
					ribbonDrawBuffer = new ChrysosVertex2D[activeVerts.Count];
				activeVerts.CopyTo(ribbonDrawBuffer);

				int primCount = activeVerts.Count / 3;
				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					gd.DrawUserPrimitives(PrimitiveType.TriangleList, ribbonDrawBuffer, 0, primCount);
				}
			}

			gd.Textures[1] = null;
			gd.SamplerStates[1] = SamplerState.LinearClamp;
		}

		private static void SampleRibbonGeometry(in UltSlashRibbon3D rib, Vector2 origin, int facing, float playerZ)
		{
			const int Samples = 34;

			farRibbonVertsScratch.Clear();
			nearRibbonVertsScratch.Clear();

			Vector2 prevOuter = Vector2.Zero;
			Vector2 prevInner = Vector2.Zero;
			float prevU = 0f;
			float prevZ = 0f;

			for (int i = 0; i < Samples; i++)
			{
				float u = i / (float)(Samples - 1);
				float phi = MathHelper.Lerp(rib.StartAngle, rib.EndAngle, u);
				float radius = MathHelper.Lerp(rib.RadiusStart, rib.RadiusEnd, u);
				float width = MathHelper.Lerp(rib.WidthStart, rib.WidthEnd, u);

				float cosP = MathF.Cos(phi);
				float sinP = MathF.Sin(phi);
				UltCoord3D radialDir = (rib.AxisU3D * cosP + rib.AxisV3D * sinP).SafeNormalize(new UltCoord3D(1f, 0f, 0f));

				UltCoord3D outer3D = rib.Center3D + radialDir * radius;
				outer3D.Z += rib.ZBiasEnd * u;

				float innerRadius = Math.Max(10f, radius - width);
				UltCoord3D inner3D = rib.Center3D + radialDir * innerRadius;
				inner3D.Z += rib.ZBiasEnd * u;

				Vector2 outer2D = Ult3DProjection.Project(outer3D, origin, facing, out float perspOut);
				Vector2 inner2D = Ult3DProjection.Project(inner3D, origin, facing, out _);

				// Keep visible ribbon thickness even if a slice turns momentarily edge-on
				Vector2 delta = inner2D - outer2D;
				float minPx = width * perspOut * 0.32f;
				if (delta.LengthSquared() < minPx * minPx)
				{
					Vector2 center2D = Ult3DProjection.Project(rib.Center3D, origin, facing, out _);
					Vector2 fallbackDir = (center2D - outer2D).SafeNormalize(new Vector2(0f, 1f));
					inner2D = outer2D + fallbackDir * minPx;
				}

				float sampleZ = (outer3D.Z + inner3D.Z) * 0.5f;

				if (i > 0)
				{
					float segMidZ = (prevZ + sampleZ) * 0.5f;
					var targetList = segMidZ >= playerZ ? nearRibbonVertsScratch : farRibbonVertsScratch;

					// TexCoords.y = 0.50f on outer razor edge (h=0), 1.00f on inner brush-torn tail (h=1)
					var v0 = new ChrysosVertex2D(prevOuter, Color.White, new Vector3(prevU, 0.50f, 1f));
					var v1 = new ChrysosVertex2D(outer2D, Color.White, new Vector3(u, 0.50f, 1f));
					var v2 = new ChrysosVertex2D(prevInner, Color.White, new Vector3(prevU, 1.00f, 1f));
					var v3 = new ChrysosVertex2D(inner2D, Color.White, new Vector3(u, 1.00f, 1f));

					targetList.Add(v0);
					targetList.Add(v1);
					targetList.Add(v2);

					targetList.Add(v1);
					targetList.Add(v3);
					targetList.Add(v2);
				}

				prevOuter = outer2D;
				prevInner = inner2D;
				prevU = u;
				prevZ = sampleZ;
			}
		}

		private static void ApplyRibbonShaderParams(Effect fx, in UltSlashRibbon3D rib, float progress, float opacity, bool drawNearHalf)
		{
			float sweepT = MathHelper.Clamp(rib.Age / (float)Math.Max(1, rib.SweepFrames), 0f, 1f);
			float sweep = Ult3DProjection.EaseOutCubic(sweepT);
			float erode = Math.Max(0f, (progress - 0.36f) / 0.64f);
			float tailErode = progress * (rib.IsPreemptive ? 0.90f : 0.68f);
			float flash = rib.IsPreemptive
				? 0f
				: MathHelper.Clamp(MathF.Sin(MathHelper.Clamp(sweepT * 1.15f, 0f, 1f) * MathHelper.Pi) * 0.90f, 0f, 1f);
			float farDarken = drawNearHalf ? 0f : MathHelper.Clamp(0.22f + rib.DepthDimBias, 0f, 0.45f);
			float palDim = drawNearHalf ? 1.0f : 0.78f;

			fx.Parameters["uMode"]?.SetValue(1f); // Linear/ribbon UV mode along sampled 3D strip
			fx.Parameters["uSweep"]?.SetValue(sweep);
			fx.Parameters["uErode"]?.SetValue(erode);
			fx.Parameters["uTailErode"]?.SetValue(tailErode);
			fx.Parameters["uFlash"]?.SetValue(flash);
			fx.Parameters["uFlowPhase"]?.SetValue(progress * 0.45f);
			fx.Parameters["uColorShift"]?.SetValue(farDarken);
			fx.Parameters["uOpacity"]?.SetValue(opacity);
			fx.Parameters["uSeed"]?.SetValue(rib.Seed);
			fx.Parameters["uThick"]?.SetValue(rib.Thick);
			fx.Parameters["uRazorTailWiden"]?.SetValue(rib.RazorWiden);

			if (rib.IsPreemptive)
			{
				Vector3 hot = new Vector3(0.95f, 0.72f, 0.80f) * palDim;
				fx.Parameters["uColHot"]?.SetValue(hot);
				fx.Parameters["uColBright"]?.SetValue(new Vector3(0.88f, 0.14f, 0.30f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.48f, 0.04f, 0.18f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDark"]?.SetValue(new Vector3(0.14f, 0.01f, 0.05f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColGlint"]?.SetValue(hot);
			}
			else if (rib.IsResurge)
			{
				Vector3 hot = new Vector3(1.15f, 1.04f, 1.08f) * palDim;
				fx.Parameters["uColHot"]?.SetValue(hot);
				fx.Parameters["uColBright"]?.SetValue(new Vector3(1.08f, 0.16f, 0.28f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.76f, 0.04f, 0.16f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDark"]?.SetValue(new Vector3(0.22f, 0.01f, 0.04f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColGlint"]?.SetValue(hot);
			}
			else
			{
				Vector3 hot = new(1.02f, 0.94f, 0.96f);
				hot *= palDim;
				fx.Parameters["uColHot"]?.SetValue(hot);
				fx.Parameters["uColBright"]?.SetValue(new Vector3(1.00f, 0.12f, 0.25f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.70f, 0.04f, 0.14f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDark"]?.SetValue(new Vector3(0.20f, 0.01f, 0.04f) * palDim * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColGlint"]?.SetValue(hot);
			}
		}

		private static readonly ChrysosVertex2D[] seamQuadScratch = new ChrysosVertex2D[4];

		private static void DrawCleavedSeams(GraphicsDevice gd, Matrix transformMatrix, SlashedDreamUltimate ult)
		{
			Effect fx = ChrysosShaderLoader.SlashShader?.Value;
			if (fx == null || cachedBrushTex == null || cachedNoiseTex == null || ult.ActiveSeams.Count == 0)
				return;

			gd.BlendState = BlendState.AlphaBlend;
			gd.RasterizerState = RasterizerState.CullNone;
			gd.DepthStencilState = DepthStencilState.None;
			gd.Textures[0] = cachedBrushTex;
			gd.SamplerStates[0] = ChrysosRenderState.LinearWrapUClampV;
			gd.Textures[1] = cachedNoiseTex;
			gd.SamplerStates[1] = SamplerState.LinearWrap;

			fx.Parameters["uWorldViewProjection"]?.SetValue(transformMatrix);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uFarSel"]?.SetValue(0f);
			fx.Parameters["uFarDim"]?.SetValue(0f);
			fx.Parameters["uFarDirLocal"]?.SetValue(new Vector2(0f, -1f));
			fx.Parameters["uFlip"]?.SetValue(1f);
			fx.Parameters["uGlint"]?.SetValue(0f);
			fx.Parameters["uColBurn"]?.SetValue(new Vector3(1.15f, 0.24f, 0.36f));

			for (int i = 0; i < ult.ActiveSeams.Count; i++)
			{
				UltCleaveSeam3D seam = ult.ActiveSeams[i];
				float progress = MathHelper.Clamp(seam.Age / (float)Math.Max(1, seam.MaxAge), 0f, 1f);
				if (!seam.PersistUntilSnap && progress >= 1f)
					continue;

				float sweep = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(seam.Age / 3f, 0f, 1f));
				float flash = MathHelper.Clamp(1f - seam.Age / 5f, 0f, 1f);
				float erode = seam.PersistUntilSnap ? MathHelper.Clamp((progress - 0.55f) * 0.45f, 0f, 0.25f) : Math.Max(0f, (progress - 0.35f) * 1.45f);
				float opacity = seam.PersistUntilSnap ? MathHelper.Lerp(1.0f, 0.62f, MathHelper.Clamp(seam.Age / 28f, 0f, 1f)) : (1f - progress * progress);

				Vector2 dir = seam.Angle.ToRotationVector2();
				Vector2 perp = new(-dir.Y, dir.X);
				float widthScale = seam.PersistUntilSnap
					? MathHelper.Lerp(1.15f, 0.38f, Ult3DProjection.EaseOutCubic(MathHelper.Clamp(seam.Age / 22f, 0f, 1f)))
					: MathHelper.Lerp(1.0f, 0.28f, progress);

				Vector2 start = seam.WorldCenter - dir * seam.HalfLength;
				Vector2 end = seam.WorldCenter + dir * seam.HalfLength;
				Vector2 halfPerp = perp * (seam.HalfWidth * widthScale);

				fx.Parameters["uMode"]?.SetValue(1f);
				fx.Parameters["uSweep"]?.SetValue(sweep);
				fx.Parameters["uErode"]?.SetValue(erode);
				fx.Parameters["uTailErode"]?.SetValue(0f);
				fx.Parameters["uFlash"]?.SetValue(flash);
				fx.Parameters["uFlowPhase"]?.SetValue(0f);
				fx.Parameters["uColorShift"]?.SetValue(seam.PersistUntilSnap ? 0.12f : 0.25f * progress);
				fx.Parameters["uOpacity"]?.SetValue(opacity);
				fx.Parameters["uSeed"]?.SetValue(seam.Seed);
				fx.Parameters["uThick"]?.SetValue(seam.PersistUntilSnap ? 0.56f : 0.46f);
				fx.Parameters["uFrontGlow"]?.SetValue(1.1f);
				fx.Parameters["uRazorTailWiden"]?.SetValue(0.35f);
				Vector3 seamHot = new(1.25f, 1.15f, 1.18f);
				fx.Parameters["uColHot"]?.SetValue(seamHot);
				fx.Parameters["uColBright"]?.SetValue(new Vector3(1.05f, 0.14f, 0.26f) * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.70f, 0.03f, 0.14f) * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColDark"]?.SetValue(new Vector3(0.18f, 0.01f, 0.04f) * NihilityDomainSystem.FallbackRed);
				fx.Parameters["uColGlint"]?.SetValue(seamHot);

				seamQuadScratch[0] = new ChrysosVertex2D(start - halfPerp, Color.White, new Vector3(0f, 0f, 1f));
				seamQuadScratch[1] = new ChrysosVertex2D(end - halfPerp, Color.White, new Vector3(1f, 0f, 1f));
				seamQuadScratch[2] = new ChrysosVertex2D(start + halfPerp, Color.White, new Vector3(0f, 1f, 1f));
				seamQuadScratch[3] = new ChrysosVertex2D(end + halfPerp, Color.White, new Vector3(1f, 1f, 1f));

				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, seamQuadScratch, 0, 2);
				}
			}

			gd.Textures[1] = null;
			gd.SamplerStates[1] = SamplerState.LinearClamp;
		}

		private static void DrawGleamFlashes(SpriteBatch sb, SlashedDreamUltimate ult)
		{
			if (ult.ActiveGleams.Count == 0)
				return;

			Texture2D flareTex = TextureAssets.Extra[ExtrasID.SharpTears]?.Value;
			Texture2D glowTex = TextureAssets.Extra[ExtrasID.ThePerfectGlow]?.Value;
			if (flareTex == null && glowTex == null)
				return;

			sb.Begin(SpriteSortMode.Deferred, BlendState.Additive, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, Main.GameViewMatrix.TransformationMatrix);

			for (int i = 0; i < ult.ActiveGleams.Count; i++)
			{
				UltGleamFlash3D g = ult.ActiveGleams[i];
				if (g.Alpha <= 0.002f)
					continue;

				Vector2 screenPos = g.WorldPos - Main.screenPosition;
				float a = g.Alpha;
				float sc = g.Scale;

				if (glowTex != null)
				{
					Vector2 glowOrigin = glowTex.Size() * 0.5f;
					sb.Draw(glowTex, screenPos, null, new Color(255, 30, 60, 0) * (0.85f * a), 0f, glowOrigin, 0.55f * a * sc, SpriteEffects.None, 0f);
					sb.Draw(glowTex, screenPos, null, new Color(255, 240, 245, 0) * a, 0f, glowOrigin, 0.25f * a * sc, SpriteEffects.None, 0f);
				}

				if (flareTex != null)
				{
					Vector2 flareOrigin = flareTex.Size() * 0.5f;
					sb.Draw(flareTex, screenPos, null, Color.White * a, g.AxisAngle, flareOrigin, new Vector2(1.85f, 0.35f) * a * sc, SpriteEffects.None, 0f);
					sb.Draw(flareTex, screenPos, null, new Color(255, 60, 95, 0) * (0.85f * a), g.AxisAngle + MathHelper.PiOver2, flareOrigin, new Vector2(0.95f, 0.25f) * a * sc, SpriteEffects.None, 0f);
					sb.Draw(flareTex, screenPos, null, Color.White * (0.65f * a), g.AxisAngle + MathHelper.PiOver4, flareOrigin, new Vector2(0.65f, 0.20f) * a * sc, SpriteEffects.None, 0f);
				}
			}

			sb.End();
		}
	}
}
