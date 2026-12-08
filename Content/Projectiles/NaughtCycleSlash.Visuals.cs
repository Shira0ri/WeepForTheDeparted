using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtCycleSlash
	{
		private void SpawnRunnerSparks()
		{
			Vector2 worldStart = anchorWorld + startOffset;
			Vector2 worldEnd = anchorWorld + endOffset;
			float t = MathHelper.Clamp(timer / (float)SmearFrames, 0f, 1f);
			Vector2 pos = Vector2.Lerp(worldStart, worldEnd, t);
			Vector2 dir = (worldEnd - worldStart).SafeNormalize(Vector2.UnitX);

			for (int k = 0; k < 2; k++)
			{
				Vector2 vel = -dir * Main.rand.NextFloat(2.5f, 5.2f) + Main.rand.NextVector2Circular(1.4f, 1.4f);
				Color col = k == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
				WeepParticles.Spawn<VoidSparkPRT>(pos, vel, col, Main.rand.NextFloat(0.62f, 0.85f));
			}
		}

		public override bool PreDraw(ref Color lightColor)
		{
			if (!initialized || timer <= 0 || timer >= lingerDuration || Owner == null || !Owner.active)
				return false;

			Vector2 worldStart = anchorWorld + startOffset;
			Vector2 worldEnd = anchorWorld + endOffset;
			Vector2 span = worldEnd - worldStart;
			if (span.LengthSquared() < 16f)
				return false;

			// 1. Brief abstract ghost silhouette flash-smear at the cut midpoint (F57-F65)
			if (timer <= SmearFrames)
			{
				float smearT = ChrysosEasing.QuadOut(MathHelper.Clamp(timer / (float)SmearFrames, 0f, 1f));
				Vector2 smearPos = Vector2.Lerp(worldStart, worldEnd, 0.42f + 0.16f * smearT);
				int dirSign = span.X >= 0f ? 1 : -1;
				float smearAlpha = (1f - smearT) * 0.90f;
				float g = Owner.gravDir >= 0f ? 1f : -1f;

				NihilityAfterimageRenderer.SyncAppearance(Owner);
				OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(2, dirSign, g);
				Rectangle bodyFrame = new(0, pose.BodyFrameIndex * 56, 40, 56);
				Rectangle legFrame = new(0, pose.LegFrameIndex * 56, 40, 56);
				var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
				var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

				NihilityAfterimageRenderer.RenderOctoboltClone(
					Owner, smearPos, dirSign, g,
					bodyFrame, legFrame, frontArm, backArm,
					leanShear: dirSign * 0.56f, bodyTilt: dirSign * 0.28f,
					scaleX: 1.38f, scaleY: 0.78f,
					WeepOctoboltTuning.CloneBodyInk, WeepOctoboltTuning.HotLavender,
					bodyAlpha: smearAlpha * 0.45f, rimAlpha: smearAlpha, rimOffsetPx: 1.8f);
			}

			// 2. Origin collection pop + crisp razor laser-cut line + final foreshortened 3D oval ring
			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return false;

			try
			{
				float fadeStart = Math.Max(1f, lingerDuration - 6f);
				float fadeProgress = MathHelper.Clamp((timer - fadeStart) / 6f, 0f, 1f);
				float flash = MathF.Max(0f, 1f - timer / 5f);
				float halfWidth = WeepOctoboltTuning.CollectorBeamHalfWidth * (1f + 0.22f * Escalate);
				float opacity = 0.98f * (1f - fadeProgress);

				if (timer <= 8)
				{
					float originProg = MathHelper.Clamp(timer / 8f, 0f, 1f);
					scope.DrawStarGlint(worldStart, 36f, span.ToRotation(), originProg, 0.92f, seed + 0.17f);
				}

				scope.DrawRazorBeam(worldStart, worldEnd, halfWidth, fadeProgress, flash, opacity, seed);

				// Tilted foreshortened 3D perspective oval slash ring on the final collector pass (F61-F62)
				if (isFinalCollectorPass && timer <= 22)
				{
					float ringProg = MathHelper.Clamp(timer / 22f, 0f, 1f);
					float ringAngle = span.ToRotation() + 0.35f + ringProg * MathHelper.Pi * 1.15f;
					float ringRadius = WeepOctoboltTuning.CollectorSpinRingRadius * (0.80f + 0.30f * ChrysosEasing.QuadOut(ringProg));
					scope.DrawCrescentArc(anchorWorld, ringRadius, ringAngle, 4.80f, 0.24f, 1f,
						ringProg, flash, 1f - ringProg * 0.80f, seed + 0.37f, ellipseY: WeepOctoboltTuning.CollectorSpinRingEllipseY);
				}
			}
			finally
			{
				scope.End();
			}

			return false;
		}
	}
}
