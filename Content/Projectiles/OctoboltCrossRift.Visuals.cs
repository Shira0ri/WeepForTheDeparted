using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class OctoboltCrossRift
	{
		public override bool PreDraw(ref Color lightColor)
		{
			if (!initialized || timer <= 0 || timer >= WeepOctoboltTuning.RiftLifetime)
				return false;

			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return false;

			try
			{
				// 1. Localized world-space starburst -> high-contrast B&W radial shatter (F68-F70)
				if (timer <= WeepOctoboltTuning.RiftImpactTicks)
				{
					float impactProg = MathHelper.Clamp((timer - 1) / (float)Math.Max(1, WeepOctoboltTuning.RiftImpactTicks - 1), 0f, 1f);
					scope.DrawImpactShatter(Projectile.Center, riftRadius * 1.45f, tiltAngle, impactProg, 1f, seed);
				}

				// 2. Giant jagged X-shaped starry space-tear + central black-hole orb (F71-F80)
				const int riftStart = 3;
				if (timer >= riftStart)
				{
					int riftAge = timer - riftStart;
					int riftDur = WeepOctoboltTuning.RiftLifetime - riftStart;
					float riftProg = MathHelper.Clamp(riftAge / (float)Math.Max(1, riftDur), 0f, 1f);
					float riftOpacity = 1f - MathHelper.Clamp((riftProg - 0.78f) / 0.22f, 0f, 1f);

					scope.DrawCrossRift(Projectile.Center, riftRadius * 1.55f, tiltAngle, riftProg, riftOpacity, seed);
					DrawForkedRiftLightning(riftProg, riftOpacity, riftAge);
				}
			}
			finally
			{
				scope.End();
			}

			return false;
		}

		private void DrawForkedRiftLightning(float riftProg, float opacity, int riftAge)
		{
			if (opacity <= 0.02f)
				return;

			int count = WeepOctoboltTuning.RiftLightningCounts[Math.Clamp(tier - 1, 0, 2)];
			int jitterStep = riftAge / 3;
			float reach = riftRadius * (1.15f + 0.18f * MathF.Sin(riftProg * MathHelper.Pi));
			float flash = MathHelper.Clamp(1f - riftProg * 4f, 0f, 1f);
			Texture2D noise = ChrysosShaderLoader.NoiseSoft01?.Value;

			Span<Vector2> pts = stackalloc Vector2[5];
			for (int k = 0; k < count; k++)
			{
				float baseAng = tiltAngle + MathHelper.TwoPi * k / count + MathF.Sin(seed * 17f + k * 2.3f + jitterStep * 0.9f) * 0.24f;
				Vector2 dir = baseAng.ToRotationVector2();
				Vector2 perp = new(-dir.Y, dir.X);
				float arcLen = reach * (0.78f + 0.28f * MathF.Abs(MathF.Cos(seed * 31f + k * 1.7f)));

				for (int i = 0; i < pts.Length; i++)
				{
					float u = i / (float)(pts.Length - 1);
					float wobble = MathF.Sin(u * 9.4f + k * 3.1f + jitterStep * 5.7f) * 22f * MathF.Sin(u * MathHelper.Pi);
					pts[i] = Projectile.Center + dir * (arcLen * (0.14f + 0.86f * u)) + perp * wobble;
				}

				ChrysosLightningParams lp = new()
				{
					HalfWidth = 14f + tier * 2.5f,
					Opacity = opacity * 0.90f,
					Flash = flash,
					Seed = seed + k * 0.23f + jitterStep * 0.37f,
					CoreWidth = 0.26f,
					CrackAmp = 0.65f,
					DarkEdge = 0.30f,
					TaperEnds = 0.45f,
					Palette = WeepOctoboltTuning.OctoboltLightningPalette,
					NoiseTexture = noise
				};
				ChrysosTrailRenderer.DrawLightning(pts, in lp);
			}
		}
	}
}
