using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.UI.NihilityLedger;
using WeepForTheDeparted.Content.Projectiles;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		private static void DrawMarionetteBindIndicator(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, int tetherCount)
		{
			int stacks = Math.Clamp(tetherCount, 1, NaughtClone.MaxMarionetteClones);
			float stackProgress = (stacks - 1f) / 3f;
			Vector2 center = npc.Center - screenPos;
			float radius = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 0.42f, 16f, 34f);

			Color ringColor = Color.Lerp(new Color(220, 24, 54), new Color(255, 130, 160), stackProgress) * (0.45f + 0.35f * stackProgress);
			NihilityLedgerTheme.DrawCircle(spriteBatch, center, radius, ringColor, 1.3f + 0.4f * stackProgress, 20);

			float baseRot = Main.GlobalTimeWrappedHourly * (1.2f + 0.6f * stackProgress);
			Color pipGlow = new Color(238, 26, 56) * (0.55f + 0.35f * stackProgress);
			Color pipCore = new Color(255, 205, 220) * (0.75f + 0.25f * stackProgress);

			for (int i = 0; i < stacks; i++)
			{
				float ang = baseRot + MathHelper.TwoPi * i / stacks;
				Vector2 nodePos = center + ang.ToRotationVector2() * radius;
				NihilityLedgerTheme.DrawFilledCircle(spriteBatch, nodePos, 3.6f + stackProgress * 1.4f, pipGlow, 8);
				NihilityLedgerTheme.DrawFilledCircle(spriteBatch, nodePos, 1.8f, pipCore, 6);
			}
		}

		private static void DrawCrucibleBrandIndicator(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, CrimsonKnotGlobalNPC knotData)
		{
			int overlap = Math.Clamp(knotData.CrucibleOverlapCount, 0, NaughtClone.MaxCrucibleClones);
			float chargeRatio = MathHelper.Clamp(knotData.CrucibleDisplayedChargeRatio, 0f, 1f);
			bool isHeating = overlap > 0;
			float pulse = 0.5f + 0.5f * MathF.Sin(Main.GlobalTimeWrappedHourly * (isHeating ? 7.5f : 3.2f));

			Vector2 center = npc.Center - screenPos;
			float radius = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 0.48f, 20f, 44f);

			Color coolViolet = NihilityLedgerTheme.NihilityViolet;
			Color hotCrimson = NihilityLedgerTheme.AcheronScarlet;
			Color ringColor = Color.Lerp(coolViolet, hotCrimson, Math.Max(chargeRatio, isHeating ? 0.25f + 0.2f * overlap : 0f));
			float visibility = isHeating ? (0.62f + 0.24f * pulse) : (0.40f + 0.14f * pulse);

			NihilityLedgerTheme.DrawCircle(spriteBatch, center, radius, ringColor * (visibility * 0.45f), 3.6f, 28);
			NihilityLedgerTheme.DrawCircle(spriteBatch, center, radius, ringColor * visibility, 1.4f, 28);

			if (chargeRatio > 0.02f)
			{
				int totalSegs = 24;
				int filledSegs = Math.Max(1, (int)MathF.Ceiling(totalSegs * chargeRatio));
				float startAngle = -MathHelper.PiOver2;
				float step = MathHelper.TwoPi / totalSegs;
				Color chargeCore = Color.Lerp(new Color(225, 110, 255), NihilityLedgerTheme.HotWhite, chargeRatio * 0.65f) * (0.72f + 0.25f * pulse);
				Color chargeGlow = hotCrimson * (0.35f + 0.35f * chargeRatio);

				Vector2 prev = center + startAngle.ToRotationVector2() * (radius + 4f);
				for (int s = 1; s <= filledSegs; s++)
				{
					float a = startAngle + s * step;
					Vector2 curr = center + a.ToRotationVector2() * (radius + 4f);
					NihilityLedgerTheme.DrawGlowLine(spriteBatch, prev, curr, chargeCore, chargeGlow, 1.8f, 4.2f);
					prev = curr;
				}
			}

			float rot = Main.GlobalTimeWrappedHourly * (isHeating ? 2.1f : 0.7f);
			if (overlap > 0)
			{
				Color pipGlow = hotCrimson * 0.78f;
				Color pipCore = NihilityLedgerTheme.HotWhite * 0.92f;
				for (int i = 0; i < overlap; i++)
				{
					float ang = rot + MathHelper.TwoPi * i / overlap;
					Vector2 pipPos = center + ang.ToRotationVector2() * (radius + 4f);
					NihilityLedgerTheme.DrawFilledCircle(spriteBatch, pipPos, 4.0f, pipGlow, 8);
					NihilityLedgerTheme.DrawFilledCircle(spriteBatch, pipPos, 2.0f, pipCore, 6);
				}
			}
			else
			{
				for (int i = 0; i < 4; i++)
				{
					float ang = rot + MathHelper.PiOver2 * i;
					Vector2 dir = ang.ToRotationVector2();
					NihilityLedgerTheme.DrawLine(spriteBatch, center + dir * (radius - 3f), center + dir * (radius + 3f), ringColor * visibility, 1.6f);
				}
			}
		}

		private static void DrawWitheredRiverIndicator(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, CrimsonKnotGlobalNPC knotData)
		{
			float fade = MathHelper.Clamp(knotData.WitheredRiverVisualFade, 0f, 1f);
			if (fade <= 0.02f)
				return;

			float flash = MathHelper.Clamp(knotData.WitheredRiverApplyFlash, 0f, 1f);
			float seed = (npc.whoAmI * 0.618f) % 1f;
			Vector2 center = npc.Center - screenPos;
			float radius = MathHelper.Clamp(Math.Max(npc.width, npc.height) * 0.56f, 24f, 62f);

			Effect witherShader = ShaderLoader.WitheredRiverShader;
			Texture2D pixel = TextureAssets.MagicPixel.Value;
			if (witherShader != null && pixel != null)
			{
				EffectTechnique sealTech = witherShader.Techniques["TechWitherSeal"];
				if (sealTech != null)
				{
					var sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(spriteBatch);
					spriteBatch.End();

					witherShader.CurrentTechnique = sealTech;
					witherShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
					witherShader.Parameters["uFade"]?.SetValue(fade);
					witherShader.Parameters["uFlash"]?.SetValue(flash);
					witherShader.Parameters["uSeed"]?.SetValue(seed);

					spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, witherShader, sbState.TransformMatrix);
					float quadSize = radius * 2.55f;
					Vector2 pixelScale = new Vector2(quadSize / pixel.Width, quadSize / pixel.Height);
					spriteBatch.Draw(pixel, center, null, Color.White, 0f, pixel.Size() * 0.5f, pixelScale, SpriteEffects.None, 0f);
					spriteBatch.End();
					sbState.Restore(spriteBatch);
					return;
				}
			}

			float rot = Main.GlobalTimeWrappedHourly * 0.85f + seed * MathHelper.TwoPi;
			Color red = new Color(215, 32, 60) * (0.68f * fade);
			Color ash = new Color(210, 192, 198) * (0.55f * fade);
			for (int arc = 0; arc < 3; arc++)
			{
				float start = rot + MathHelper.TwoPi * arc / 3f;
				const int segs = 6;
				float arcSpan = 1.05f;
				Vector2 prev = center + start.ToRotationVector2() * radius;
				for (int s = 1; s <= segs; s++)
				{
					float ang = start + arcSpan * (s / (float)segs);
					Vector2 curr = center + ang.ToRotationVector2() * radius;
					NihilityLedgerTheme.DrawGlowLine(spriteBatch, prev, curr, ash, red, 1.4f, 3.6f);
					prev = curr;
				}
			}
		}
	}
}
