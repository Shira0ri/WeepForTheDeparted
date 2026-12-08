using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common;
using WeepForTheDeparted.Common.GlobalNPCs;
using WeepForTheDeparted.Common.Players;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Common.Visuals;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtClone
	{
		public override bool PreDraw(ref Color lightColor)
		{
			if (Main.dedServ || !poseCaptured || Owner == null || !Owner.active)
				return false;

			if (syncCrossSlashTimer > 0)
			{
				DrawSyncCrossSlashShaderEffects();
			}

			var naughtPlayer = Owner.GetModPlayer<NaughtPlayer>();
			float fadeIn = ChrysosEasing.QuadOut(MathHelper.Clamp(Age / 12f, 0f, 1f));
			float fadeOut = SyncDissipating
				? 1f - ChrysosEasing.QuadIn(MathHelper.Clamp(syncDissipateTimer / (float)SyncDissipateDuration, 0f, 1f))
				: (naughtPlayer != null && naughtPlayer.IsInUltimate ? 1f : ChrysosEasing.QuadOut(MathHelper.Clamp(Projectile.timeLeft / 35f, 0f, 1f)));

			float visibility = fadeIn * fadeOut;
			if (visibility <= 0.01f)
				return false;

			if (naughtPlayer != null)
			{
				// Shadow Marionette: Draw distinct pure-crimson puppet strings with multi-clone tension escalation
				if (naughtPlayer.HasShadowMarionette && MarionetteTetherNPCs.Count > 0)
				{
					float stringVisibility = fadeIn * fadeOut;
					Vector2 cloneCenter = Projectile.Center - Main.screenPosition;
					for (int i = 0; i < MarionetteTetherNPCs.Count; i++)
					{
						int id = MarionetteTetherNPCs[i];
						if (id >= 0 && id < Main.maxNPCs && Main.npc[id].active)
						{
							NPC targetNpc = Main.npc[id];
							int tetherStack = targetNpc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData)
								? Math.Clamp(knotData.MarionetteTetherCount, 1, MaxMarionetteClones)
								: 1;
							DrawPuppetString(cloneCenter, targetNpc.Center - Main.screenPosition, Vector2.Distance(Projectile.Center, targetNpc.Center), tetherStack, stringVisibility, i);
						}
					}
				}

				// Shadow Crucible: Draw upgraded 18-block furnace aura ring
				if (naughtPlayer.HasShadowCrucible)
				{
					Vector2 cloneCenter = Projectile.Center - Main.screenPosition;
					DrawCrucibleAuraRing(Main.spriteBatch, cloneCenter, fadeIn * fadeOut, CrucibleActiveOverlapMax, CrucibleHasBurningTarget);
				}
			}

			Vector2 drawPos = Projectile.position + snapshotDrawOffset;
			Vector2 cloneWorldCenter = drawPos + Owner.Size * 0.5f;
			float pulseT = collectionPulseTimer > 0
				? MathHelper.Clamp(collectionPulseTimer / (float)WeepOctoboltTuning.CloneCollectionPulseTicks, 0f, 1f)
				: 0f;

			NihilityAfterimageRenderer.SyncAppearance(Owner);

			OctoboltClonePosePreset pose = WeepOctoboltTuning.GetClonePose(PoseVariant, snapshotDirection, snapshotGravDir);
			Rectangle bodyFrame = new(0, pose.BodyFrameIndex * Math.Max(1, snapshotBodyFrame.Height), Math.Max(40, snapshotBodyFrame.Width), Math.Max(56, snapshotBodyFrame.Height));
			Rectangle legFrame = new(0, pose.LegFrameIndex * Math.Max(1, snapshotLegFrame.Height), Math.Max(40, snapshotLegFrame.Width), Math.Max(56, snapshotLegFrame.Height));
			var frontArm = new Player.CompositeArmData(true, pose.FrontArmStretch, pose.FrontArmRot);
			var backArm = new Player.CompositeArmData(true, pose.BackArmStretch, pose.BackArmRot);

			float bodyAlpha = Math.Min(0.95f, visibility * (WeepOctoboltTuning.CloneBodyAlpha + 0.28f * pulseT));
			float rimAlpha = Math.Min(1f, visibility * (WeepOctoboltTuning.CloneRimAlpha + 0.35f * pulseT));
			float rimOffset = WeepOctoboltTuning.CloneRimOffsetPx + 1.4f * pulseT;
			Color rimColor = Color.Lerp(WeepOctoboltTuning.CloneRimColor, Color.White, pulseT * 0.65f);

			NihilityAfterimageRenderer.RenderOctoboltClone(
				Owner, cloneWorldCenter, snapshotDirection, snapshotGravDir,
				bodyFrame, legFrame, frontArm, backArm,
				pose.LeanShear, pose.BodyTilt, pose.ScaleX, pose.ScaleY,
				WeepOctoboltTuning.CloneBodyInk, rimColor,
				bodyAlpha, rimAlpha, rimOffset);

			DrawOctoboltCrescentRibbons(cloneWorldCenter, in pose, visibility, pulseT);

			// Draw sheathed scabbard tinted to electric lavender-indigo matching silhouette
			DrawSheathAtHip(visibility * 0.55f);

			return false;
		}

		private void DrawOctoboltCrescentRibbons(Vector2 cloneCenter, in OctoboltClonePosePreset pose, float visibility, float pulseT)
		{
			var scope = OctoboltVfxRenderer.PassScope.Begin();
			if (!scope.IsValid)
				return;

			try
			{
				float seed = (Projectile.identity % 19) * 0.17f;
				float sway = MathF.Sin(Age * 0.08f + seed * 6.28f) * 0.16f;
				float angle = pose.CrescentAngleOffset + sway;
				float radius = pose.CrescentRadius * (1f + 0.18f * pulseT);
				float flash = 0.25f + 0.85f * pulseT;
				float opacity = visibility * (0.76f + 0.24f * pulseT);

				scope.DrawCrescentArc(cloneCenter, radius, angle, 2.35f, WeepOctoboltTuning.CloneHoverCrescentWidth,
					snapshotDirection, progress: 0.18f, flash: flash, opacity: opacity, seed: seed);
				scope.DrawCrescentArc(cloneCenter, radius * 0.82f, angle + MathHelper.Pi * 0.88f, 1.75f, WeepOctoboltTuning.CloneHoverCrescentWidth * 0.78f,
					-snapshotDirection, progress: 0.26f, flash: flash * 0.8f, opacity: opacity * 0.72f, seed: seed + 0.43f);
			}
			finally
			{
				scope.End();
			}
		}

		private static void DrawPuppetString(Vector2 startScreen, Vector2 endScreen, float worldDist, int tetherStack, float visibility, int stringIndex)
		{
			if (visibility <= 0.01f || worldDist < 2f)
				return;

			float stackProgress = MathHelper.Clamp((tetherStack - 1f) / 3f, 0f, 1f);
			float tension = MathHelper.Clamp((worldDist - MarionetteSlackRadius) / (MarionetteTetherRange - MarionetteSlackRadius), 0f, 1f);

			Color glowColor = Color.Lerp(new Color(180, 12, 42), new Color(245, 28, 65), stackProgress) * (visibility * (0.34f + 0.36f * stackProgress + 0.15f * tension));
			Color coreColor = Color.Lerp(new Color(238, 26, 56), new Color(255, 175, 195), stackProgress * 0.65f + tension * 0.35f) * (visibility * (0.68f + 0.27f * stackProgress));

			float coreWidth = 1.15f + 0.35f * (tetherStack - 1);
			float glowWidth = 3.5f + 1.4f * (tetherStack - 1) + 1.2f * tension;

			Vector2 diff = endScreen - startScreen;
			Vector2 dir = diff / worldDist;
			Vector2 perp = new Vector2(-dir.Y, dir.X);

			// Puppet-string catenary droop when slack; pulls taut and vibrates when stretched past 175px
			float sag = 10f * (1f - tension);
			float pulse = tension > 0.05f
				? MathF.Sin(Main.GlobalTimeWrappedHourly * 34f + stringIndex * 2.1f) * (1.5f * tension * (0.5f + 0.5f * stackProgress))
				: 0f;

			const int segments = 8;
			Vector2 prev = startScreen;
			for (int s = 1; s <= segments; s++)
			{
				float u = s / (float)segments;
				float arc = MathF.Sin(u * MathHelper.Pi);
				Vector2 pt = Vector2.Lerp(startScreen, endScreen, u);
				pt.Y += sag * arc;
				pt += perp * (pulse * MathF.Sin(u * MathHelper.TwoPi));

				NihilityLedgerTheme.DrawGlowLine(Main.spriteBatch, prev, pt, coreColor, glowColor, coreWidth, glowWidth);
				prev = pt;
			}
		}

		private static void DrawCrucibleAuraRing(SpriteBatch sb, Vector2 center, float visibility, int overlapMax, bool hasBurningTarget)
		{
			if (visibility <= 0.01f)
				return;

			int clampedOverlap = Math.Clamp(overlapMax, 0, MaxCrucibleClones);
			float heatRatio = MathHelper.Clamp(clampedOverlap / (float)MaxCrucibleClones, 0f, 1f);
			float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (hasBurningTarget ? 6.5f : 3.2f));

			Color coolViolet = NihilityLedgerTheme.NihilityViolet;
			Color moltenMagenta = new Color(225, 45, 175);
			Color searingScarlet = NihilityLedgerTheme.AcheronScarlet;

			Color baseCol = heatRatio <= 0.4f
				? Color.Lerp(coolViolet, moltenMagenta, heatRatio / 0.4f)
				: Color.Lerp(moltenMagenta, searingScarlet, (heatRatio - 0.4f) / 0.6f);

			if (hasBurningTarget)
			{
				baseCol = Color.Lerp(baseCol, searingScarlet, 0.25f + 0.15f * pulse);
			}

			float glowAlpha = visibility * (0.14f + 0.14f * heatRatio + (hasBurningTarget ? 0.06f * pulse : 0f));
			float coreAlpha = visibility * (0.42f + 0.32f * heatRatio + (hasBurningTarget ? 0.12f * pulse : 0f));
			float coreWidth = 1.6f + 0.85f * heatRatio;
			float glowWidth = 5.0f + 2.8f * heatRatio;

			NihilityLedgerTheme.DrawCircle(sb, center, CrucibleRadius, baseCol * glowAlpha, glowWidth, 64);
			NihilityLedgerTheme.DrawCircle(sb, center, CrucibleRadius, Color.Lerp(baseCol, Color.White, 0.22f) * coreAlpha, coreWidth, 64);

			if (clampedOverlap > 0)
			{
				float innerRadius = CrucibleRadius - 10f + 3.5f * pulse;
				NihilityLedgerTheme.DrawCircle(sb, center, innerRadius, baseCol * (visibility * (0.18f + 0.18f * heatRatio)), 1.25f, 56);
			}

			// Rotating perimeter furnace rune ticks indicating zone charge / overlap tier
			int tickCount = 4 + clampedOverlap * 2;
			float rotSpeed = 0.45f + 0.35f * heatRatio;
			float baseRot = Main.GlobalTimeWrappedHourly * rotSpeed;
			Color tickGlow = baseCol * (visibility * (0.28f + 0.32f * heatRatio));
			Color tickCore = Color.Lerp(baseCol, NihilityLedgerTheme.HotWhite, 0.45f) * (visibility * (0.55f + 0.35f * heatRatio));
			for (int i = 0; i < tickCount; i++)
			{
				float ang = baseRot + MathHelper.TwoPi * i / tickCount;
				Vector2 dir = ang.ToRotationVector2();
				Vector2 p0 = center + dir * (CrucibleRadius - 7f);
				Vector2 p1 = center + dir * (CrucibleRadius + 7f);
				NihilityLedgerTheme.DrawGlowLine(sb, p0, p1, tickCore, tickGlow, 1.5f, 4.0f);
			}
		}

		private void DrawSheathAtHip(float opacity)
		{
			Texture2D sheathTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtSheath", AssetRequestMode.ImmediateLoad).Value;
			if (sheathTex == null)
				return;

			// In NaughtSheath.png (180x180):
			// Tsuba / guard center is at (45f, 138f)
			// Scabbard tip is at (172f, 18f)
			// Pommel is at (7f, 164f)
			Vector2 origin = new Vector2(45f, 138f);

			// Position anchored at the clone's hip/beltline
			Vector2 drawPos = Projectile.position + snapshotDrawOffset;
			Vector2 hipPos = drawPos + new Vector2(snapshotDirection > 0 ? 12f : 20f, 26f) - Main.screenPosition;

			// When facing right: 191.5 degrees rotates the scabbard to point down-backwards (+150 deg)
			// and the hilt forward towards the hand (-30 deg).
			// When facing left: flip horizontally and negate rotation for exact symmetry.
			float rotation = MathHelper.ToRadians(191.5f);
			SpriteEffects effects = SpriteEffects.None;

			if (snapshotDirection < 0)
			{
				effects = SpriteEffects.FlipHorizontally;
				origin.X = sheathTex.Width - origin.X;
				rotation = -rotation;
			}

			Color sheathGhostColor = new Color(150, 105, 240, (byte)(255 * opacity)) * 0.85f;
			Main.EntitySpriteDraw(sheathTex, hipPos, null, sheathGhostColor, rotation, origin, 0.38f, effects, 0);
		}

		private void DrawSyncCrossSlashShaderEffects()
		{
			Effect fx = ShaderLoader.SyncCrossSlashShader;
			Texture2D brush = ChrysosShaderLoader.SlashBrush01?.Value;
			Texture2D noise = ChrysosShaderLoader.RiftNoise?.Value;
			if (fx == null || brush == null || noise == null)
				return;

			float progress = 1f - MathHelper.Clamp(syncCrossSlashTimer / (float)SyncCrossSlashDuration, 0f, 1f);
			SpriteBatch sb = Main.spriteBatch;
			GraphicsDevice device = Main.graphics.GraphicsDevice;
			var state = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
			sb.End();

			BlendState origBlend = device.BlendState;
			RasterizerState origRaster = device.RasterizerState;
			device.BlendState = BlendState.AlphaBlend;
			device.RasterizerState = RasterizerState.CullNone;

			Matrix projection = Matrix.CreateOrthographicOffCenter(0, Main.screenWidth, Main.screenHeight, 0, 0, 1);
			Matrix view = Matrix.CreateTranslation(new Vector3(-Main.screenPosition.X, -Main.screenPosition.Y, 0)) * Main.GameViewMatrix.TransformationMatrix;

			fx.Parameters["transformMatrix"]?.SetValue(view * projection);
			fx.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			fx.Parameters["uBrushTex"]?.SetValue(brush);
			fx.Parameters["uNoiseTex"]?.SetValue(noise);
			fx.Parameters["uSeed"]?.SetValue(syncShaderSeed);
			fx.Parameters["uColHot"]?.SetValue(new Vector3(1.0f, 0.94f, 0.98f));
			fx.Parameters["uColBright"]?.SetValue(new Vector3(0.96f, 0.14f, 0.34f));
			fx.Parameters["uColDeep"]?.SetValue(new Vector3(0.54f, 0.05f, 0.68f));
			fx.Parameters["uColDark"]?.SetValue(new Vector3(0.10f, 0.01f, 0.14f));
			fx.Parameters["uProgress"]?.SetValue(progress);
			fx.Parameters["uFlash"]?.SetValue(MathF.Max(0f, 1f - progress * 3.5f));

			Vector2 span = syncCrossSlashEnd - syncCrossSlashStart;
			float len = span.Length();
			if (len > 4f)
			{
				Vector2 dir = span / len;
				Vector2 perp = new Vector2(-dir.Y, dir.X);

				// 1. Afterimage Trail (uMode = 1)
				fx.Parameters["uMode"]?.SetValue(1f);
				fx.Parameters["uOpacity"]?.SetValue(0.75f);
				DrawQuadStrip(device, fx, syncCrossSlashStart, syncCrossSlashEnd, perp * 26f);

				// 2. Convergent Cross-Slash Beam (uMode = 0)
				fx.Parameters["uMode"]?.SetValue(0f);
				fx.Parameters["uOpacity"]?.SetValue(1.0f);
				DrawQuadStrip(device, fx, syncCrossSlashStart - dir * 30f, syncCrossSlashEnd + dir * 30f, perp * 34f);
			}

			// 3. Crimson Rupture Flash at target center (uMode = 2)
			if (syncEmitRuptureFlash)
			{
				float r = 175f;
				fx.Parameters["uMode"]?.SetValue(2f);
				fx.Parameters["uOpacity"]?.SetValue(0.95f);
				Vector2 c = syncCrossSlashTargetCenter;
				VertexPositionColorTexture[] flashVerts = new VertexPositionColorTexture[4]
				{
					new VertexPositionColorTexture(new Vector3(c.X - r, c.Y - r, 0f), Color.White, new Vector2(0f, 0f)),
					new VertexPositionColorTexture(new Vector3(c.X + r, c.Y - r, 0f), Color.White, new Vector2(1f, 0f)),
					new VertexPositionColorTexture(new Vector3(c.X - r, c.Y + r, 0f), Color.White, new Vector2(0f, 1f)),
					new VertexPositionColorTexture(new Vector3(c.X + r, c.Y + r, 0f), Color.White, new Vector2(1f, 1f))
				};
				foreach (EffectPass pass in fx.CurrentTechnique.Passes)
				{
					pass.Apply();
					device.DrawUserPrimitives(PrimitiveType.TriangleStrip, flashVerts, 0, 2);
				}
			}

			device.BlendState = origBlend;
			device.RasterizerState = origRaster;
			state.Restore(sb);
		}

		private static void DrawQuadStrip(GraphicsDevice device, Effect fx, Vector2 start, Vector2 end, Vector2 halfNormal)
		{
			VertexPositionColorTexture[] verts = new VertexPositionColorTexture[4]
			{
				new VertexPositionColorTexture(new Vector3(start - halfNormal, 0f), Color.White, new Vector2(0f, 0f)),
				new VertexPositionColorTexture(new Vector3(end - halfNormal, 0f), Color.White, new Vector2(1f, 0f)),
				new VertexPositionColorTexture(new Vector3(start + halfNormal, 0f), Color.White, new Vector2(0f, 1f)),
				new VertexPositionColorTexture(new Vector3(end + halfNormal, 0f), Color.White, new Vector2(1f, 1f))
			};
			foreach (EffectPass pass in fx.CurrentTechnique.Passes)
			{
				pass.Apply();
				device.DrawUserPrimitives(PrimitiveType.TriangleStrip, verts, 0, 2);
			}
		}
	}
}
