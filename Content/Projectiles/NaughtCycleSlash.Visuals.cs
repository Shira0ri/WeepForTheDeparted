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
			float t = MathHelper.Clamp(timer / (float)RunnerFrames, 0f, 1f);
			Vector2 pos = Vector2.Lerp(worldStart, worldEnd, t);
			Vector2 dir = (worldEnd - worldStart).SafeNormalize(Vector2.UnitX);

			for (int k = 0; k < 2; k++)
			{
				Vector2 vel = -dir * Main.rand.NextFloat(2.5f, 5.5f) + Main.rand.NextVector2Circular(1.8f, 1.8f);
				Color col = k == 0 ? WeepOctoboltTuning.HotLavender : WeepOctoboltTuning.ElectricViolet;
				WeepParticles.Spawn<VoidSparkPRT>(pos, vel, col, Main.rand.NextFloat(0.65f, 0.90f));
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

			// 1. Streaking luminous violet phantom runner zipping along the cut vector (F57-F65)
			if (timer <= RunnerFrames)
			{
				float runT = ChrysosEasing.QuadOut(MathHelper.Clamp(timer / (float)RunnerFrames, 0f, 1f));
				Vector2 runnerPos = Vector2.Lerp(worldStart, worldEnd, runT);
				int dirSign = span.X >= 0f ? 1 : -1;
				float runAlpha = (1f - 0.35f * runT) * 0.85f;
				float g = Owner.gravDir >= 0f ? 1f : -1f;

				NihilityAfterimageRenderer.SyncAppearance(Owner);
				OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(2, dirSign, g);
				Rectangle bodyFrame = new(0, pose.BodyFrameIndex * 56, 40, 56);
				Rectangle legFrame = new(0, pose.LegFrameIndex * 56, 40, 56);
				var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
				var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

				NihilityAfterimageRenderer.RenderOctoboltClone(
					Owner, runnerPos, dirSign, g,
					bodyFrame, legFrame, frontArm, backArm,
					leanShear: dirSign * 0.42f, bodyTilt: dirSign * 0.24f,
					scaleX: 1.24f, scaleY: 0.88f,
					WeepOctoboltTuning.CloneBodyInk, WeepOctoboltTuning.HotLavender,
					bodyAlpha: runAlpha * 0.65f, rimAlpha: runAlpha, rimOffsetPx: 2.8f);
			}

			// 2. Persistent razor laser-cut line + final collector spin ring (F57-F67)
			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return false;

			try
			{
				float fadeStart = Math.Max(1f, lingerDuration - 6f);
				float fadeProgress = MathHelper.Clamp((timer - fadeStart) / 6f, 0f, 1f);
				float flash = MathF.Max(0f, 1f - timer / 5f);
				float halfWidth = WeepOctoboltTuning.CollectorBeamHalfWidth * (1f + 0.25f * Escalate);
				float opacity = 0.96f * (1f - fadeProgress);

				scope.DrawRazorBeam(worldStart, worldEnd, halfWidth, fadeProgress, flash, opacity, seed);

				if (isFinalCollectorPass && timer <= 18)
				{
					float ringProg = MathHelper.Clamp(timer / 18f, 0f, 1f);
					float ringAngle = span.ToRotation() + ringProg * MathHelper.Pi * 1.15f;
					float ringRadius = WeepOctoboltTuning.CollectorSpinRingRadius * (0.78f + 0.34f * ChrysosEasing.QuadOut(ringProg));
					scope.DrawCrescentArc(anchorWorld, ringRadius, ringAngle, 3.65f, 0.34f, 1f, ringProg, flash, 1f - ringProg * 0.85f, seed + 0.37f);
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
