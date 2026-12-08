using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class OctoboltCrossRift
	{
		// All rendering is coordinated split-depth by OctoboltPortalRenderSystem (NPCsOverTiles + BeforePlayers)
		// so boss-scale 520-820 px visuals never suffer vanilla tiny-hitbox offscreen culling pop-out.
		public override bool PreDraw(ref Color lightColor) => false;

		private bool TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out int riftAge)
		{
			int start = WeepOctoboltTuning.RiftPortalStartTick;
			if (!initialized || timer < start || timer >= WeepOctoboltTuning.RiftLifetime)
			{
				phase = Vector4.Zero;
				riftOpacity = 0f;
				riftAge = 0;
				return false;
			}

			riftAge = timer - start;

			// 12-tick rip-open (T5..T18) with snappy overshoot + gentle cosmic breathing during 76t hold
			float ripNorm = MathHelper.Clamp((timer - start) / (float)Math.Max(1, WeepOctoboltTuning.RiftRipOpenEndTick - start), 0f, 1f);
			float openEase = 1f - MathF.Pow(1f - ripNorm, 3f);
			float overshoot = MathF.Sin(ripNorm * MathHelper.Pi) * 0.045f;
			float breathe = ripNorm >= 1f ? MathF.Sin(riftAge * 0.085f + seed * MathHelper.TwoPi) * 0.016f : 0f;
			float openEnv = MathHelper.Clamp(openEase + overshoot + breathe, 0.05f, 1.06f);

			// 26-tick collapse (T94..T120)
			float collapseT = MathHelper.Clamp(
				(timer - WeepOctoboltTuning.RiftCollapseStartTick) / (float)Math.Max(1, WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseStartTick),
				0f, 1f);

			// 20-tick expanding violet shockwave ring on rip-open (T6..T26)
			float shockProg = MathHelper.Clamp(
				(timer - WeepOctoboltTuning.RiftShockwaveStartTick) / (float)Math.Max(1, WeepOctoboltTuning.RiftShockwaveDuration),
				0f, 1f);

			phase = new Vector4(openEnv, collapseT, shockProg, domainBlend);
			// Lock portal at 100% solid opacity through open, hold & pinch-close; only fade at the final snap-shut
			riftOpacity = 1f - ChrysosEasing.SmoothStep((collapseT - 0.90f) / 0.10f);
			return riftOpacity > 0.005f;
		}

		internal void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope)
		{
			float portalFactor = PortalBackgroundFactor;
			if (portalFactor <= 0.01f || !TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out _))
				return;

			float visualHalf = VisualHalfSize;
			Vector2 parallax = OctoboltVfxRenderer.ComputeRiftParallax(Projectile.Center, visualHalf);
			scope.DrawMiniDomainPortal(Projectile.Center, visualHalf, tiltAngle, phase, parallax, riftOpacity * portalFactor, seed);

			int triCount = BuildShardBatch(visualHalf, out var shardVerts, Span<Vector2>.Empty, out _);
			if (triCount > 0)
				scope.DrawPortalShards(shardVerts, triCount, tiltAngle, phase, parallax, riftOpacity, seed, shardPass: 0f);
		}

		internal void DrawForegroundOverlay(ref OctoboltVfxRenderer.PassScope scope)
		{
			if (!IsAnyVisualVisible)
				return;

			float visualHalf = VisualHalfSize;

			// 1. Ticks 1-6: Bold B&W/violet X-cut impact frame + manga radial speed-lines
			if (timer <= WeepOctoboltTuning.RiftImpactTicks)
			{
				float impactProg = MathHelper.Clamp((timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1), 0f, 1f);
				scope.DrawImpactShatter(Projectile.Center, visualHalf * 1.08f, tiltAngle, impactProg, 1f, seed);
			}

			// 2. Ticks 5-120: Shattered X-rim, shockwave, shard rims/crystals & perimeter lightning
			if (TryComputeRiftPhase(out Vector4 phase, out float riftOpacity, out int riftAge))
			{
				scope.DrawCrossRiftOverlay(Projectile.Center, visualHalf, tiltAngle, phase, riftOpacity, seed);

				Span<Vector2> liveShardCenters = stackalloc Vector2[MaxShardCount];
				int triCount = BuildShardBatch(visualHalf, out var shardVerts, liveShardCenters, out int liveShardCount);
				if (triCount > 0)
					scope.DrawPortalShards(shardVerts, triCount, tiltAngle, phase, Vector2.Zero, riftOpacity, seed, shardPass: 1f);

				DrawPerimeterAnimeLightning(ref scope, visualHalf, phase, riftOpacity, riftAge, liveShardCenters.Slice(0, liveShardCount));
			}

			// 3. Ticks 110-120: Bright 4-point collapse star glint right as shards snap into the singularity
			if (timer >= WeepOctoboltTuning.RiftCollapseGlintStartTick)
			{
				float glintDur = Math.Max(1, WeepOctoboltTuning.RiftLifetime - WeepOctoboltTuning.RiftCollapseGlintStartTick);
				float glintProg = MathHelper.Clamp((timer - WeepOctoboltTuning.RiftCollapseGlintStartTick) / glintDur, 0f, 1f);
				scope.DrawStarGlint(Projectile.Center, visualHalf * 0.56f, tiltAngle + 0.14f, glintProg, 1f, seed + 0.41f);
				scope.DrawStarGlint(Projectile.Center, visualHalf * 0.30f, tiltAngle + MathHelper.PiOver4 + 0.14f, glintProg, 0.85f, seed + 0.83f);
			}
		}

		private void DrawPerimeterAnimeLightning(
			ref OctoboltVfxRenderer.PassScope scope,
			float visualHalf,
			Vector4 phase,
			float opacity,
			int riftAge,
			ReadOnlySpan<Vector2> liveShardCenters)
		{
			float collapseT = phase.Y;
			float lightningFade = opacity * (1f - ChrysosEasing.SmoothStep((collapseT - 0.35f) / 0.50f)) * MathHelper.Clamp(phase.X, 0f, 1f);
			if (lightningFade <= 0.02f)
				return;

			int jitterStep = riftAge / 3;
			float scaleEnv = MathHelper.Clamp(phase.X, 0.2f, 1.05f) * (1f - ChrysosEasing.SmoothStep(collapseT / 0.85f) * 0.65f);
			float flash = MathHelper.Clamp(1f - riftAge / 18f, 0f, 1f);
			float domainBoost = MathHelper.Lerp(0.92f, 1.05f, domainBlend);

			// A. 4 thin forked bolts shooting off the 4 X-tear tips (starting at outer perimeter so center stays clean!)
			Span<float> armAngles = stackalloc float[4]
			{
				tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle,
				tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle,
				tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle + MathHelper.Pi,
				tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle + MathHelper.Pi
			};

			for (int k = 0; k < 4; k++)
			{
				// Organic intermittent crackle intensity so bolts feel alive over the 76t hold
				float pulse = 0.62f + 0.38f * MathF.Abs(MathF.Sin(riftAge * 0.22f + k * 1.9f + seed * 17f));
				float jitterAng = MathF.Sin(seed * 19f + k * 3.1f + jitterStep * 1.7f) * 0.075f;
				Vector2 dir = (armAngles[k] + jitterAng).ToRotationVector2();

				float startR = visualHalf * 0.60f * scaleEnv;
				float endR = visualHalf * (WeepOctoboltTuning.RiftArmTipRatios[k] + 0.14f) * scaleEnv;
				scope.DrawAnimeLightningBolt(
					Projectile.Center + dir * startR,
					Projectile.Center + dir * endR,
					WeepOctoboltTuning.RiftLightningTipHalfWidth + (tier - 1) * 0.35f,
					WeepOctoboltTuning.RiftLightningBranchHalfWidth,
					0.12f,
					flash * 0.8f + 0.2f,
					lightningFade * pulse * domainBoost,
					seed + k * 0.27f + jitterStep * 0.31f,
					jitterStep,
					includeBranches: true);
			}

			// B. Thin crackling 2-segment outward-bowed perimeter arcs hugging the shattered cavity boundary (keeps black hole center clean!)
			Span<float> sortedArmAngles = stackalloc float[4]
			{
				tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle,
				tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle,
				tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle + MathHelper.Pi,
				tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle + MathHelper.Pi
			};
			int perimStep = riftAge / 4;
			for (int p = 0; p < 4; p++)
			{
				float gate = MathF.Sin(perimStep * 2.3f + p * 2.1f + seed * 29f);
				if (gate < -0.15f)
					continue;

				float a0 = sortedArmAngles[p] + 0.18f;
				float a1 = sortedArmAngles[(p + 1) % 4] - 0.18f;
				if (a1 < a0) a1 += MathHelper.TwoPi;
				float aMid = (a0 + a1) * 0.5f;
				float rArc = visualHalf * (0.55f + 0.045f * MathF.Abs(MathF.Cos(perimStep + p * 1.3f))) * scaleEnv;

				Vector2 pStart = Projectile.Center + a0.ToRotationVector2() * rArc;
				Vector2 pMid = Projectile.Center + aMid.ToRotationVector2() * (rArc * 1.08f);
				Vector2 pEnd = Projectile.Center + a1.ToRotationVector2() * (rArc * 1.02f);
				float arcAlpha = lightningFade * MathHelper.Clamp((gate + 0.25f) * 0.85f, 0.25f, 0.88f) * domainBoost;
				float arcSeed = seed + 0.55f + p * 0.19f + perimStep * 0.41f;

				scope.DrawAnimeLightningBolt(pStart, pMid, WeepOctoboltTuning.RiftLightningArcHalfWidth, 0f, 0.18f, 0.45f, arcAlpha, arcSeed, perimStep, includeBranches: false);
				scope.DrawAnimeLightningBolt(pMid, pEnd, WeepOctoboltTuning.RiftLightningArcHalfWidth * 0.92f, 0f, 0.18f, 0.40f, arcAlpha * 0.94f, arcSeed + 0.11f, perimStep, includeBranches: false);
			}

			// C. Thin forked lightning jumping from the tear perimeter to nearby floating reality shards
			if (liveShardCenters.Length == 0)
				return;

			int maxShardArcs = WeepOctoboltTuning.RiftShardArcCounts[Math.Clamp(tier - 1, 0, 2)];
			int shardStep = riftAge / 5;
			for (int a = 0; a < maxShardArcs; a++)
			{
				int idx = Math.Abs((shardStep * 3 + a * 5 + (int)(seed * 37f)) % liveShardCenters.Length);
				Vector2 targetPos = liveShardCenters[idx];
				Vector2 toShard = targetPos - Projectile.Center;
				float dist = toShard.Length();
				if (dist < visualHalf * 0.58f)
					continue;

				Vector2 dir = toShard / dist;
				Vector2 anchorPos = Projectile.Center + dir * (visualHalf * 0.55f * scaleEnv);
				float arcPulse = 0.55f + 0.45f * MathF.Abs(MathF.Sin(riftAge * 0.31f + a * 2.4f));

				scope.DrawAnimeLightningBolt(
					anchorPos,
					targetPos,
					WeepOctoboltTuning.RiftLightningArcHalfWidth,
					WeepOctoboltTuning.RiftLightningBranchHalfWidth * 0.8f,
					0.15f,
					0.55f,
					lightningFade * arcPulse * 0.85f * domainBoost,
					seed + 0.81f + a * 0.23f + shardStep * 0.37f,
					shardStep,
					includeBranches: tier >= 2);
			}
		}
	}
}
