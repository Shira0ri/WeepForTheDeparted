using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class OctoboltCrossRift
	{
		private const int MaxShardCount = 16;
		private const int MaxShardSides = 5;
		private static readonly VertexPositionColorTexture[] shardVertScratch =
			new VertexPositionColorTexture[MaxShardCount * MaxShardSides * 3];

		private static float ShardHash(float a, float b)
		{
			float h = MathF.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
			return h - MathF.Floor(h);
		}

		/// <summary>
		/// Evaluates deterministic 10-16 jagged vector polygon reality shards with 3-phase kinematics
		/// (Burst -> Zero-G Drift -> Gravity Implosion) into a zero-GC batched TriangleList buffer.
		/// Optionally outputs live world centers for perimeter-to-shard lightning arcs.
		/// </summary>
		private int BuildShardBatch(
			float visualHalf,
			out VertexPositionColorTexture[] vertices,
			Span<Vector2> outLiveCenters,
			out int liveCenterCount)
		{
			vertices = shardVertScratch;
			liveCenterCount = 0;

			int shardCount = Math.Clamp(WeepOctoboltTuning.RiftShardCounts[Math.Clamp(tier - 1, 0, 2)], 1, MaxShardCount);
			float invHalf = 1f / MathF.Max(visualHalf, 1f);
			int vertCursor = 0;

			Span<Vector2> worldPts = stackalloc Vector2[MaxShardSides];

			for (int i = 0; i < shardCount; i++)
			{
				float s0 = ShardHash(seed * 97.3f + i * 1.37f, 11.1f);
				float s1 = ShardHash(seed * 53.7f + i * 2.13f, 23.7f);
				float s2 = ShardHash(seed * 71.9f + i * 3.19f, 37.3f);
				float s3 = ShardHash(seed * 41.1f + i * 4.71f, 59.9f);

				// Staggered Burst (T6-T20) -> Zero-G Drift (T20-T94) -> Gravity Implosion (T94-T115)
				float burstStart = WeepOctoboltTuning.RiftPortalStartTick + s0 * 3.5f;
				float burstT = MathHelper.Clamp((timer - burstStart) / 14f, 0f, 1f);
				if (burstT <= 0.001f)
					continue;

				float implodeStart = WeepOctoboltTuning.RiftCollapseStartTick + s1 * WeepOctoboltTuning.RiftShardImplodeStagger;
				float implodeT = MathHelper.Clamp((timer - implodeStart) / WeepOctoboltTuning.RiftShardImplodeDuration, 0f, 1f);
				if (implodeT >= 0.999f)
					continue;

				float burstEase = 1f - MathF.Pow(1f - burstT, 3f);
				float holdAge = MathF.Max(0f, timer - (burstStart + 14f));
				float implodePull = implodeT * implodeT * implodeT;

				// Quadrant-balanced angular scatter avoiding overlapping the center event horizon
				float baseAng = tiltAngle + MathHelper.TwoPi * (i + 0.5f) / shardCount + (s1 - 0.5f) * (MathHelper.TwoPi / shardCount) * 0.55f;
				Vector2 radialDir = baseAng.ToRotationVector2();
				Vector2 perpDir = new(-radialDir.Y, radialDir.X);

				float initDist = visualHalf * (0.34f + 0.14f * s2);
				float restDist = visualHalf * (0.66f + 0.34f * s0);
				float driftDist = holdAge * (0.14f + 0.16f * s3);
				float zeroGBob = MathF.Sin(holdAge * (0.045f + 0.03f * s2) + s3 * MathHelper.TwoPi) * (5f + 7f * s1);
				float zeroGTang = MathF.Cos(holdAge * (0.038f + 0.025f * s0) + s1 * MathHelper.TwoPi) * (4f + 6f * s2);

				// Subtle gravitational shudder right before implosion
				float shudderEnv = MathHelper.Clamp((timer - (WeepOctoboltTuning.RiftCollapseStartTick - 8f)) / 8f, 0f, 1f) * (1f - implodeT);
				float shudder = shudderEnv * MathF.Sin(timer * 1.9f + i * 4.7f) * 3.5f;

				float currentDist = (MathHelper.Lerp(initDist, restDist, burstEase) + driftDist + zeroGBob + shudder) * (1f - implodePull);
				Vector2 shardCenter = Projectile.Center + radialDir * currentDist + perpDir * (zeroGTang * (1f - implodePull));

				// Shard scale pops on burst, holds steady, then snaps into singularity
				float scalePop = MathHelper.Lerp(0.18f, 1f, MathF.Min(1f, burstT * 1.8f));
				float scaleCollapse = 1f - MathF.Pow(implodeT, 2.2f);
				float shardScale = scalePop * scaleCollapse;
				if (shardScale <= 0.02f)
					continue;

				// Keep shards 100% solid opaque from first emergence through hold; scale-pop handles emergence cleanly
				float shardAlpha = 1f - ChrysosEasing.SmoothStep((implodeT - 0.88f) / 0.12f);
				if (shardAlpha <= 0.01f)
					continue;

				// Record live shard position during open/hold for perimeter lightning arcs
				if (liveCenterCount < outLiveCenters.Length && implodeT < 0.45f && currentDist > visualHalf * 0.56f)
					outLiveCenters[liveCenterCount++] = shardCenter;

				// Spin fast during burst, then lazy zero-G tumble, then align radially during implosion
				float spinSign = (i & 1) == 0 ? 1f : -1f;
				float rot = baseAng + (s2 - 0.5f) * 1.8f + spinSign * (burstEase * 0.65f + holdAge * (0.0045f + 0.0055f * s3));

				// Broadened angular reality shard dimensions so Domain sky, stars, rain & water floor read clearly inside
				float lenMajor = visualHalf * (0.118f + 0.078f * s3) * shardScale;
				float lenMinor = lenMajor * (0.48f + 0.26f * s1);
				float radialStretch = 1f + implodePull * 0.85f;
				float radialSquash = 1f - implodePull * 0.45f;
				float shadowPad = WeepOctoboltTuning.RiftShardShadowPadPx * shardScale;

				int sides = (i % 3 == 0) ? 5 : 4;
				float cosR = MathF.Cos(rot);
				float sinR = MathF.Sin(rot);

				for (int v = 0; v < sides; v++)
				{
					float vHash = ShardHash(i * 17.3f + v * 5.9f, seed * 83.1f);
					float vAng = MathHelper.TwoPi * v / sides + (vHash - 0.5f) * 0.42f;
					float rMul = 0.74f + 0.44f * ShardHash(v * 13.1f + seed * 29.7f, i * 7.3f);

					float lx = MathF.Cos(vAng) * lenMajor * rMul;
					float ly = MathF.Sin(vAng) * lenMinor * rMul;
					Vector2 localWorld = new(lx * cosR - ly * sinR, lx * sinR + ly * cosR);

					if (implodePull > 0.001f)
					{
						float along = Vector2.Dot(localWorld, radialDir);
						float across = Vector2.Dot(localWorld, perpDir);
						localWorld = radialDir * (along * radialStretch) + perpDir * (across * radialSquash);
					}

					// Pad outer perimeter outward so the outer dark-ink reality shadow rim never eats into the Domain window
					float localLen = localWorld.Length();
					if (localLen > 0.001f)
						localWorld += (localWorld / localLen) * shadowPad;

					worldPts[v] = shardCenter + localWorld;
				}

				EmitShardPolygon(i, sides, shardCenter, worldPts, invHalf, s2, shardAlpha, ref vertCursor);
			}

			return vertCursor / 3;
		}

		private void EmitShardPolygon(
			int shardIndex,
			int sides,
			Vector2 shardCenter,
			ReadOnlySpan<Vector2> worldPts,
			float invHalf,
			float shimmerSeed,
			float shardAlpha,
			ref int vertCursor)
		{
			Span<float> triAlts = stackalloc float[MaxShardSides];
			byte shimmerByte = (byte)Math.Clamp((int)(shimmerSeed * 255f), 0, 255);
			byte alphaByte = (byte)Math.Clamp((int)(shardAlpha * 255f), 0, 255);
			Vector2 centerSkyUV = (shardCenter - Projectile.Center) * invHalf;

			// Normalize centroid Color.R by alt_v / maxAlt so screen-space edgeGrad (1 / (maxAlt * zoom))
			// is uniform across every triangle of the shard -> zero shadowW corner discontinuity.
			float maxAlt = 0.001f;
			for (int v = 0; v < sides; v++)
			{
				Vector2 aLocal = worldPts[v] - shardCenter;
				Vector2 bLocal = worldPts[(v + 1) % sides] - shardCenter;
				float edgeLen = Vector2.Distance(aLocal, bLocal);
				float alt = MathF.Abs(aLocal.X * bLocal.Y - aLocal.Y * bLocal.X) / MathF.Max(edgeLen, 0.001f);
				triAlts[v] = alt;
				if (alt > maxAlt)
					maxAlt = alt;
			}

			for (int v = 0; v < sides; v++)
			{
				int next = (v + 1) % sides;
				byte facetByte = (byte)Math.Clamp((int)((0.20f + 0.80f * ShardHash(shardIndex * 3.1f + v * 9.7f, seed * 41f)) * 255f), 0, 255);
				byte centerR = (byte)Math.Clamp((int)MathF.Round(255f * (triAlts[v] / maxAlt)), 1, 255);

				Color cCenter = new(centerR, facetByte, shimmerByte, alphaByte);
				Color cEdge = new(0, facetByte, shimmerByte, alphaByte);
				Vector2 pA = worldPts[v];
				Vector2 pB = worldPts[next];

				shardVertScratch[vertCursor++] = new VertexPositionColorTexture(new Vector3(shardCenter, 0f), cCenter, centerSkyUV);
				shardVertScratch[vertCursor++] = new VertexPositionColorTexture(new Vector3(pA, 0f), cEdge, (pA - Projectile.Center) * invHalf);
				shardVertScratch[vertCursor++] = new VertexPositionColorTexture(new Vector3(pB, 0f), cEdge, (pB - Projectile.Center) * invHalf);
			}
		}
	}
}
