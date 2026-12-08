using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate
	{
		private void EvaluateRainblade1(UltCoord3D prevPos)
		{
			float preFwd = ResolvePreemptiveForwardOffset(58f);
			UltCoord3D preEndPos = new(preFwd, -6f, -215f);
			UltCoord3D coilPos = new(preFwd * 0.72f, -12f, -230f);
			UltCoord3D realApexPos = Screen3D(40f, 2f, 166f);
			UltCoord3D zanshinEndPos = Screen3D(44f, -6f, 160f);

			if (swingTimer <= prePhaseEndTick)
			{
				EvaluateRainblade1Preemptive(prevPos, preFwd, preEndPos);
			}
			else if (swingTimer < coilEndTick)
			{
				// Sub-phase 2: Grounded coiled stillness in -Z, telegraphing explosive reversal to +Z
				if (!windupAudioPlayed)
				{
					windupAudioPlayed = true;
					PlayWindupSounds();
					SpawnWaterRipple(new UltCoord3D(coilPos.F, WaterPlaneU, coilPos.Z), 110f, 26, 0.60f, doubleRing: true);
				}

				float c = (swingTimer - prePhaseEndTick) / (float)Math.Max(1, coilEndTick - prePhaseEndTick);
				PlayerPos3D = UltCoord3D.Lerp(preEndPos, coilPos, c);
				VisualDrawDirection = -LockedFacingDir;
				PlayerLeanShear = MathHelper.Lerp(0.18f * LockedFacingDir, -0.34f * LockedFacingDir, c);
				PlayerBodyTilt = -0.06f * LockedFacingDir;
				PlayerWidthScale = 1f;
				PlayerSquashY = MathHelper.Lerp(0.88f, 0.82f, c);
				PlayerStretchAmount = 0f;
				BladeGlowIntensity = 0.55f + 0.25f * c;

				SetBladeFromDirection(PlayerPos3D + new UltCoord3D(-4f, -6f, -6f), new UltCoord3D(-0.88f, -0.18f, -0.44f), BaseBladeLength3D, new UltCoord3D(0f, 0.9f, 0.35f));
			}
			else if (swingTimer <= blurEndTick)
			{
				// Sub-phase 3: Explosive 1-3f Dash-Blur reversing violently toward Screen (+Z, Right)
				float u = (swingTimer - coilEndTick) / (float)Math.Max(1, blurEndTick - coilEndTick);
				float dashEase = Ult3DProjection.EaseOutCubic(u);
				PlayerPos3D = UltCoord3D.Lerp(coilPos, realApexPos, dashEase);
				VisualDrawDirection = 1;
				PlayerLeanShear = MathHelper.Lerp(-0.15f, 0.46f, dashEase);
				PlayerBodyTilt = 0.08f * dashEase;
				PlayerWidthScale = 1.08f;
				PlayerSquashY = 0.90f;
				ApplyDashStretch(prevPos, PlayerPos3D, 1.55f * MathF.Sin(MathHelper.Clamp(u, 0.1f, 0.95f) * MathHelper.Pi));
				EmitDashEchoes(prevPos, PlayerPos3D, count: 3, starkLead: true, initialAlpha: 0.65f);
				EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 3);

				if (!realRibbonSpawned)
				{
					realRibbonSpawned = true;
					ActiveRibbons.Add(new UltSlashRibbon3D
					{
						Center3D = Screen3D(18f, -2f, 20f),
						AxisU3D = Screen3D(0.88f, -0.04f, 0.47f),
						AxisV3D = Screen3D(-0.45f, 0.12f, 0.89f),
						StartAngle = MathHelper.ToRadians(-140f),
						EndAngle = MathHelper.ToRadians(28f),
						RadiusStart = 175f,
						RadiusEnd = 245f,
						WidthStart = 76f,
						WidthEnd = 132f,
						ZBiasEnd = 148f,
						Thick = 0.62f,
						Seed = 0.31f,
						Age = 0,
						MaxAge = 26,
						SweepFrames = Math.Max(2, blurEndTick - coilEndTick),
						Opacity = 1.0f,
						RazorWiden = 0.48f,
						IsPreemptive = false,
						IsResurge = false,
						DepthDimBias = 0f
					});
					SpawnWaterRipple(new UltCoord3D(realApexPos.F, WaterPlaneU, realApexPos.Z), 190f, 34, 0.85f, doubleRing: true);
				}

				// Torso-first lag: hilt leads while blade tip whips across the foreground
				float whipT = MathHelper.Clamp(u * 1.18f - 0.12f, 0f, 1f);
				UltCoord3D bladeDir = UltCoord3D.Lerp(Screen3D(-0.85f, -0.10f, -0.48f), Screen3D(0.92f, 0.08f, 0.38f), Ult3DProjection.EaseOutCubic(whipT))
					.SafeNormalize(Screen3D(1f, 0f, 0.4f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(10f, -2f, 14f), bladeDir, BaseBladeLength3D * 1.06f, Screen3D(0f, 0.94f, -0.34f));
				BladeGlowIntensity = 1.05f;
			}
			else
			{
				// Sub-phase 4: Held Zanshin follow-through pivoting smoothly on lead foot in foreground +Z
				float z = (swingTimer - blurEndTick) / (float)Math.Max(1, swingDuration - blurEndTick);
				float settle = Ult3DProjection.EaseOutCubic(z);
				PlayerPos3D = UltCoord3D.Lerp(realApexPos, zanshinEndPos, settle);
				VisualDrawDirection = 1;
				PlayerLeanShear = MathHelper.Lerp(0.46f, 0.22f, settle);
				PlayerBodyTilt = MathHelper.Lerp(0.08f, 0.02f, settle);
				PlayerWidthScale = 1f;
				PlayerSquashY = MathHelper.Lerp(0.88f, 0.92f, settle);
				PlayerStretchAmount = 0f;

				UltCoord3D followDir = UltCoord3D.Lerp(Screen3D(0.92f, 0.08f, 0.38f), Screen3D(0.76f, -0.14f, -0.63f), settle)
					.SafeNormalize(Screen3D(0.8f, -0.1f, -0.5f));
				SetBladeFromDirection(PlayerPos3D + Screen3D(8f, -3f, 8f), followDir, BaseBladeLength3D, Screen3D(0.2f, 0.92f, -0.32f));
				BladeGlowIntensity = MathHelper.Lerp(0.85f, 0.38f, settle);
			}

			PlayerVel3D = PlayerPos3D - prevPos;
		}

		private void EvaluateRainblade1Preemptive(UltCoord3D prevPos, float preFwd, UltCoord3D preEndPos)
		{
			// Sub-phase 1: Committed Forward-into-Background (+F, -Z) preemptive lunge across the enemy plane
			float p = swingTimer / (float)Math.Max(1, prePhaseEndTick);
			int preDashStart = Math.Max(1, prePhaseEndTick / 4);
			int preDashEnd = Math.Max(preDashStart + 1, (int)MathF.Round(prePhaseEndTick * 0.62f));

			if (swingTimer == 1)
			{
				if (Main.netMode == NetmodeID.SinglePlayer)
					SoundEngine.PlaySound(WeepSound.KatanaA with { Volume = 0.62f, Pitch = 0.25f }, Owner.Center);
				else if (Main.netMode == NetmodeID.Server)
					Cue(29, 0);
				SpawnWaterRipple(new UltCoord3D(stageStartPos3D.F, WaterPlaneU, stageStartPos3D.Z), 95f, 24, 0.55f, doubleRing: false);
			}

			if (swingTimer < preDashStart)
			{
				PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, stageStartPos3D + new UltCoord3D(-8f, -5f, 18f), swingTimer / (float)preDashStart);
				VisualDrawDirection = LockedFacingDir;
				PlayerLeanShear = -0.14f * LockedFacingDir;
				PlayerSquashY = 0.88f;
				PlayerStretchAmount = 0f;
				SetBladeFromDirection(PlayerPos3D + new UltCoord3D(6f, -2f, 8f), new UltCoord3D(0.55f, 0.22f, 0.80f), BaseBladeLength3D, new UltCoord3D(0f, 1f, 0f));
			}
			else if (swingTimer <= preDashEnd)
			{
				float u = (swingTimer - preDashStart) / (float)Math.Max(1, preDashEnd - preDashStart);
				float dashEase = Ult3DProjection.EaseOutCubic(u);
				PlayerPos3D = UltCoord3D.Lerp(stageStartPos3D, preEndPos, dashEase);
				VisualDrawDirection = LockedFacingDir;
				PlayerLeanShear = 0.36f * LockedFacingDir;
				PlayerSquashY = 0.90f;
				ApplyDashStretch(prevPos, PlayerPos3D, 1.12f * MathF.Sin(u * MathHelper.Pi));
				EmitDashEchoes(prevPos, PlayerPos3D, count: 2, starkLead: false, initialAlpha: 0.44f);
				EmitWaterSprayAlongPath(prevPos, PlayerPos3D, 2);

				if (!preRibbonSpawned)
				{
					preRibbonSpawned = true;
					ActiveRibbons.Add(new UltSlashRibbon3D
					{
						Center3D = new UltCoord3D(preFwd * 0.78f, -3f, -85f),
						AxisU3D = new UltCoord3D(0.86f, -0.05f, 0.50f),
						AxisV3D = new UltCoord3D(-0.48f, 0.08f, 0.87f),
						StartAngle = MathHelper.ToRadians(30f),
						EndAngle = MathHelper.ToRadians(-140f),
						RadiusStart = 140f,
						RadiusEnd = 180f,
						WidthStart = 46f,
						WidthEnd = 62f,
						ZBiasEnd = -95f,
						Thick = 0.48f,
						Seed = 0.17f,
						Age = 0,
						MaxAge = Math.Max(10, prePhaseEndTick + 4),
						SweepFrames = Math.Max(2, preDashEnd - preDashStart + 1),
						Opacity = 0.82f,
						RazorWiden = 0.24f,
						IsPreemptive = true,
						IsResurge = false,
						DepthDimBias = 0.14f
					});
				}

				// Torso-first whip slicing across +F from foreground/neutral into -Z background
				float whipT = MathHelper.Clamp(u * 1.15f - 0.10f, 0f, 1f);
				UltCoord3D sweepDir = UltCoord3D.Lerp(new UltCoord3D(0.50f, 0.14f, 0.85f), new UltCoord3D(-0.35f, -0.10f, -0.93f), Ult3DProjection.EaseOutCubic(whipT))
					.SafeNormalize(new UltCoord3D(0.75f, 0f, -0.65f));
				SetBladeFromDirection(PlayerPos3D + new UltCoord3D(8f, -2f, -4f), sweepDir, BaseBladeLength3D * 1.02f, new UltCoord3D(0f, 1f, 0f));
			}
			else
			{
				PlayerPos3D = preEndPos;
				VisualDrawDirection = LockedFacingDir;
				PlayerLeanShear = 0.26f * LockedFacingDir;
				PlayerSquashY = 0.88f;
				PlayerStretchAmount = 0f;
				SetBladeFromDirection(PlayerPos3D + new UltCoord3D(6f, -4f, -6f), new UltCoord3D(-0.35f, -0.12f, -0.92f), BaseBladeLength3D, new UltCoord3D(0f, 1f, 0f));
			}

			BladeGlowIntensity = 0.42f;
			PlayerWidthScale = 1f;
			PlayerBodyTilt = 0.06f * LockedFacingDir * p;
		}
	}
}
