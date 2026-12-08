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
		private void GetSegmentWorldPoints(out Vector2 worldStart, out Vector2 worldMid, out Vector2 worldEnd)
		{
			worldStart = StartWorldFixed ? startOffset : anchorWorld + startOffset;
			worldEnd = EndWorldFixed ? endOffset : anchorWorld + endOffset;
			worldMid = anchorWorld + midOffset;
		}

		private Vector2 EvaluatePath(float u, Vector2 wStart, Vector2 wMid, Vector2 wEnd, out Vector2 dir, out float uSplit)
		{
			float clampedU = MathHelper.Clamp(u, 0f, 1f);
			if (!HasWaypoint)
			{
				uSplit = 1f;
				Vector2 span = wEnd - wStart;
				dir = span.SafeNormalize(Vector2.UnitX);
				return Vector2.Lerp(wStart, wEnd, clampedU);
			}

			float len1 = Vector2.Distance(wStart, wMid);
			float len2 = Vector2.Distance(wMid, wEnd);
			uSplit = MathHelper.Clamp(len1 / Math.Max(1f, len1 + len2), 0.22f, 0.78f);

			if (clampedU <= uSplit)
			{
				float localT = uSplit > 0.001f ? clampedU / uSplit : 1f;
				dir = (wMid - wStart).SafeNormalize(Vector2.UnitX);
				return Vector2.Lerp(wStart, wMid, localT);
			}

			float remSpan = 1f - uSplit;
			float localT2 = remSpan > 0.001f ? (clampedU - uSplit) / remSpan : 1f;
			dir = (wEnd - wMid).SafeNormalize(Vector2.UnitX);
			return Vector2.Lerp(wMid, wEnd, localT2);
		}

		private void SpawnRunnerSparks()
		{
			GetSegmentWorldPoints(out Vector2 wStart, out Vector2 wMid, out Vector2 wEnd);
			float u = ChrysosEasing.QuadOut(MathHelper.Clamp(timer / (float)Math.Max(1, (int)travelTicks), 0f, 1f));
			Vector2 pos = EvaluatePath(u, wStart, wMid, wEnd, out Vector2 dir, out _);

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

			GetSegmentWorldPoints(out Vector2 wStart, out Vector2 wMid, out Vector2 wEnd);
			if ((wEnd - wStart).LengthSquared() < 16f && (!HasWaypoint || (wMid - wStart).LengthSquared() < 16f))
				return false;

			DrawRazorAndSpinEffects(wStart, wMid, wEnd);
			DrawMovingCollectorClone(wStart, wMid, wEnd);
			return false;
		}

		private void DrawRazorAndSpinEffects(Vector2 wStart, Vector2 wMid, Vector2 wEnd)
		{
			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return;

			try
			{
				float fadeStart = Math.Max(travelTicks, lingerDuration - 6f);
				float fadeProgress = MathHelper.Clamp((timer - fadeStart) / 6f, 0f, 1f);
				float flash = MathF.Max(0f, 1f - timer / 5f);
				float widthScale = DealsDamage ? 1f + 0.22f * Escalate : 0.72f;
				float halfWidth = WeepOctoboltTuning.CollectorBeamHalfWidth * widthScale;
				float baseOpacity = DealsDamage ? 0.98f : 0.78f;
				if (!DealsDamage && timer > travelTicks + pauseTicks)
					baseOpacity *= MathHelper.Clamp(1f - (timer - travelTicks - pauseTicks) / 28f, 0.32f, 1f);
				float opacity = baseOpacity * (1f - fadeProgress);

				DrawProgressiveRazorLines(ref scope, wStart, wMid, wEnd, halfWidth, fadeProgress, flash, opacity);

				if (timer <= 8)
				{
					float originProg = MathHelper.Clamp(timer / 8f, 0f, 1f);
					float originAngle = (HasWaypoint ? wMid - wStart : wEnd - wStart).ToRotation();
					scope.DrawStarGlint(wStart, 30f, originAngle, originProg, 0.88f, seed + 0.17f);
				}

				if (HasWaypoint && timer >= strikeTick && timer <= strikeTick + 8)
				{
					float midProg = MathHelper.Clamp((timer - strikeTick) / 8f, 0f, 1f);
					scope.DrawStarGlint(wMid, 38f, (wEnd - wMid).ToRotation(), midProg, 0.96f, seed + 0.43f);
				}

				if (HasSpinRing && timer >= strikeTick && timer <= strikeTick + WeepOctoboltTuning.CollectorSpinRingDuration)
				{
					float ringProg = MathHelper.Clamp((timer - strikeTick) / (float)WeepOctoboltTuning.CollectorSpinRingDuration, 0f, 1f);
					float ringAngle = (wEnd - wStart).ToRotation() + 0.35f + ringProg * MathHelper.Pi * 1.15f;
					float ringRadius = WeepOctoboltTuning.CollectorSpinRingRadius * (0.80f + 0.30f * ChrysosEasing.QuadOut(ringProg));
					float ringFlash = MathF.Max(0f, 1f - ringProg * 3f);
					scope.DrawCrescentArc(anchorWorld, ringRadius, ringAngle, 4.80f, 0.24f, 1f,
						ringProg, ringFlash, 1f - ringProg * 0.80f, seed + 0.37f, ellipseY: WeepOctoboltTuning.CollectorSpinRingEllipseY);
				}
			}
			finally
			{
				scope.End();
			}
		}

		private void DrawProgressiveRazorLines(
			ref OctoboltVfxRenderer.PassScope scope,
			Vector2 wStart,
			Vector2 wMid,
			Vector2 wEnd,
			float halfWidth,
			float fadeProgress,
			float flash,
			float opacity)
		{
			if (timer <= travelTicks)
			{
				float headU = MathHelper.Clamp(ChrysosEasing.QuadOut(timer / (float)Math.Max(1, (int)travelTicks)), 0.04f, 1f);
				Vector2 headPos = EvaluatePath(headU, wStart, wMid, wEnd, out _, out float uSplit);

				if (!HasWaypoint)
				{
					scope.DrawRazorBeam(wStart, headPos, halfWidth, fadeProgress, flash, opacity, seed);
				}
				else if (headU <= uSplit)
				{
					scope.DrawRazorBeam(wStart, headPos, halfWidth, fadeProgress, flash, opacity, seed);
				}
				else
				{
					scope.DrawRazorBeam(wStart, wMid, halfWidth, fadeProgress, flash, opacity, seed);
					scope.DrawRazorBeam(wMid, headPos, halfWidth, fadeProgress, flash, opacity, seed + 0.19f);
				}
				return;
			}

			if (!HasWaypoint)
			{
				scope.DrawRazorBeam(wStart, wEnd, halfWidth, fadeProgress, flash, opacity, seed);
			}
			else
			{
				scope.DrawRazorBeam(wStart, wMid, halfWidth, fadeProgress, flash, opacity, seed);
				scope.DrawRazorBeam(wMid, wEnd, halfWidth, fadeProgress, flash, opacity, seed + 0.19f);
			}
		}

		private void DrawMovingCollectorClone(Vector2 wStart, Vector2 wMid, Vector2 wEnd)
		{
			float g = Owner.gravDir >= 0f ? 1f : -1f;

			if (timer <= travelTicks)
			{
				float headU = MathHelper.Clamp(ChrysosEasing.QuadOut(timer / (float)Math.Max(1, (int)travelTicks)), 0.02f, 1f);
				Vector2 headPos = EvaluatePath(headU, wStart, wMid, wEnd, out Vector2 headDir, out _);
				NihilityAfterimageRenderer.SyncAppearance(Owner);

				ReadOnlySpan<float> ghostOffsets = stackalloc float[3] { -0.15f, -0.09f, -0.04f };
				ReadOnlySpan<float> ghostAlphas = stackalloc float[3] { 0.22f, 0.38f, 0.56f };
				int count = Math.Min(WeepOctoboltTuning.CollectorAfterimageCount, ghostOffsets.Length);

				for (int i = 0; i < count; i++)
				{
					float ghostU = headU + ghostOffsets[i];
					if (ghostU <= 0f)
						continue;

					Vector2 ghostPos = EvaluatePath(ghostU, wStart, wMid, wEnd, out Vector2 gDir, out _);
					int gSign = gDir.X >= 0f ? 1 : -1;
					DrawCollectorSilhouette(ghostPos, gSign, g, poseVariant: 2,
						leanShear: gSign * 0.42f, bodyTilt: gSign * 0.20f,
						scaleX: 1.24f, scaleY: 0.86f,
						bodyAlpha: ghostAlphas[i] * 0.48f, rimAlpha: ghostAlphas[i],
						rimOffsetPx: 1.45f, WeepOctoboltTuning.HotLavender);
				}

				int dirSign = headDir.X >= 0f ? 1 : -1;
				float scaleX = IsFinalLunge ? 1.18f : 1.12f;
				float scaleY = IsFinalLunge ? 0.96f : 0.92f;
				Color leadRim = IsFinalLunge ? Color.Lerp(WeepOctoboltTuning.HotLavender, Color.White, 0.45f) : WeepOctoboltTuning.HotLavender;
				DrawCollectorSilhouette(headPos, dirSign, g, poseVariant,
					leanShear: dirSign * 0.36f, bodyTilt: dirSign * 0.18f,
					scaleX: scaleX, scaleY: scaleY,
					bodyAlpha: 0.88f, rimAlpha: 1.0f,
					rimOffsetPx: 1.75f, leadRim);
				return;
			}

			int postTicks = timer - travelTicks;
			if (IsFinalLunge)
			{
				if (postTicks <= 6)
				{
					float fade = 1f - postTicks / 6f;
					int dirSign = (wEnd.X - wStart.X) >= 0f ? 1 : -1;
					NihilityAfterimageRenderer.SyncAppearance(Owner);
					DrawCollectorSilhouette(wEnd, dirSign, g, poseVariant,
						leanShear: dirSign * 0.26f, bodyTilt: dirSign * 0.12f,
						scaleX: 1.12f, scaleY: 0.95f,
						bodyAlpha: 0.78f * fade, rimAlpha: 0.92f * fade,
						rimOffsetPx: 1.55f, WeepOctoboltTuning.HotLavender);
				}
				return;
			}

			if (postTicks <= pauseTicks)
			{
				float pauseT = pauseTicks > 0 ? MathHelper.Clamp(postTicks / (float)pauseTicks, 0f, 1f) : 1f;
				float flashRim = 1f - pauseT;
				int dirSign = (wEnd.X - (HasWaypoint ? wMid.X : wStart.X)) >= 0f ? 1 : -1;
				byte stancePose = (byte)((poseVariant + 1) % 2);
				NihilityAfterimageRenderer.SyncAppearance(Owner);
				DrawCollectorSilhouette(wEnd, dirSign, g, stancePose,
					leanShear: dirSign * 0.16f, bodyTilt: dirSign * 0.08f,
					scaleX: 1.04f, scaleY: 0.96f,
					bodyAlpha: 0.86f, rimAlpha: 0.90f + 0.10f * flashRim,
					rimOffsetPx: 1.45f + 0.65f * flashRim,
					Color.Lerp(WeepOctoboltTuning.CloneRimColor, Color.White, flashRim * 0.55f));
			}
		}

		private void DrawCollectorSilhouette(
			Vector2 worldCenter,
			int dirSign,
			float gravDir,
			byte poseVariant,
			float leanShear,
			float bodyTilt,
			float scaleX,
			float scaleY,
			float bodyAlpha,
			float rimAlpha,
			float rimOffsetPx,
			Color rimColor)
		{
			OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(poseVariant, dirSign, gravDir);
			Rectangle bodyFrame = new(0, pose.BodyFrameIndex * 56, 40, 56);
			Rectangle legFrame = new(0, pose.LegFrameIndex * 56, 40, 56);
			var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
			var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

			NihilityAfterimageRenderer.RenderOctoboltClone(
				Owner, worldCenter, dirSign, gravDir,
				bodyFrame, legFrame, frontArm, backArm,
				leanShear, bodyTilt, scaleX, scaleY,
				WeepOctoboltTuning.CloneBodyInk, rimColor,
				bodyAlpha, rimAlpha, rimOffsetPx);
		}
	}
}
