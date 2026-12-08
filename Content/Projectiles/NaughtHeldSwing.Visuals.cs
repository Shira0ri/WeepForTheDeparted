using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Players;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		private void SpawnSlashVisual()
		{
			if (!WeepNet.Authority)
				return;

			Vector2 aim = Owner.GetModPlayer<NaughtPlayer>().AimWorld - Owner.MountedCenter;
			float aimAngle = Main.netMode == NetmodeID.SinglePlayer ? aim.ToRotation() : beatAimAngle;
			// Spawns arc at ~85% point of the blade, acting as a trailing crescent rather than an extension past the tip
			float radius = BladeReach * Projectile.scale * 0.85f;
			int duration = (int)(SlashTime / speedMult) + 6;

			Vector3 hot = IsFinisher ? new Vector3(1.0f, 0.95f, 1.0f) : new Vector3(1.0f, 0.90f, 1.0f);
			Vector3 bright = IsFinisher ? new Vector3(0.95f, 0.15f, 0.90f) : new Vector3(0.78f, 0.16f, 1.0f);
			Vector3 deep = new Vector3(0.42f, 0.02f, 0.65f);
			Vector3 dark = new Vector3(0.08f, 0.01f, 0.14f);

			var slash = NaughtSlashVisual.SpawnSlashArc(
				Projectile.GetSource_FromThis(),
				Owner.MountedCenter,
				aimAngle,
				radius,
				SwingArc,
				swingDirection * lockedDirection,
				duration,
				hot, bright, deep, dark,
				Projectile.damage,
				Projectile.knockBack,
				Projectile.whoAmI,
				Owner.whoAmI
			);

			if (slash != null)
			{
				slash.Projectile.CritChance = Projectile.CritChance;
			}
		}

		private void PlayMelodicSlashSound()
		{
			if (Main.dedServ)
				return;
			// Melodic cadence progression matching Onikiri's musical tuning:
			// Beat 0: 0.18f (Lower crisp draw note)
			// Beat 1: 0.38f (Rising melodious step)
			// Beat 2: 0.56f (Higher rising note)
			// Beat 3: 0.80f (Crescendo high melodic chime note + deep resonant slice, NO explosion)
			(float swingPitch, float volume) = ComboStep switch
			{
				0 => (0.18f, 0.70f),
				1 => (0.38f, 0.68f),
				2 => (0.56f, 0.72f),
				_ => (0.80f, 0.85f)
			};

			// Play the crisp Katana swing slice
			SoundEngine.PlaySound(WeepSound.KatanaSwing with { Pitch = swingPitch, Volume = volume }, Owner.MountedCenter);

			// On the 4th beat (Finisher), accompany with deep resonant blade hum (NO explosion)
			if (IsFinisher)
			{
				SoundEngine.PlaySound(SoundID.Item71 with { Volume = 0.88f, Pitch = -0.50f }, Owner.MountedCenter);
			}
		}

		private void UpdatePlayerPose()
		{
			Owner.heldProj = Projectile.whoAmI;
			Owner.direction = lockedDirection;
			Owner.itemTime = Owner.itemAnimation = 2;
			Owner.itemRotation = currentRotation;

			hasArmPose = true;

			Projectile.Center = Owner.MountedCenter + currentRotation.ToRotationVector2() * (BladeReach * 0.45f * Projectile.scale);
			Projectile.timeLeft = 10;
		}

		private void GetBladeDrawOrientation(out SpriteEffects effect, out float rotOffset)
		{
			// With NaughtBlade oriented upright with sharp convex edge facing right (+clockwise):
			// Clockwise swings (swingDirection > 0) have the clockwise edge leading the cut naturally.
			// Counter-clockwise swings (swingDirection < 0) flip vertically so the sharp edge leads into the cut.
			bool flipVertically = swingDirection < 0;
			effect = flipVertically ? SpriteEffects.FlipVertically : SpriteEffects.None;
			rotOffset = flipVertically ? -MathHelper.PiOver4 : MathHelper.PiOver4;
		}

		public override bool PreDraw(ref Color lightColor)
		{
			// Load the drawn blade sprite (NaughtBlade.png)
			Texture2D tex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtBlade", AssetRequestMode.ImmediateLoad).Value;
			if (tex == null)
				return false;

			Vector2 origin = tex.Size() * 0.5f;
			Vector2 hand = Owner.MountedCenter;
			float dist = BladeReach * 0.46f * Projectile.scale;
			GetBladeDrawOrientation(out SpriteEffects effect, out float rotOffset);

			// Motion smear / trailing blade ghosts during active slice frames
			if (sweepDamageActive)
			{
				float angleDelta = Math.Abs(currentRotation - lastRotation);
				float strength = MathHelper.Clamp(angleDelta / 0.4f, 0f, 1f);
				int smearCount = 3;

				for (int i = 1; i <= smearCount; i++)
				{
					float amount = i / (float)(smearCount + 1);
					float rot = MathHelper.Lerp(currentRotation, lastRotation, amount);
					Vector2 pos = hand + rot.ToRotationVector2() * dist - Main.screenPosition;
					Color smearColor = new Color(175, 45, 240, 0) * (0.35f * strength * (1f - amount));
					Main.EntitySpriteDraw(tex, pos, null, smearColor, rot + rotOffset, origin, Projectile.scale * 0.70f, effect, 0);
				}
			}

			// Main blade sprite
			Vector2 drawPos = hand + currentRotation.ToRotationVector2() * dist - Main.screenPosition;
			Color drawLight = Lighting.GetColor((int)(hand.X / 16f), (int)(hand.Y / 16f));
			Main.EntitySpriteDraw(tex, drawPos, null, drawLight, currentRotation + rotOffset, origin, Projectile.scale * 0.70f, effect, 0);

			// Finisher violet-magenta glow aura
			if (IsFinisher && sweepDamageActive)
			{
				Color glow = new Color(210, 60, 255, 0) * 0.45f;
				Main.EntitySpriteDraw(tex, drawPos, null, glow, currentRotation + rotOffset, origin, Projectile.scale * 0.73f, effect, 0);
			}

			return false;
		}
	}
}
