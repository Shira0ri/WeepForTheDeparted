using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate
	{
		private void EvaluateRainblade3(UltCoord3D prevPos)
		{
			// Chains directly from Upper-Left (+U, -Z) end-pose of Rainblade 2 with ZERO preemptive slash!
			UltCoord3D coilHighPos = Screen3D(-20f, 144f, -296f);
			UltCoord3D crashLowPos = Screen3D(42f, -78f, 178f);
			UltCoord3D zanshinLowPos = Screen3D(44f, -82f, 174f);

			if (swingTimer < coilEndTick)
			{
				// Sub-phase 1: Tight torque spin/step-through high in Upper-Left (+U, -Z)
				float c = swingTimer / (float)Math.Max(1, coilEndTick);
				float easeC = Ult3DProjection.EaseOutCubic(c);
				PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, coilHighPos, easeC);
				VisualDrawDirection = 1;
				PlayerLeanShear = MathHelper.Lerp(stageStartLean, -0.24f, easeC);
				PlayerBodyTilt = MathHelper.Lerp(-0.10f, 0.14f, easeC);
				PlayerWidthScale = 1f;
				PlayerSquashY = MathHelper.Lerp(0.96f, 0.88f, easeC);
				PlayerStretchAmount = 0f;
				BladeGlowIntensity = 0.60f + 0.30f * easeC;

				UltCoord3D windDir = UltCoord3D.Lerp(Screen3D(0.55f, 0.74f, -0.38f), Screen3D(-0.55f, 0.78f, -0.28f), easeC)
					.SafeNormalize(Screen3D(-0.5f, 0.8f, -0.3f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(-4f, 10f, -4f), windDir, BaseBladeLength3D, Screen3D(0.3f, 0.2f, 0.9f));
			}
			else if (swingTimer <= blurEndTick)
			{
				// Sub-phase 2: Blinding plunging dash-blur from Upper-Left (+U, -Z) crashing down-outward to Bottom-Right (-U, +Z)
				float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
				float dashEase = Ult3DProjection.EaseOutCubic(u);
				PlayerPos3D = UltCoord3D.Lerp(coilHighPos, crashLowPos, dashEase);
				VisualDrawDirection = 1;
				PlayerLeanShear = MathHelper.Lerp(-0.20f, 0.50f, dashEase);
				PlayerBodyTilt = 0.24f * MathF.Sin(dashEase * MathHelper.PiOver2);
				PlayerWidthScale = 1.12f;
				PlayerSquashY = MathHelper.Lerp(0.92f, 0.82f, dashEase);
				ApplyDashStretch(prevPos, PlayerPos3D, 1.75f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi));
				EmitDashEchoes(prevPos, PlayerPos3D, count: 4, starkLead: true, initialAlpha: 0.74f);
				EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 4);

				if (!realRibbonSpawned)
				{
					realRibbonSpawned = true;
					ActiveRibbons.Add(new UltSlashRibbon3D
					{
						Center3D = Screen3D(12f, 20f, -40f),
						AxisU3D = Screen3D(-0.52f, 0.65f, -0.55f),
						AxisV3D = Screen3D(0.68f, -0.55f, 0.48f),
						StartAngle = MathHelper.ToRadians(-10f),
						EndAngle = MathHelper.ToRadians(142f),
						RadiusStart = 200f,
						RadiusEnd = 275f,
						WidthStart = 72f,
						WidthEnd = 152f,
						ZBiasEnd = 225f,
						Thick = 0.68f,
						Seed = 0.81f,
						Age = 0,
						MaxAge = 32,
						SweepFrames = Math.Max(2, blurEndTick - coilEndTick),
						Opacity = 1.0f,
						RazorWiden = 0.55f,
						IsPreemptive = false,
						IsResurge = false,
						DepthDimBias = 0f
					});
					SpawnWaterRipple(new UltCoord3D(crashLowPos.F, WaterPlaneU, crashLowPos.Z), 220f, 36, 0.92f, doubleRing: true);
				}

				float whipT = MathHelper.Clamp(u * 1.18f - 0.12f, 0f, 1f);
				UltCoord3D bladeDir = UltCoord3D.Lerp(Screen3D(-0.55f, 0.78f, -0.28f), Screen3D(0.84f, -0.42f, 0.34f), Ult3DProjection.EaseOutCubic(whipT))
					.SafeNormalize(Screen3D(0.8f, -0.4f, 0.35f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(12f, -6f, 14f), bladeDir, BaseBladeLength3D * 1.12f, Screen3D(0.35f, 0.82f, -0.45f));
				BladeGlowIntensity = 1.18f;
			}
			else
			{
				// Sub-phase 3: Hardest Rainblade hitstop & lower/wider crouched Zanshin in Bottom-Right foreground
				float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
				float settle = Ult3DProjection.EaseOutCubic(z);
				PlayerPos3D = UltCoord3D.Lerp(crashLowPos, zanshinLowPos, settle);
				VisualDrawDirection = 1;
				PlayerLeanShear = MathHelper.Lerp(0.50f, 0.36f, settle);
				PlayerBodyTilt = MathHelper.Lerp(0.20f, 0.08f, settle);
				PlayerWidthScale = 1.06f;
				PlayerSquashY = MathHelper.Lerp(0.80f, 0.78f, settle);
				PlayerStretchAmount = 0f;

				UltCoord3D extDir = Screen3D(0.86f, -0.36f, 0.35f).SafeNormalize(Screen3D(0.86f, -0.36f, 0.35f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(12f, -6f, 12f), extDir, BaseBladeLength3D * 1.05f, Screen3D(0.35f, 0.82f, -0.45f));
				BladeGlowIntensity = MathHelper.Lerp(0.95f, 0.45f, settle);
			}

			PlayerVel3D = PlayerPos3D - prevPos;
		}

		private void EvaluateStygianResurge(UltCoord3D prevPos)
		{
			UltCoord3D windupPoisedPos = Screen3D(36f, -10f, 166f);
			UltCoord3D flashEndLeftPos = Screen3D(-34f, 12f, -328f);
			UltCoord3D finalSettleLeftPos = Screen3D(-36f, 12f, -330f);

			if (swingTimer < coilEndTick)
			{
				// Sub-phase 1: Calm Lethal Windup in Foreground Right (+Z)
				float c = swingTimer / (float)Math.Max(1, coilEndTick);
				float riseEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(c * 1.4f, 0f, 1f));
				PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, windupPoisedPos, riseEase);
				VisualDrawDirection = -1;
				PlayerLeanShear = MathHelper.Lerp(stageStartLean, 0.08f, riseEase);
				PlayerBodyTilt = MathHelper.Lerp(0.08f, 0f, riseEase);
				PlayerWidthScale = 1f;
				PlayerSquashY = MathHelper.Lerp(0.78f, 1.0f, riseEase);
				PlayerStretchAmount = 0f;

				// Draw Naught cleanly back across body while crimson energy condenses to a razor-thin glow
				UltCoord3D drawBackDir = UltCoord3D.Lerp(Screen3D(0.75f, -0.32f, 0.35f), Screen3D(0.88f, -0.18f, 0.42f), riseEase)
					.SafeNormalize(Screen3D(0.88f, -0.18f, 0.42f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(6f, -2f, 10f), drawBackDir, BaseBladeLength3D * 1.04f, Screen3D(0.15f, 0.92f, -0.35f));
				BladeGlowIntensity = 0.55f + 0.85f * c;

				if (swingTimer == 2)
				{
					SpawnWaterRipple(new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z), 120f, 34, 0.45f, doubleRing: false);
				}

				if (!Main.dedServ && swingTimer % 2 == 0)
				{
					Vector2 tipWorld = Ult3DProjection.Project(Tip3D, SafeFrameOrigin, LockedFacingDir, out _);
					Vector2 hiltWorld = Ult3DProjection.Project(Hilt3D, SafeFrameOrigin, LockedFacingDir, out _);
					Vector2 edgePos = Vector2.Lerp(hiltWorld, tipWorld, Main.rand.NextFloat());
					WeepParticles.Spawn<VoidSparkPRT>(edgePos + Main.rand.NextVector2Circular(12f, 12f), (hiltWorld - edgePos).SafeNormalize(Vector2.Zero) * 1.8f, new Color(255, 65, 95), 0.65f);
				}

				// Sharp razor condensation gleam right before the instantaneous flash-step
				if (c >= 0.70f)
				{
					Vector2 hiltWorld = Ult3DProjection.Project(Hilt3D, SafeFrameOrigin, LockedFacingDir, out float persp);
					Vector2 tipWorld = Ult3DProjection.Project(Tip3D, SafeFrameOrigin, LockedFacingDir, out _);
					float gProg = (c - 0.70f) / 0.30f;
					float gAlpha = MathF.Sin(gProg * MathHelper.Pi);
					ActiveGleams.Add(new UltGleamFlash3D
					{
						WorldPos = Vector2.Lerp(hiltWorld, tipWorld, 0.35f),
						AxisAngle = (tipWorld - hiltWorld).ToRotation(),
						Alpha = gAlpha * 0.95f,
						Scale = persp * 0.85f
					});
					if (!resurgeWindupFlashSpawned)
					{
						resurgeWindupFlashSpawned = true;
						if (Main.netMode == NetmodeID.SinglePlayer)
							SoundEngine.PlaySound(SoundID.Item29 with { Pitch = 0.65f, Volume = 0.65f }, Owner.Center);
						else if (Main.netMode == NetmodeID.Server)
							Cue(29, 2);
					}
				}
			}
			else if (swingTimer <= blurEndTick)
			{
				// Sub-phase 2: Instantaneous 2-frame Flash-Step Smear from Right (+Z) all the way to Left (-Z)
				float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
				float dashEase = Ult3DProjection.EaseOutCubic(u);
				PlayerPos3D = UltCoord3D.Lerp(windupPoisedPos, flashEndLeftPos, dashEase);
				VisualDrawDirection = -1;
				PlayerLeanShear = -0.52f;
				PlayerBodyTilt = -0.14f;
				PlayerWidthScale = 1.0f;
				PlayerSquashY = 0.92f;
				ApplyDashStretch(prevPos, PlayerPos3D, 2.45f);
				EmitDashEchoes(prevPos, PlayerPos3D, count: 5, starkLead: true, initialAlpha: 0.85f);
				EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 6);

				if (!realRibbonSpawned)
				{
					realRibbonSpawned = true;
					ActiveRibbons.Add(new UltSlashRibbon3D
					{
						Center3D = Screen3D(0f, 0f, -60f),
						AxisU3D = Screen3D(0.90f, 0.02f, 0.44f),
						AxisV3D = Screen3D(-0.44f, 0.05f, 0.90f),
						StartAngle = MathHelper.ToRadians(25f),
						EndAngle = MathHelper.ToRadians(185f),
						RadiusStart = 285f,
						RadiusEnd = 335f,
						WidthStart = 175f,
						WidthEnd = 105f,
						ZBiasEnd = -280f,
						Thick = 0.72f,
						Seed = 0.95f,
						Age = 0,
						MaxAge = 36,
						SweepFrames = 2,
						Opacity = 1.0f,
						RazorWiden = 0.60f,
						IsPreemptive = false,
						IsResurge = true,
						DepthDimBias = 0f
					});
					SpawnWaterRipple(new UltCoord3D(windupPoisedPos.F, WaterPlaneU, windupPoisedPos.Z), 230f, 36, 0.90f, doubleRing: true);
					SpawnWaterRipple(new UltCoord3D(flashEndLeftPos.F, WaterPlaneU, flashEndLeftPos.Z), 190f, 34, 0.75f, doubleRing: true);
				}

				UltCoord3D cleaveBladeDir = UltCoord3D.Lerp(Screen3D(0.88f, -0.18f, 0.42f), Screen3D(-0.92f, 0.06f, -0.38f), dashEase)
					.SafeNormalize(Screen3D(-0.92f, 0.06f, -0.38f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(-8f, 0f, -6f), cleaveBladeDir, BaseBladeLength3D * 1.15f, Screen3D(0f, 1f, 0.15f));
				BladeGlowIntensity = 1.35f;
			}
			else
			{
				// Sub-phase 3: Composed follow-through in deep -Z Left
				float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
				float settle = Ult3DProjection.EaseOutCubic(z);
				PlayerPos3D = UltCoord3D.Lerp(flashEndLeftPos, finalSettleLeftPos, settle);
				VisualDrawDirection = -1;
				PlayerLeanShear = MathHelper.Lerp(-0.46f, -0.18f, settle);
				PlayerBodyTilt = MathHelper.Lerp(-0.12f, 0f, settle);
				PlayerWidthScale = 1f;
				PlayerSquashY = MathHelper.Lerp(0.90f, 0.94f, settle);
				PlayerStretchAmount = 0f;

				UltCoord3D followDir = Screen3D(-0.88f, -0.22f, -0.42f).SafeNormalize(Screen3D(-0.88f, -0.22f, -0.42f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(-6f, -4f, -6f), followDir, BaseBladeLength3D, Screen3D(0f, 0.9f, 0.35f));
				BladeGlowIntensity = MathHelper.Lerp(1.0f, 0.40f, settle);
			}

			PlayerVel3D = PlayerPos3D - prevPos;
		}
	}
}
