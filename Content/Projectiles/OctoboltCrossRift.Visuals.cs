using System;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class OctoboltCrossRift
	{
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

			scope.DrawMiniDomainPortal(Projectile.Center, riftRadius * 1.62f, tiltAngle, riftProg, riftOpacity, seed);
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
				// 1. Localized world-space starburst -> high-contrast B&W radial impact shatter (F68-F70)
				if (timer <= WeepOctoboltTuning.RiftImpactTicks)
				{
					float impactProg = MathHelper.Clamp((timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1), 0f, 1f);
					scope.DrawImpactShatter(Projectile.Center, riftRadius * 1.48f, tiltAngle, impactProg, 1f, seed);
				}

				// 2. Foreground cel-edged X-tear fracture rim, shards, lensing & thin anime lightning (F71-F80)
				if (TryGetRiftTiming(out float riftProg, out float riftOpacity, out int riftAge))
				{
					bool domainActive = NihilityDomainSystem.IsDomainActive
						&& NihilityDomainSystem.DomainIntensity >= WeepOctoboltTuning.RiftDomainSkipThreshold;

					scope.DrawCrossRiftOverlay(Projectile.Center, riftRadius * 1.62f, tiltAngle, riftProg, riftOpacity, seed,
						domainBoost: domainActive ? 1f : 0f);
					DrawForkedAnimeLightning(ref scope, riftProg, riftOpacity, riftAge, domainActive);
				}
			}
			finally
			{
				scope.End();
			}

			return false;
		}

		private void DrawForkedAnimeLightning(ref OctoboltVfxRenderer.PassScope scope, float riftProg, float opacity, int riftAge, bool domainActive)
		{
			if (opacity <= 0.02f)
				return;

			int count = WeepOctoboltTuning.RiftLightningCounts[Math.Clamp(tier - 1, 0, 2)];
			int jitterStep = riftAge / 2;
			float closeScale = 1f - MathHelper.SmoothStep(0.74f, 1f, riftProg) * 0.65f;
			float quadHalf = riftRadius * 1.62f;
			float startDist = quadHalf * 0.21f * closeScale;
			float reach = riftRadius * (1.28f + 0.16f * MathF.Sin(riftProg * MathHelper.Pi)) * closeScale;
			float flash = MathHelper.Clamp(1f - riftProg * 3.5f, 0f, 1f);
			float boltOpacity = opacity * (domainActive ? 1.0f : 0.92f);

			// First 4 bolts track the 4 concave X-tear arms; higher tiers add radial bursts
			for (int k = 0; k < count; k++)
			{
				float armAngle = k switch
				{
					0 => tiltAngle + 0.49f,
					1 => tiltAngle - 0.54f,
					2 => tiltAngle + 0.49f + MathHelper.Pi,
					3 => tiltAngle - 0.54f + MathHelper.Pi,
					_ => tiltAngle + MathHelper.TwoPi * (k - 4) / Math.Max(1, count - 4) + 0.85f
				};

				float jitterAngle = MathF.Sin(seed * 17f + k * 2.9f + jitterStep * 1.3f) * (k < 4 ? 0.11f : 0.22f);
				Vector2 dir = (armAngle + jitterAngle).ToRotationVector2();
				float armLen = reach * (k < 4 ? 0.96f : 0.76f) * (0.86f + 0.22f * MathF.Abs(MathF.Cos(seed * 29f + k * 1.7f)));

				Vector2 boltStart = Projectile.Center + dir * startDist;
				Vector2 boltEnd = Projectile.Center + dir * armLen;
				scope.DrawAnimeLightningBolt(
					boltStart,
					boltEnd,
					WeepOctoboltTuning.RiftLightningHalfWidth + (tier - 1) * 0.65f,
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
