using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Visuals
{
	public sealed partial class Ult3DRenderHandle
	{
		private static void DrawBladeGhostsAndSword(
			GraphicsDevice gd,
			Effect ultQuad,
			Matrix transformMatrix,
			SlashedDreamUltimate ult,
			Vector2 origin,
			int facing)
		{
			if (cachedUltBladeTex == null)
				return;

			gd.SamplerStates[0] = SamplerState.LinearClamp;
			VertexPositionColorTexture[] bladeQuad = new VertexPositionColorTexture[4];

			// 1. Trailing blade motion ghosts
			for (int i = 0; i < ult.BladeGhosts.Count; i++)
			{
				UltBladeGhost3D bg = ult.BladeGhosts[i];
				float life = 1f - MathHelper.Clamp(bg.Age / (float)Math.Max(1, bg.MaxAge), 0f, 1f);
				float alpha = life * life * bg.Opacity;
				if (alpha <= 0.01f)
					continue;

				gd.BlendState = BlendState.Additive;
				BuildBlade3DQuad(
					bg.Hilt3D,
					bg.Tip3D,
					bg.BroadsideNormal3D,
					bg.DrawDirection,
					origin,
					facing,
					new Color(255, 32, 62, 0) * alpha,
					widthBoost: 1.18f,
					bladeQuad);

				ApplyUltQuadPass(ultQuad, "QuadLinearTech", transformMatrix, cachedUltBladeTex, Color.White, silhouetteStrength: 0f);
				gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
			}

			// 2. Crimson/White blade aura glow pass
			float midZ = (ult.Hilt3D.Z + ult.Tip3D.Z) * 0.5f;
			float farFactor = MathHelper.Clamp(-midZ / 340f, 0f, 1f);
			float auraAlpha = ult.BladeGlowIntensity * (1f - farFactor * 0.35f);
			if (auraAlpha > 0.02f)
			{
				gd.BlendState = BlendState.Additive;
				Color auraCol = Color.Lerp(new Color(255, 28, 56, 0), new Color(255, 225, 235, 0), MathHelper.Clamp(auraAlpha - 0.5f, 0f, 0.8f)) * auraAlpha;
				BuildBlade3DQuad(
					ult.Hilt3D,
					ult.Tip3D,
					ult.BladeBroadsideNormal3D,
					ult.VisualDrawDirection,
					origin,
					facing,
					auraCol,
					widthBoost: 1.24f,
					bladeQuad);

				ApplyUltQuadPass(ultQuad, "QuadLinearTech", transformMatrix, cachedUltBladeTex, Color.White, silhouetteStrength: 0f);
				gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
			}

			// 3. Main perspective-warped 3D Odachi sprite
			gd.BlendState = BlendState.AlphaBlend;
			Color mainTint = Color.Lerp(Color.White, new Color(165, 115, 145), farFactor * 0.45f);
			BuildBlade3DQuad(
				ult.Hilt3D,
				ult.Tip3D,
				ult.BladeBroadsideNormal3D,
				ult.VisualDrawDirection,
				origin,
				facing,
				mainTint,
				widthBoost: 1.0f,
				bladeQuad);

			ApplyUltQuadPass(ultQuad, "QuadLinearTech", transformMatrix, cachedUltBladeTex, Color.White, silhouetteStrength: 0f);
			gd.DrawUserPrimitives(PrimitiveType.TriangleStrip, bladeQuad, 0, 2);
		}

		/// <summary>
		/// Projects NaughtUltBlade.png (180x180, grip at (27,155), tip at (172,8)) into a 3D perspective quad
		/// so the blade naturally swells when whipping toward +Z and foreshortens/tapers into -Z.
		/// </summary>
		private static void BuildBlade3DQuad(
			UltCoord3D hilt3D,
			UltCoord3D tip3D,
			UltCoord3D broadsideNormal3D,
			int drawDirection,
			Vector2 origin,
			int facing,
			Color vertexColor,
			float widthBoost,
			VertexPositionColorTexture[] verts)
		{
			// NaughtUltBlade.png (180x180): grip=(27,155), tip=(172,8)
			const float texSize = 180f;
			Vector2 tGrip = new(27f, 155f);
			Vector2 tTip = new(172f, 8f);
			Vector2 dTex = tTip - tGrip; // (145, -147)
			float dTexLen = dTex.Length(); // ~206.48px
			Vector2 dTexNorm = dTex / dTexLen;
			Vector2 nTex = new(-dTexNorm.Y, dTexNorm.X); // perpendicular in texture pixel space

			// Normalize broadside normal perpendicular to blade axis in 3D
			UltCoord3D bladeDir3D = (tip3D - hilt3D).SafeNormalize(new UltCoord3D(drawDirection, 0.2f, 0f));
			UltCoord3D orthoSide3D = broadsideNormal3D - bladeDir3D * (broadsideNormal3D.F * bladeDir3D.F + broadsideNormal3D.U * bladeDir3D.U + broadsideNormal3D.Z * bladeDir3D.Z);
			orthoSide3D = orthoSide3D.SafeNormalize(new UltCoord3D(0f, 1f, 0f));

			float spriteScaleRatio = (tip3D - hilt3D).Length() / dTexLen;
			float sideFlip = drawDirection < 0 ? -1f : 1f;

			// Map the 4 texture corners (0,0), (180,0), (0,180), (180,180)
			for (int k = 0; k < 4; k++)
			{
				float px = (k % 2 == 0) ? 0f : texSize;
				float py = (k < 2) ? 0f : texSize;

				Vector2 relTex = new Vector2(px, py) - tGrip;
				float alongFrac = Vector2.Dot(relTex, dTexNorm) / dTexLen;
				float acrossPx = -Vector2.Dot(relTex, nTex) * sideFlip * spriteScaleRatio * widthBoost;

				UltCoord3D corner3D = UltCoord3D.Lerp(hilt3D, tip3D, alongFrac) + orthoSide3D * acrossPx;
				Vector2 corner2D = Ult3DProjection.Project(corner3D, origin, facing, out _);

				// Ensure blade never collapses to 0px thickness on pure Z edge-on frames
				Vector2 hilt2D = Ult3DProjection.Project(hilt3D, origin, facing, out float hiltPersp);
				Vector2 tip2D = Ult3DProjection.Project(tip3D, origin, facing, out _);
				Vector2 axis2D = tip2D - hilt2D;
				if (axis2D.LengthSquared() > 4f)
				{
					Vector2 perp2D = Vector2.Normalize(new Vector2(-axis2D.Y, axis2D.X));
					Vector2 spinePoint = Vector2.Lerp(hilt2D, tip2D, alongFrac);
					float signedOffset = Vector2.Dot(corner2D - spinePoint, perp2D);
					float minHalfPx = Math.Abs(acrossPx) * hiltPersp * 0.22f;
					if (Math.Abs(signedOffset) < minHalfPx)
					{
						float sign = signedOffset >= 0f ? 1f : -1f;
						if (Math.Abs(signedOffset) < 0.01f)
							sign = (Vector2.Dot(relTex, nTex) * sideFlip) >= 0f ? 1f : -1f;
						corner2D = spinePoint + perp2D * (sign * minHalfPx);
					}
				}

				verts[k] = new VertexPositionColorTexture(new Vector3(corner2D, 0f), vertexColor, new Vector2(px / texSize, py / texSize));
			}
		}

		private static void DrawSheathAndHilt3D(SpriteBatch sb, SlashedDreamUltimate ult, Vector2 origin, int facing)
		{
			if (cachedSheathTex == null)
				return;

			Texture2D hiltTex = cachedHiltTex ?? cachedUltBladeTex;
			if (hiltTex == null)
				return;

			Vector2 playerWorld = Ult3DProjection.Project(ult.PlayerPos3D, origin, facing, out float perspScale);
			Vector2 drawOrigin = new(90f, 90f);
			int dir = ult.VisualDrawDirection >= 0 ? 1 : -1;
			SpriteEffects effects = dir < 0 ? SpriteEffects.FlipHorizontally : SpriteEffects.None;

			float baseAngle = MathHelper.ToRadians(205f);
			float sheathRot = dir > 0 ? baseAngle : -baseAngle;
			Vector2 slideDir = new(dir * 0.94f, -0.34f * ult.Owner.gravDir);
			Vector2 hipOffset = new Vector2(dir * -6f, 2f * ult.Owner.gravDir) * perspScale;
			Vector2 sheathWorldPos = playerWorld + hipOffset;
			Vector2 sheathScreenPos = sheathWorldPos - Main.screenPosition;

			float slideDist = ult.CurrentSheathSlideDist * perspScale;
			float slideProgress = MathHelper.Clamp(slideDist / (22f * Math.Max(0.25f, perspScale)), 0f, 1f);
			Vector2 hiltScreenPos = sheathScreenPos + slideDir * slideDist;

			float scale = 0.95f * perspScale;
			Color bladeAura = Color.Lerp(new Color(255, 30, 45, 0), new Color(255, 230, 245, 0), slideProgress);

			sb.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

			// 1. Emerging / retracting hilt underneath scabbard mouth
			sb.Draw(hiltTex, hiltScreenPos, null, Color.White, sheathRot, drawOrigin, scale, effects, 0f);
			if (slideProgress > 0.05f)
			{
				sb.Draw(hiltTex, hiltScreenPos, null, bladeAura * (0.85f * slideProgress), sheathRot, drawOrigin, scale * 1.10f, effects, 0f);
			}

			// 2. Scabbard body on top
			sb.Draw(cachedSheathTex, sheathScreenPos, null, Color.White, sheathRot, drawOrigin, scale, effects, 0f);

			sb.End();
		}
	}
}
