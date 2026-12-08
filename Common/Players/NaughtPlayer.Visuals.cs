using System;
using ChrysosLib.UI;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Systems;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer
	{
		public override void Load()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal += DrawWithNaughtArmPose;
		}

		public override void Unload()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal -= DrawWithNaughtArmPose;
		}

		private static bool IsWorldPlayer(Player player) =>
			player != null && (uint)player.whoAmI < Main.maxPlayers
			&& ReferenceEquals(Main.player[player.whoAmI], player);

		private static bool IsHoldingNaught(Player player) =>
			player != null && player.active && !player.dead && !player.ghost
			&& player.HeldItem?.type == ModContent.ItemType<Naught>();

		private static bool IsIdleSheathPose(Player player, ModProjectile controller) =>
			player.itemAnimation <= 0 && controller == null;

		internal static bool CanDrawIdleSheath(Player player)
		{
			if (!IsHoldingNaught(player))
				return false;

			if (IsWorldPlayer(player))
				return IsIdleSheathPose(player, FindArmPoseController(player));

			return player.itemAnimation <= 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtHeldSwing>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtDash>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<SlashedDreamUltimate>()] == 0;
		}

		private static ModProjectile FindArmPoseController(Player player)
		{
			NaughtDash dash = null;
			NaughtHeldSwing swing = null;

			foreach (Projectile projectile in Main.ActiveProjectiles)
			{
				if (projectile.ModProjectile is not (SlashedDreamUltimate or NaughtDash or NaughtHeldSwing)
					|| CasterProjectile.GetCaster(projectile) != player)
					continue;

				switch (projectile.ModProjectile)
				{
					case SlashedDreamUltimate ultimate:
						return ultimate;
					case NaughtDash activeDash:
						dash ??= activeDash;
						break;
					case NaughtHeldSwing activeSwing:
						if (swing == null || projectile.whoAmI == player.heldProj)
							swing = activeSwing;
						break;
				}
			}

			return (ModProjectile)dash ?? swing;
		}

		private static void DrawWithNaughtArmPose(On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
			LegacyPlayerRenderer renderer, Camera camera, Player drawPlayer, Vector2 position,
			float rotation, Vector2 rotationOrigin, float shadow, float alpha, float scale, bool headOnly)
		{
			if (headOnly || !IsWorldPlayer(drawPlayer) || !drawPlayer.active || drawPlayer.dead || drawPlayer.ghost)
			{
				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
				return;
			}

			ModProjectile controller = FindArmPoseController(drawPlayer);
			if (controller is not SlashedDreamUltimate && !IsHoldingNaught(drawPlayer))
			{
				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
				return;
			}

			var frontArm = drawPlayer.compositeFrontArm;
			var backArm = drawPlayer.compositeBackArm;
			var bodyFrame = drawPlayer.bodyFrame;
			int direction = drawPlayer.direction;
			float gravDir = drawPlayer.gravDir;
			try
			{
				if (controller is SlashedDreamUltimate ultimate)
				{
					UltPlayerPose pose = ultimate.GetPlayerPose(drawPlayer);
					drawPlayer.direction = pose.Direction;
					drawPlayer.gravDir = pose.GravDir;
					drawPlayer.bodyFrame = pose.BodyFrame;
					drawPlayer.compositeFrontArm = pose.FrontArm;
					drawPlayer.compositeBackArm = pose.BackArm;
				}
				else if (controller is NaughtHeldSwing swing && swing.TryGetArmPose(
					out float frontRotation, out var frontStretch, out float backRotation, out var backStretch))
				{
					drawPlayer.SetCompositeArmFront(true, frontStretch, frontRotation);
					drawPlayer.SetCompositeArmBack(true, backStretch, backRotation);
				}
				else if (controller is NaughtDash)
				{
					float dir = drawPlayer.direction;
					float g = drawPlayer.gravDir;
					drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, -dir * 1.35f * g);
					drawPlayer.SetCompositeArmBack(true, Player.CompositeArmStretchAmount.ThreeQuarters, dir * 0.85f * g);
				}
				else if (IsIdleSheathPose(drawPlayer, controller))
				{
					float idleRotation = -drawPlayer.direction * 0.28f * drawPlayer.gravDir;
					drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Quarter, idleRotation);
				}

				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
			}
			finally
			{
				drawPlayer.compositeFrontArm = frontArm;
				drawPlayer.compositeBackArm = backArm;
				if (controller is SlashedDreamUltimate)
				{
					drawPlayer.bodyFrame = bodyFrame;
					drawPlayer.direction = direction;
					drawPlayer.gravDir = gravDir;
				}
			}
		}

		private void SyncLocalBuffMirrors()
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer)
				return;

			bool alive = Player.active && !Player.dead && !Player.ghost;

			int rainleafTicks = VoidPhasingCooldown > 0
				? (NihilityTimeStopSystem.IsFrozen ? Math.Max(2, VoidPhasingCooldown) : VoidPhasingCooldown)
				: 0;
			ChrysosBuffMirrorHelper.SyncLocalBuff(Player, ModContent.BuffType<RainleafCooldownBuff>(), alive && rainleafTicks > 0, rainleafTicks);

			int emancipatorTicks = IsEmancipatorCritActive ? Math.Max(2, EmancipatorCritBuffTimer) : 0;
			ChrysosBuffMirrorHelper.SyncLocalBuff(Player, ModContent.BuffType<EmancipatorWillBuff>(), alive && emancipatorTicks > 0, emancipatorTicks);

			int siphonTicks = IsSiphonMoveSpeedActive ? Math.Max(2, SiphonMoveSpeedTimer) : 0;
			ChrysosBuffMirrorHelper.SyncLocalBuff(Player, ModContent.BuffType<SiphonHasteBuff>(), alive && siphonTicks > 0, siphonTicks);

			ChrysosBuffMirrorHelper.SyncLocalBuff(Player, ModContent.BuffType<StillWaterFocusBuff>(), alive && IsStillWaterActive, 2);
		}

		private void UpdateClientPresentation()
		{
			if (Main.dedServ)
				return;

			SyncLocalBuffMirrors();

			if (!Main.dedServ && Player.whoAmI == Main.myPlayer && !Main.gamePaused)
			{
				if (octoboltShakeIntensity > 0.08f)
				{
					octoboltShakeIntensity *= 0.72f;
					if (octoboltShakeIntensity < 0.08f)
						octoboltShakeIntensity = 0f;
				}

				if (OctoboltVignetteTimer > 0)
					OctoboltVignetteTimer--;

				if (UltCameraRecoil.LengthSquared() > 0.01f)
				{
					UltCameraRecoil *= 0.80f;
					if (UltCameraRecoil.LengthSquared() < 0.04f)
						UltCameraRecoil = Vector2.Zero;
				}

				if (UltCameraLocked)
				{
					const float dt = 1f / 60f;
					ultCamCurrentScreenPos = ClampScreenPosition(
						StepCriticallyDampedSpring(ultCamCurrentScreenPos, ref ultCamVelocity, ultCamDesiredScreenPos, ultCamStiffness, dt));
					UltCameraZoom = MathHelper.Clamp(
						StepCriticallyDampedSpring(UltCameraZoom, ref ultCamZoomVel, ultCamDesiredZoom, ultCamZoomStiffness, dt),
						0.94f,
						1.10f);
					UltCameraVignetteIntensity = MathHelper.Lerp(UltCameraVignetteIntensity, ultCamDesiredVignette, 0.14f);
				}
			}

			if (!IsInUltimate)
			{
				ultLockedSlot = -1;
				if (IsUltVisualActive || UltCameraLocked || ActiveUltProjIndex >= 0)
				{
					ResetUltVisualAndCameraState(immediateCamera: false);
				}
			}
		}

		public override void HideDrawLayers(PlayerDrawSet drawInfo)
		{
			if (!drawInfo.headOnlyRender
				&& IsUltVisualActive && DomainNet.CanPresent(Player)
				&& drawInfo.drawPlayer.whoAmI == Player.whoAmI
				&& Ult3DRenderHandle.IsUltShaderAndRenderHealthy)
			{
				PlayerDrawLayers.HeldItem.Hide();
			}
		}

		public override void TransformDrawData(ref PlayerDrawSet drawInfo)
		{
			if (!drawInfo.headOnlyRender
				&& IsUltVisualActive
				&& drawInfo.drawPlayer.whoAmI == Player.whoAmI
				&& !NihilityAfterimageRenderer.IsGhostPassActive(drawInfo.drawPlayer))
			{
				SlashedDreamUltimate ult = FindActiveUltimate();
				if (ult != null)
				{
					Vector2 sourceCenterScreen = Player.MountedCenter - Main.screenPosition;
					Vector2 targetWorld = Ult3DProjection.Project(ult.PlayerPos3D, ult.SafeFrameOrigin, ult.LockedFacingDir, out float perspScale);
					Vector2 targetCenterScreen = targetWorld - Main.screenPosition;

					Ult3DProjection.ComputeAnisotropicScale(
						perspScale,
						ult.PlayerWidthScale,
						ult.PlayerSquashY,
						ult.PlayerStretchDir2D,
						ult.PlayerStretchAmount,
						out float scaleX,
						out float scaleY);

					float farFactor = MathHelper.Clamp(-ult.PlayerPos3D.Z / 340f, 0f, 1f);
					Color depthTint = Color.Lerp(Color.White, new Color(155, 108, 138), farFactor * 0.55f);

					Ult3DProjection.TransformPlayerDrawData(
						ref drawInfo,
						sourceCenterScreen,
						targetCenterScreen,
						scaleX,
						scaleY,
						ult.PlayerLeanShear,
						ult.PlayerBodyTilt,
						depthTint,
						tintStrength: 0f,
						alpha: 1f,
						minOpaqueFloor: 0.72f);
				}
				return;
			}

			if (VoidPhasingTimer <= 0 || drawInfo.headOnlyRender || NihilityAfterimageRenderer.IsGhostPassActive(drawInfo.drawPlayer))
				return;

			float pulse = 0.38f + MathF.Sin(Main.GlobalTimeWrappedHourly * 14f) * 0.06f;
			float alpha = VoidPhasingTimer < 15
				? MathHelper.Lerp(1f, pulse, VoidPhasingTimer / 15f)
				: pulse;

			Color ghostTint = new Color(175, 115, 255);
			float tintStrength = VoidPhasingTimer < 15
				? MathHelper.Lerp(0f, 0.45f, VoidPhasingTimer / 15f)
				: 0.45f;

			for (int i = 0; i < drawInfo.DrawDataCache.Count; i++)
			{
				DrawData data = drawInfo.DrawDataCache[i];
				Color src = data.color;
				Color blended = Color.Lerp(src, ghostTint, tintStrength);
				blended.A = src.A;
				data.color = blended * alpha;
				drawInfo.DrawDataCache[i] = data;
			}
		}
	}
}
