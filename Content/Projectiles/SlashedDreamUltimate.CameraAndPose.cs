using System;
using ChrysosLib;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class SlashedDreamUltimate
	{
		private Vector2 ComputeCombatAnchorScreenPos()
		{
			Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
			NPC primary = FindPrimaryTarget();
			Vector2 targetOffset = Vector2.Zero;
			if (primary != null)
			{
				Vector2 toTarget = (primary.Center - UltOrigin) * 0.26f;
				float len = toTarget.Length();
				if (len > 135f)
					toTarget *= 135f / len;
				targetOffset = toTarget;
			}
			return NaughtPlayer.ClampScreenPosition(UltOrigin + targetOffset - halfScreen);
		}

		private void UpdateUltCameraDirector(NaughtPlayer np)
		{
			if (np == null || !np.UltCameraLocked || Owner.whoAmI != Main.myPlayer || Main.dedServ)
				return;

			Vector2 halfScreen = new(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
			Vector2 baseAnchorScreen = ComputeCombatAnchorScreenPos();
			np.UpdateUltBaseAnchor(baseAnchorScreen);

			Vector2 projectedPlayer2D = Ult3DProjection.Project(PlayerPos3D, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 playerRel = projectedPlayer2D - SafeFrameOrigin;
			Vector2 softFollow = playerRel * 0.36f;
			float followLen = softFollow.Length();
			if (followLen > 165f)
				softFollow *= 165f / followLen;

			if (Timer <= UnsheathDuration)
			{
				float ease = Ult3DProjection.EaseInOutQuart(MathHelper.Clamp(Timer / (float)UnsheathDuration, 0f, 1f));
				np.SetUltCameraTarget(
					baseAnchorScreen,
					posStiffness: 5.5f,
					desiredZoom: MathHelper.Lerp(1.00f, 1.06f, ease),
					zoomStiffness: 5.0f,
					desiredVignette: MathHelper.Lerp(0.18f, 0.36f, ease));
				return;
			}

			if (isSheathing)
			{
				float returnEase = Ult3DProjection.EaseOutCubic(MathHelper.Clamp(sheathTimer / (float)(SheathSlideDuration * 0.85f), 0f, 1f));
				Vector2 restScreen = NaughtPlayer.ClampScreenPosition(UltOrigin - halfScreen + softFollow * (1f - returnEase));
				np.SetUltCameraTarget(
					restScreen,
					posStiffness: MathHelper.Lerp(5.8f, 8.2f, returnEase),
					desiredZoom: 1.00f,
					zoomStiffness: 6.5f,
					desiredVignette: 0.0f);
				return;
			}

			Vector2 lookAhead = new(LockedFacingDir * 18f, 0f);
			float posStiffness = 8.2f;
			float desiredZoom = 1.045f;
			float zoomStiffness = 6.0f;
			float desiredVignette = 0.32f;

			if (isSwinging)
			{
				if (swingType == 0 || swingType == 1)
				{
					Vector2 preLook = new(LockedFacingDir * 24f, swingType == 1 ? 14f : 0f);
					Vector2 realLook = swingType == 0 ? new Vector2(LockedFacingDir * 34f, 0f) : new Vector2(-30f, -20f);
					if (swingTimer <= prePhaseEndTick)
					{
						lookAhead = preLook;
						posStiffness = 7.2f;
						desiredZoom = 1.045f;
						zoomStiffness = 7.0f;
						desiredVignette = 0.34f;
					}
					else if (swingTimer < coilEndTick)
					{
						lookAhead = realLook;
						posStiffness = 9.5f;
						desiredZoom = 1.06f;
						zoomStiffness = 8.5f;
						desiredVignette = 0.42f;
					}
					else if (swingTimer <= blurEndTick)
					{
						lookAhead = realLook * 0.65f;
						posStiffness = 4.6f;
						desiredZoom = 1.005f;
						zoomStiffness = 10.5f;
						desiredVignette = 0.56f;
					}
					else
					{
						lookAhead = realLook * 0.75f;
						posStiffness = 8.6f;
						desiredZoom = 1.035f;
						zoomStiffness = 6.5f;
						desiredVignette = 0.36f;
					}
				}
				else if (swingType == 2)
				{
					Vector2 crashLook = new Vector2(24f, 26f);
					if (swingTimer < coilEndTick)
					{
						lookAhead = crashLook;
						posStiffness = 9.2f;
						desiredZoom = 1.065f;
						zoomStiffness = 8.5f;
						desiredVignette = 0.46f;
					}
					else if (swingTimer <= blurEndTick)
					{
						lookAhead = crashLook * 0.6f;
						posStiffness = 4.5f;
						desiredZoom = 0.995f;
						zoomStiffness = 11.0f;
						desiredVignette = 0.62f;
					}
					else
					{
						lookAhead = new Vector2(18f, 10f);
						posStiffness = 8.4f;
						desiredZoom = 1.04f;
						zoomStiffness = 6.5f;
						desiredVignette = 0.38f;
					}
				}
				else
				{
					if (swingTimer < coilEndTick)
					{
						lookAhead = new Vector2(-38f, 0f);
						posStiffness = 8.0f;
						desiredZoom = 1.085f;
						zoomStiffness = 5.5f;
						desiredVignette = 0.58f;
					}
					else if (swingTimer <= blurEndTick)
					{
						lookAhead = new Vector2(-24f, 0f);
						posStiffness = 4.2f;
						desiredZoom = 0.965f;
						zoomStiffness = 12.5f;
						desiredVignette = 0.68f;
					}
					else
					{
						lookAhead = new Vector2(-22f, 0f);
						posStiffness = 7.8f;
						desiredZoom = 1.00f;
						zoomStiffness = 6.5f;
						desiredVignette = 0.40f;
					}
				}
			}

			Vector2 desiredScreen = NaughtPlayer.ClampScreenPosition(baseAnchorScreen + softFollow + lookAhead);
			np.SetUltCameraTarget(desiredScreen, posStiffness, desiredZoom, zoomStiffness, desiredVignette);
		}

		private void SetBladeFromDirection(UltCoord3D hilt, UltCoord3D dir3D, float length, UltCoord3D broadsideHint)
		{
			Hilt3D = hilt;
			Tip3D = hilt + dir3D * length;
			BladeBroadsideNormal3D = broadsideHint;
		}

		private void ApplyDashStretch(UltCoord3D fromPos, UltCoord3D toPos, float amount)
		{
			Vector2 p0 = Ult3DProjection.Project(fromPos, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 p1 = Ult3DProjection.Project(toPos, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 delta = p1 - p0;
			PlayerStretchDir2D = delta.LengthSquared() > 1f ? Vector2.Normalize(delta) : new Vector2(VisualDrawDirection, 0f);
			PlayerStretchAmount = Math.Max(0f, amount);
		}

		private void EmitDashEchoes(UltCoord3D fromPos, UltCoord3D toPos, int count, bool starkLead, float initialAlpha)
		{
			if (Main.dedServ || count <= 0)
				return;

			for (int i = 0; i < count; i++)
			{
				float t = i / (float)count;
				UltCoord3D samplePos = UltCoord3D.Lerp(fromPos, toPos, t);
				Afterimages.Add(new UltAfterimage3D
				{
					Pos3D = samplePos,
					LeanShear = PlayerLeanShear * MathHelper.Lerp(0.75f, 1.05f, t),
					BodyTilt = PlayerBodyTilt,
					WidthScale = PlayerWidthScale,
					SquashY = PlayerSquashY,
					StretchDir2D = PlayerStretchDir2D,
					StretchAmount = PlayerStretchAmount * MathHelper.Lerp(0.55f, 1.0f, t),
					DrawDirection = VisualDrawDirection,
					Age = 0,
					MaxAge = starkLead ? 15 : 11,
					InitialAlpha = initialAlpha * MathHelper.Lerp(0.55f, 1.0f, t),
					StarkWhiteLead = starkLead && i >= count - 2
				});
			}
		}

		private void EmitWaterSprayAlongPath(UltCoord3D fromPos, UltCoord3D toPos, int sprayCount)
		{
			if (Main.dedServ)
				return;

			Vector2 p0 = Ult3DProjection.Project(fromPos, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 p1 = Ult3DProjection.Project(toPos, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 velDir = (p1 - p0).SafeNormalize(new Vector2(VisualDrawDirection, 0f));

			for (int i = 0; i < sprayCount; i++)
			{
				float t = Main.rand.NextFloat();
				Vector2 pos = Vector2.Lerp(p0, p1, t) + Main.rand.NextVector2Circular(18f, 18f);
				Vector2 vel = velDir * Main.rand.NextFloat(3.5f, 9f) + new Vector2(Main.rand.NextFloat(-2f, 2f), Main.rand.NextFloat(-4f, 1f));
				if (i % 2 == 0)
					WeepParticles.Spawn<VoidSparkPRT>(pos, vel, new Color(255, 45, 80), Main.rand.NextFloat(0.7f, 1.25f));
				else
					WeepParticles.Spawn<CrimsonPetalPRT>(pos, vel * 0.7f, new Color(245, 30, 55, 230), Main.rand.NextFloat(0.7f, 1.15f));
			}
		}

		private void SpawnWaterRipple(UltCoord3D center3D, float maxRadius, int maxAge, float opacity, bool doubleRing)
		{
			if (Main.dedServ)
				return;
			WaterRipples.Add(new UltWaterRipple3D
			{
				Center3D = center3D,
				MaxRadius = maxRadius,
				Age = 0,
				MaxAge = maxAge,
				Opacity = opacity,
				DoubleRing = doubleRing
			});
		}

		internal UltPlayerPose GetPlayerPose(Player owner)
		{
			// A spawn can be drawn before its first AI tick or before its first replica sample.
			int direction = hasSetFreezePos ? LockedFacingDir : owner.direction;
			return playerPose ?? CreatePlayerPose(owner, direction, -0.28f * direction, -0.22f * direction,
				Player.CompositeArmStretchAmount.ThreeQuarters, Player.CompositeArmStretchAmount.ThreeQuarters);
		}

		private UltPlayerPose EvaluatePlayerPose(Player owner)
		{
			int drawDir = VisualDrawDirection >= 0 ? 1 : -1;

			if (Timer <= UnsheathDuration || isSheathing)
			{
				float progress = isSheathing ? sheathTimer / (float)SheathSlideDuration : Timer / (float)UnsheathDuration;
				progress = MathHelper.Clamp(progress, 0f, 1f);
				float eased = ChrysosEasing.QuadOut(progress);
				float frontArmAngle = -drawDir * MathHelper.Lerp(0.28f, 0.58f, isSheathing ? 1f - eased : eased);
				return CreatePlayerPose(owner, drawDir, frontArmAngle, -drawDir * 0.22f,
					Player.CompositeArmStretchAmount.ThreeQuarters, Player.CompositeArmStretchAmount.ThreeQuarters);
			}

			// Compute composite arm rotation dynamically from the projected 2D hilt->tip blade angle!
			Vector2 hilt2D = Ult3DProjection.Project(Hilt3D, SafeFrameOrigin, LockedFacingDir, out _);
			Vector2 tip2D = Ult3DProjection.Project(Tip3D, SafeFrameOrigin, LockedFacingDir, out _);
			float blade2DRot = (tip2D - hilt2D).ToRotation();

			float armAngle = drawDir > 0 ? blade2DRot - MathHelper.PiOver2 : 3f * MathHelper.PiOver2 - blade2DRot;
			return CreatePlayerPose(owner, drawDir, armAngle, -drawDir * 0.20f,
				isSwinging ? Player.CompositeArmStretchAmount.Full : Player.CompositeArmStretchAmount.ThreeQuarters,
				Player.CompositeArmStretchAmount.Quarter);
		}

		private static UltPlayerPose CreatePlayerPose(Player owner, int direction, float frontAngle, float backAngle,
			Player.CompositeArmStretchAmount frontStretch, Player.CompositeArmStretchAmount backStretch)
		{
			// Shoot-style PlayerFrame can select aiming frames while LockCaster keeps itemAnimation alive.
			// Those frames also supply baked-in arms for armor that uses the old framing code.
			Rectangle bodyFrame = owner.bodyFrame;
			bodyFrame.Y = 0;
			// These are draw-space angles. The player setters would flip world-space angles with gravity.
			return new UltPlayerPose(direction, owner.gravDir, bodyFrame, owner.legFrame,
				new Player.CompositeArmData(true, frontStretch, frontAngle),
				new Player.CompositeArmData(true, backStretch, backAngle));
		}
	}
}
