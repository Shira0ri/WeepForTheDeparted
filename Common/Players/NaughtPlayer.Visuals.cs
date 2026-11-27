using System;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.Graphics;
using Terraria.Graphics.Renderers;
using Terraria.DataStructures;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Items.Weapons;
using WeepForTheDeparted.Content.Projectiles;

namespace WeepForTheDeparted.Common.Players
{
	public partial class NaughtPlayer
	{
		private sealed class UltimateArmPose
		{
			public Player.CompositeArmData Front;
			public Player.CompositeArmData Back;
		}

		private static readonly ConditionalWeakTable<SlashedDreamUltimate, UltimateArmPose> ultimateArmPoses = new();

		public override void Load()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal += DrawWithNaughtArmPose;
			On_Projectile.AI += CaptureUltimateArmPose;
		}

		public override void Unload()
		{
			if (Main.dedServ)
				return;

			On_LegacyPlayerRenderer.DrawPlayerInternal -= DrawWithNaughtArmPose;
			On_Projectile.AI -= CaptureUltimateArmPose;
			ultimateArmPoses.Clear();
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

			// Keep the existing sheath visibility for dummy players.
			return player.itemAnimation <= 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtHeldSwing>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<NaughtDash>()] == 0
				&& player.ownedProjectileCounts[ModContent.ProjectileType<SlashedDreamUltimate>()] == 0;
		}

		private static ModProjectile FindArmPoseController(Player player)
		{
			NaughtDash dash = null;
			NaughtHeldSwing swing = null;

			// Projectile counts can lag spawns and kills. Check live instances on each draw.
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile projectile = Main.projectile[i];
				if (!projectile.active || CasterProjectile.Slot(projectile) != player.whoAmI)
					continue;

				switch (projectile.ModProjectile)
				{
					case SlashedDreamUltimate ultimate:
						return ultimate;
					case NaughtDash activeDash:
						dash ??= activeDash;
						break;
					case NaughtHeldSwing activeSwing:
						if (swing == null || i == player.heldProj)
							swing = activeSwing;
						break;
				}
			}

			return (ModProjectile)dash ?? swing;
		}

		private static void CaptureUltimateArmPose(On_Projectile.orig_AI orig, Projectile projectile)
		{
			if (projectile.ModProjectile is not SlashedDreamUltimate ultimate
				|| CasterProjectile.GetCaster(projectile) is not { } owner)
			{
				orig(projectile);
				return;
			}

			var frontArm = owner.compositeFrontArm;
			var backArm = owner.compositeBackArm;
			try
			{
				// The Ultimate writes both arms after advancing its choreography. Hitstop writes neither.
				owner.compositeFrontArm.enabled = false;
				owner.compositeBackArm.enabled = false;
				orig(projectile);
				if (projectile.active && owner.compositeFrontArm.enabled && owner.compositeBackArm.enabled)
				{
					UltimateArmPose pose = ultimateArmPoses.GetValue(ultimate, static _ => new UltimateArmPose());
					pose.Front = owner.compositeFrontArm;
					pose.Back = owner.compositeBackArm;
				}
			}
			finally
			{
				owner.compositeFrontArm = frontArm;
				owner.compositeBackArm = backArm;
			}
		}

		private static void DrawWithNaughtArmPose(On_LegacyPlayerRenderer.orig_DrawPlayerInternal orig,
			LegacyPlayerRenderer renderer, Camera camera, Player drawPlayer, Vector2 position,
			float rotation, Vector2 rotationOrigin, float shadow, float alpha, float scale, bool headOnly)
		{
			if (headOnly || !IsWorldPlayer(drawPlayer) || !IsHoldingNaught(drawPlayer))
			{
				orig(renderer, camera, drawPlayer, position, rotation, rotationOrigin, shadow, alpha, scale, headOnly);
				return;
			}

			ModProjectile controller = FindArmPoseController(drawPlayer);
			var frontArm = drawPlayer.compositeFrontArm;
			var backArm = drawPlayer.compositeBackArm;
			try
			{
				if (controller is SlashedDreamUltimate ultimate)
				{
					if (ultimateArmPoses.TryGetValue(ultimate, out UltimateArmPose pose))
					{
						drawPlayer.compositeFrontArm = pose.Front;
						drawPlayer.compositeBackArm = pose.Back;
					}
				}
				else if (controller is NaughtHeldSwing swing && swing.TryGetFrontArmRotation(out float swingRotation))
				{
					drawPlayer.SetCompositeArmFront(true, Player.CompositeArmStretchAmount.Full, swingRotation);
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
			}
		}

		// Ultimate 3D choreography damped cinematic camera, dynamic zoom, & offscreen warped player state
		public bool UltCameraLocked { get; private set; }
		public Vector2 UltLockedScreenPos => ClampScreenPosition(ultCamCurrentScreenPos);
		public Vector2 UltBaseAnchorScreenPos => ultBaseAnchorScreenPos;
		public Vector2 UltCameraVelocity => ultCamVelocity;
		public Vector2 UltCameraRecoil { get; private set; }
		public float UltCameraZoom { get; private set; } = 1f;
		public float UltCameraVignetteIntensity { get; private set; }

		private Vector2 ultBaseAnchorScreenPos;
		private Vector2 ultCamCurrentScreenPos;
		private Vector2 ultCamDesiredScreenPos;
		private Vector2 ultCamVelocity;
		private float ultCamStiffness = 7.5f;
		private float ultCamDesiredZoom = 1f;
		private float ultCamZoomVel = 0f;
		private float ultCamZoomStiffness = 6.5f;
		private float ultCamDesiredVignette = 0f;
		private Vector2 ultReleaseStartScreenPos;
		private float ultReleaseStartZoom = 1f;
		private float ultReleaseStartVignette = 0f;
		private int ultCameraReleaseTicks = 0;
		private int ultCameraReleaseDuration = 18;
		private ulong lastUltCameraTick = ulong.MaxValue;

		public bool IsUltVisualActive { get; set; }
		public int ActiveUltProjIndex { get; set; } = -1;

		internal Content.Projectiles.SlashedDreamUltimate FindActiveUltimate()
		{
			if (ActiveUltProjIndex >= 0 && ActiveUltProjIndex < Main.maxProjectiles)
			{
				Projectile cached = Main.projectile[ActiveUltProjIndex];
				if (cached.active && cached.ModProjectile is Content.Projectiles.SlashedDreamUltimate cachedUlt && cachedUlt.Owner == Player)
					return cachedUlt;
			}

			int ultType = ModContent.ProjectileType<Content.Projectiles.SlashedDreamUltimate>();
			for (int i = 0; i < Main.maxProjectiles; i++)
			{
				Projectile p = Main.projectile[i];
				if (p.active && p.type == ultType && p.ModProjectile is Content.Projectiles.SlashedDreamUltimate scannedUlt && scannedUlt.Owner == Player)
				{
					ActiveUltProjIndex = i;
					return scannedUlt;
				}
			}

			return null;
		}

		public static Vector2 ClampScreenPosition(Vector2 pos)
		{
			float maxX = Math.Max(0f, Main.maxTilesX * 16f - Main.screenWidth);
			float maxY = Math.Max(0f, Main.maxTilesY * 16f - Main.screenHeight);
			return new Vector2(MathHelper.Clamp(pos.X, 0f, maxX), MathHelper.Clamp(pos.Y, 0f, maxY));
		}

		public void BeginUltCamera(Vector2 initialScreenPos, Vector2 baseAnchorScreenPos)
		{
			Ult3DRenderHandle.ResetSessionHealth();
			UltCameraLocked = true;
			ultBaseAnchorScreenPos = ClampScreenPosition(baseAnchorScreenPos);
			ultCamCurrentScreenPos = ClampScreenPosition(initialScreenPos);
			ultCamDesiredScreenPos = ultBaseAnchorScreenPos;
			ultCamVelocity = Vector2.Zero;
			ultCamStiffness = 6.2f;
			UltCameraRecoil = Vector2.Zero;
			UltCameraZoom = 1f;
			ultCamDesiredZoom = 1.04f;
			ultCamZoomVel = 0f;
			ultCamZoomStiffness = 5.5f;
			UltCameraVignetteIntensity = 0f;
			ultCamDesiredVignette = 0.28f;
			ultCameraReleaseTicks = 0;
			lastUltCameraTick = Main.GameUpdateCount;
		}

		public void SetUltCameraTarget(
			Vector2 desiredScreenPos,
			float posStiffness,
			float desiredZoom,
			float zoomStiffness,
			float desiredVignette)
		{
			ultCamDesiredScreenPos = ClampScreenPosition(desiredScreenPos);
			ultCamStiffness = MathHelper.Clamp(posStiffness, 2.5f, 16f);
			ultCamDesiredZoom = MathHelper.Clamp(desiredZoom, 0.95f, 1.09f);
			ultCamZoomStiffness = MathHelper.Clamp(zoomStiffness, 2.5f, 16f);
			ultCamDesiredVignette = MathHelper.Clamp(desiredVignette, 0f, 1f);
		}

		public void UpdateUltBaseAnchor(Vector2 baseAnchorScreenPos)
		{
			ultBaseAnchorScreenPos = ClampScreenPosition(baseAnchorScreenPos);
		}

		public void PunchUltCameraZoom(float zoomVelocityKick, float immediateDelta = 0f)
		{
			UltCameraZoom = MathHelper.Clamp(UltCameraZoom + immediateDelta, 0.94f, 1.10f);
			ultCamZoomVel += zoomVelocityKick;
		}

		public void LockUltCamera(Vector2 screenPos)
		{
			BeginUltCamera(screenPos, screenPos);
		}

		public void AddUltCameraRecoil(Vector2 impulse)
		{
			UltCameraRecoil += impulse;
			if (UltCameraRecoil.LengthSquared() > 34f * 34f)
			{
				UltCameraRecoil = Vector2.Normalize(UltCameraRecoil) * 34f;
			}
		}

		private static Vector2 StepCriticallyDampedSpring(Vector2 current, ref Vector2 velocity, Vector2 target, float omega, float dt)
		{
			float f = 1f + 2f * dt * omega;
			float oo = omega * omega;
			float hoo = dt * oo;
			float hhoo = dt * hoo;
			float detInv = 1f / (f + hhoo);
			Vector2 nextPos = (f * current + dt * velocity + hhoo * target) * detInv;
			velocity = (velocity + hoo * (target - current)) * detInv;
			return nextPos;
		}

		private static float StepCriticallyDampedSpring(float current, ref float velocity, float target, float omega, float dt)
		{
			float f = 1f + 2f * dt * omega;
			float oo = omega * omega;
			float hoo = dt * oo;
			float hhoo = dt * hoo;
			float detInv = 1f / (f + hhoo);
			float nextVal = (f * current + dt * velocity + hhoo * target) * detInv;
			velocity = (velocity + hoo * (target - current)) * detInv;
			return nextVal;
		}

		public void ReleaseUltCamera(bool immediate = false)
		{
			if (immediate || !UltCameraLocked)
			{
				UltCameraLocked = false;
				UltCameraRecoil = Vector2.Zero;
				ultCamVelocity = Vector2.Zero;
				ultCamZoomVel = 0f;
				UltCameraZoom = 1f;
				ultCamDesiredZoom = 1f;
				UltCameraVignetteIntensity = 0f;
				ultCamDesiredVignette = 0f;
				ultCameraReleaseTicks = 0;
				return;
			}

			ultReleaseStartScreenPos = ClampScreenPosition(ultCamCurrentScreenPos + UltCameraRecoil);
			ultReleaseStartZoom = UltCameraZoom;
			ultReleaseStartVignette = UltCameraVignetteIntensity;
			UltCameraLocked = false;
			UltCameraRecoil = Vector2.Zero;
			ultCamVelocity = Vector2.Zero;
			ultCamZoomVel = 0f;
			ultCameraReleaseDuration = 18;
			ultCameraReleaseTicks = ultCameraReleaseDuration;
			lastUltCameraTick = Main.GameUpdateCount;
		}

		public void ResetUltVisualAndCameraState(bool immediateCamera = true)
		{
			IsUltVisualActive = false;
			ActiveUltProjIndex = -1;
			ReleaseUltCamera(immediateCamera);
		}


		public override void ModifyScreenPosition()
		{
			if (Main.dedServ || Main.gameMenu || Player.whoAmI != Main.myPlayer)
				return;

			if (UltCameraLocked)
			{
				Main.screenPosition = ClampScreenPosition(ultCamCurrentScreenPos + UltCameraRecoil);
			}
			else if (ultCameraReleaseTicks > 0)
			{
				if (lastUltCameraTick != Main.GameUpdateCount && !Main.gamePaused)
				{
					lastUltCameraTick = Main.GameUpdateCount;
					ultCameraReleaseTicks--;
					float releaseProg = 1f - (ultCameraReleaseTicks / (float)Math.Max(1, ultCameraReleaseDuration));
					float releaseEase = Ult3DProjection.EaseOutCubic(releaseProg);
					UltCameraZoom = MathHelper.Lerp(ultReleaseStartZoom, 1f, releaseEase);
					UltCameraVignetteIntensity = MathHelper.Lerp(ultReleaseStartVignette, 0f, releaseEase);
				}

				float progress = 1f - (ultCameraReleaseTicks / (float)Math.Max(1, ultCameraReleaseDuration));
				float eased = Ult3DProjection.EaseOutCubic(progress);
				Vector2 blended = Vector2.Lerp(ultReleaseStartScreenPos, Main.screenPosition, eased);
				Main.screenPosition = ClampScreenPosition(blended);

				if (ultCameraReleaseTicks <= 0)
				{
					UltCameraZoom = 1f;
					UltCameraVignetteIntensity = 0f;
				}
			}
		}


		public void ToggleLedgerUI()
		{
			if (NihilityLedgerUI.Instance == null)
				return;

			if (NihilityLedgerUI.Instance.IsOpen)
				NihilityLedgerUI.Instance.Close();
			else
				NihilityLedgerUI.Instance.Open();
		}


		private void ApplyLedgerInputBlock()
		{
			if (Main.dedServ || Player.whoAmI != Main.myPlayer || NihilityLedgerUI.Instance?.IsOpen != true)
				return;

			Main.playerInventory = false;
			Player.releaseInventory = false;
			Player.controlInv = false;
			Player.controlUseItem = false;
			Player.controlUseTile = false;
		}

		private void UpdateClientPresentation()
		{
			if (Main.dedServ)
				return;

			if (!Main.dedServ && Player.whoAmI == Main.myPlayer && !Main.gamePaused)
			{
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

			if (!IsInUltimate && (IsUltVisualActive || UltCameraLocked || ActiveUltProjIndex >= 0))
			{
				ResetUltVisualAndCameraState(immediateCamera: false);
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
				&& !PlayerCloneRenderer.TryGetActiveTint(drawInfo.drawPlayer, out _))
			{
				Content.Projectiles.SlashedDreamUltimate ult = FindActiveUltimate();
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

			if (VoidPhasingTimer <= 0 || drawInfo.headOnlyRender || PlayerCloneRenderer.TryGetActiveTint(drawInfo.drawPlayer, out _))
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

	public sealed class UltCameraSystem : ModSystem
	{
		public override void ModifyTransformMatrix(ref Terraria.Graphics.SpriteViewMatrix Transform)
		{
			if (Main.dedServ || Main.gameMenu)
				return;

			Player localPlayer = Main.LocalPlayer;
			if (localPlayer == null || !localPlayer.active)
				return;

			if (!localPlayer.TryGetModPlayer<NaughtPlayer>(out var np))
				return;

			float zoom = np.UltCameraZoom;
			if (Math.Abs(zoom - 1f) > 0.0005f)
			{
				Transform.Zoom *= zoom;
			}
		}

		public override void OnWorldUnload()
		{
			if (!Main.dedServ && Main.LocalPlayer != null && Main.LocalPlayer.TryGetModPlayer<NaughtPlayer>(out var np))
			{
				np.ResetUltVisualAndCameraState(immediateCamera: true);
			}
		}
	}
}
