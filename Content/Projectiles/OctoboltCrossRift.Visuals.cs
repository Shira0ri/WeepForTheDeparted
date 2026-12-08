using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class OctoboltCrossRift
	{
		private float GetVisualHalfSize() =>
			WeepOctoboltTuning.RiftVisualHalfSizes[Math.Clamp(tier - 1, 0, 2)];

		private bool TryGetRiftTiming(out float riftProg, out float riftOpacity, out int riftAge)
		{
			const int riftStart = 3;
			if (!initialized || timer < riftStart || timer >= WeepOctoboltTuning.RiftLifetime)
			{
				riftProg = 0f;
				riftOpacity = 0f;
				riftAge = 0;
				return false;
			}

			riftAge = timer - riftStart;
			int riftDur = WeepOctoboltTuning.RiftLifetime - riftStart;
			riftProg = MathHelper.Clamp(riftAge / (float)Math.Max(1, riftDur), 0f, 1f);
			riftOpacity = 1f - MathHelper.Clamp((riftProg - 0.78f) / 0.22f, 0f, 1f);
			return true;
		}

		internal void DrawPortalBackground(ref OctoboltVfxRenderer.PassScope scope)
		{
			if (!TryGetRiftTiming(out float riftProg, out float riftOpacity, out _))
				return;

			scope.DrawMiniDomainPortal(Projectile.Center, GetVisualHalfSize(), tiltAngle, riftProg, riftOpacity, seed);
		}

		public override bool PreDraw(ref Color lightColor)
		{
			if (!initialized || timer <= 0 || timer >= WeepOctoboltTuning.RiftLifetime)
				return false;

			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return false;

			try
			{
				float visualHalf = GetVisualHalfSize();

				// 1. Localized world-space starburst -> high-contrast B&W radial impact shatter (F68-F70)
				if (timer <= WeepOctoboltTuning.RiftImpactTicks)
				{
					float impactProg = MathHelper.Clamp((timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1), 0f, 1f);
					scope.DrawImpactShatter(Projectile.Center, visualHalf * 0.96f, tiltAngle, impactProg, 1f, seed);
				}

				// 2. Foreground hairline X-tear fracture rim, shards, lensing & asymmetric anime lightning (F71-F80)
				if (TryGetRiftTiming(out float riftProg, out float riftOpacity, out int riftAge))
				{
					bool domainActive = NihilityDomainSystem.IsDomainActive
						&& NihilityDomainSystem.DomainIntensity >= WeepOctoboltTuning.RiftDomainSkipThreshold;

					scope.DrawCrossRiftOverlay(Projectile.Center, visualHalf, tiltAngle, riftProg, riftOpacity, seed,
						domainBoost: domainActive ? 1f : 0f);
					DrawForkedAnimeLightning(ref scope, visualHalf, riftProg, riftOpacity, riftAge, domainActive);
				}
			}
			finally
			{
				scope.End();
			}

			return false;
		}

		private void DrawForkedAnimeLightning(
			ref OctoboltVfxRenderer.PassScope scope,
			float visualHalf,
			float riftProg,
			float opacity,
			int riftAge,
			bool domainActive)
		{
			if (opacity <= 0.02f)
				return;

			int count = WeepOctoboltTuning.RiftLightningCounts[Math.Clamp(tier - 1, 0, 2)];
			int jitterStep = riftAge / 2;
			float closeScale = 1f - MathHelper.SmoothStep(0.72f, 1f, riftProg) * 0.65f;
			float startDist = visualHalf * 0.21f * closeScale;
			float flash = MathHelper.Clamp(1f - riftProg * 3.5f, 0f, 1f);
			float boltOpacity = opacity * (domainActive ? 1.0f : 0.92f);
			float pulse = 1f + 0.12f * MathF.Sin(riftProg * MathHelper.Pi);

			// First 4 bolts track the 4 asymmetric concave X-tear tips; higher tiers add compact radial sparks
			for (int k = 0; k < count; k++)
			{
				float armAngle = k switch
				{
					0 => tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle,
					1 => tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle,
					2 => tiltAngle + WeepOctoboltTuning.RiftPrimaryArmAngle + MathHelper.Pi,
					3 => tiltAngle + WeepOctoboltTuning.RiftSecondaryArmAngle + MathHelper.Pi,
					_ => tiltAngle + MathHelper.TwoPi * (k - 4) / Math.Max(1, count - 4) + 0.85f
				};

				float jitterAngle = MathF.Sin(seed * 17f + k * 2.9f + jitterStep * 1.3f) * (k < 4 ? 0.09f : 0.20f);
				Vector2 dir = (armAngle + jitterAngle).ToRotationVector2();
				float armLen = k < 4
					? visualHalf * WeepOctoboltTuning.RiftArmTipRatios[k] * 1.10f * closeScale * pulse
					: visualHalf * 0.72f * closeScale * (0.86f + 0.20f * MathF.Abs(MathF.Cos(seed * 29f + k * 1.7f)));

				Vector2 boltStart = Projectile.Center + dir * startDist;
				Vector2 boltEnd = Projectile.Center + dir * armLen;
				scope.DrawAnimeLightningBolt(
					boltStart,
					boltEnd,
					WeepOctoboltTuning.RiftLightningHalfWidth + (tier - 1) * 0.5f,
					WeepOctoboltTuning.RiftLightningBranchHalfWidth,
					riftProg * 0.45f,
					flash,
					boltOpacity,
					seed + k * 0.23f + jitterStep * 0.37f,
					jitterStep,
					includeBranches: k < 4 || tier >= 2);
			}
		}
	}
}
