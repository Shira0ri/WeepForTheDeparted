using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Buffs;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Common.GlobalNPCs
{
	public partial class CrimsonKnotGlobalNPC : GlobalNPC
	{
		public static bool TryGetWitheredRiverVisualState(NPC npc, out float fade, out float flash, out float seed)
		{
			fade = 0f;
			flash = 0f;
			seed = 0f;
			if (npc == null || !npc.active)
				return false;

			if (npc.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var selfData) && selfData.WitheredRiverVisualFade > 0.02f)
			{
				fade = selfData.WitheredRiverVisualFade;
				flash = selfData.WitheredRiverApplyFlash;
				seed = (npc.whoAmI * 0.618f) % 1f;
				return true;
			}

			NPC anchor = ResolveKnotAnchor(npc);
			if (anchor != null && anchor.active && anchor.whoAmI != npc.whoAmI
				&& anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var anchorData) && anchorData.WitheredRiverVisualFade > 0.02f)
			{
				fade = anchorData.WitheredRiverVisualFade;
				flash = anchorData.WitheredRiverApplyFlash;
				seed = (anchor.whoAmI * 0.618f) % 1f;
				return true;
			}

			return false;
		}

		public override bool PreDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			RestoreLeakedWitherBatch(spriteBatch);

			if (npc == null || !npc.active || npc.IsABestiaryIconDummy)
				return true;

			if (!TryGetWitheredRiverVisualState(npc, out float witherFade, out float witherFlash, out float witherSeed))
				return true;

			Effect shader = ShaderLoader.WitheredRiverShader;
			if (shader == null || npc.type <= NPCID.None || npc.type >= TextureAssets.Npc.Length)
				return true;

			Texture2D tex = TextureAssets.Npc[npc.type].Value;
			if (tex == null || tex.Width <= 0 || tex.Height <= 0)
				return true;

			Rectangle frame = npc.frame;
			if (frame.Width <= 0 || frame.Height <= 0)
				frame = tex.Bounds;

			shader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
			shader.Parameters["uTexelSize"]?.SetValue(new Vector2(1f / tex.Width, 1f / tex.Height));
			shader.Parameters["uUvRect"]?.SetValue(new Vector4(
				(frame.X + 0.5f) / tex.Width,
				(frame.Y + 0.5f) / tex.Height,
				(frame.X + frame.Width - 0.5f) / tex.Width,
				(frame.Y + frame.Height - 0.5f) / tex.Height));
			shader.Parameters["uFade"]?.SetValue(witherFade);
			shader.Parameters["uFlash"]?.SetValue(witherFlash);
			shader.Parameters["uSeed"]?.SetValue(witherSeed);

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend,
				Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer,
				null, Main.GameViewMatrix.TransformationMatrix);

			EffectTechnique bodyTech = shader.Techniques["TechWitherBody"];
			if (bodyTech != null)
			{
				shader.CurrentTechnique = bodyTech;
			}
			shader.CurrentTechnique.Passes[0].Apply();

			witherShaderActive = true;
			witherShaderNpcIndex = npc.whoAmI;
			return true;
		}

		public override void PostDraw(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos, Color drawColor)
		{
			if (witherShaderActive && (npc == null || witherShaderNpcIndex == npc.whoAmI))
			{
				EndWitherShaderBatch(spriteBatch);
			}
		}

		private static void RestoreLeakedWitherBatch(SpriteBatch spriteBatch)
		{
			if (witherShaderActive)
			{
				EndWitherShaderBatch(spriteBatch);
			}
		}

		private static void EndWitherShaderBatch(SpriteBatch spriteBatch)
		{
			if (!witherShaderActive)
				return;

			witherShaderActive = false;
			witherShaderNpcIndex = -1;

			spriteBatch.End();
			spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend,
				Main.DefaultSamplerState, DepthStencilState.None, Main.Rasterizer,
				null, Main.GameViewMatrix.TransformationMatrix);
		}

		private static NPC FindBestVisibleSegment(NPC anchor, Vector2 screenPos)
		{
			Rectangle screenRect = new Rectangle((int)screenPos.X, (int)screenPos.Y, Main.screenWidth, Main.screenHeight);
			Vector2 screenCenter = screenPos + new Vector2(Main.screenWidth * 0.5f, Main.screenHeight * 0.5f);
			NPC best = null;
			float bestDistSq = float.MaxValue;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC n = Main.npc[i];
				if (n.active && (n.whoAmI == anchor.whoAmI || n.realLife == anchor.whoAmI))
				{
					if (n.Hitbox.Intersects(screenRect))
					{
						float dSq = Vector2.DistanceSquared(n.Center, screenCenter);
						if (dSq < bestDistSq)
						{
							bestDistSq = dSq;
							best = n;
						}
					}
				}
			}

			return best ?? anchor;
		}

		private static NPC FindBestDamageableSegment(NPC anchor, Vector2 screenPos)
		{
			NPC visible = FindBestVisibleSegment(anchor, screenPos);
			if (visible != null && visible.active && (!visible.dontTakeDamage || visible.type == NPCID.TargetDummy))
				return visible;

			if (anchor != null && anchor.active && (!anchor.dontTakeDamage || anchor.type == NPCID.TargetDummy))
				return anchor;

			for (int i = 0; i < Main.maxNPCs; i++)
			{
				NPC seg = Main.npc[i];
				if (seg.active && seg.realLife == anchor.whoAmI && (!seg.dontTakeDamage || seg.type == NPCID.TargetDummy))
					return seg;
			}

			return null;
		}

		public static void DrawAllKnots(SpriteBatch spriteBatch, Vector2 screenPos)
		{
			if (Main.gameMenu || Main.dedServ)
				return;

			var outerBatch = ChrysosRenderState.SpriteBatchSnapshot.Capture(spriteBatch);
			bool startedBatch = !outerBatch.BeginCalled;
			if (startedBatch)
			{
				witherShaderActive = false;
				witherShaderNpcIndex = -1;
				spriteBatch.Begin(
					SpriteSortMode.Deferred,
					BlendState.AlphaBlend,
					Main.DefaultSamplerState,
					DepthStencilState.None,
					Main.Rasterizer,
					null,
					Main.GameViewMatrix.TransformationMatrix);
			}
			else
			{
				RestoreLeakedWitherBatch(spriteBatch);
			}

			try
			{
				Rectangle screenRect = new Rectangle((int)screenPos.X - 100, (int)screenPos.Y - 100, Main.screenWidth + 200, Main.screenHeight + 200);
				int crucibleDebuffType = ModContent.BuffType<ShadowCrucibleDebuff>();

				for (int i = 0; i < Main.maxNPCs; i++)
				{
					NPC npc = Main.npc[i];
					if (!npc.active)
						continue;

					NPC anchor = ResolveKnotAnchor(npc);
					if (anchor == null || anchor.whoAmI != npc.whoAmI)
						continue;

					if (!anchor.TryGetGlobalNPC<CrimsonKnotGlobalNPC>(out var knotData))
						continue;

					bool hasMarionetteVisual = knotData.MarionetteTetherCount > 0;
					bool hasCrucibleVisual = knotData.CrucibleOverlapCount > 0 || anchor.HasBuff(crucibleDebuffType);
					bool hasWitheredRiverVisual = knotData.WitheredRiverVisualFade > 0.02f || HasWitheredRiverDebuff(anchor);
					bool hasKnotVisual = knotData.CrimsonKnotStacks > 0;

					if (!hasMarionetteVisual && !hasCrucibleVisual && !hasWitheredRiverVisual && !hasKnotVisual)
						continue;

					NPC drawTarget = anchor;
					if (anchor.realLife >= 0 || anchor.aiStyle == NPCAIStyleID.Worm)
					{
						if (!anchor.Hitbox.Intersects(screenRect))
						{
							NPC bestSegment = FindBestVisibleSegment(anchor, screenPos);
							if (bestSegment != null)
								drawTarget = bestSegment;
						}
					}

					bool isBoss = drawTarget.boss || NPCID.Sets.ShouldBeCountedAsBoss[drawTarget.type] || drawTarget.realLife >= 0;
					if (isBoss || drawTarget.Hitbox.Intersects(screenRect))
					{
						if (hasWitheredRiverVisual)
							DrawWitheredRiverIndicator(drawTarget, spriteBatch, screenPos, knotData);

						if (hasMarionetteVisual)
							DrawMarionetteBindIndicator(drawTarget, spriteBatch, screenPos, knotData.MarionetteTetherCount);

						if (hasCrucibleVisual)
							DrawCrucibleBrandIndicator(drawTarget, spriteBatch, screenPos, knotData);

						if (hasKnotVisual)
							DrawKnotDirect(drawTarget, spriteBatch, screenPos);
					}
				}
			}
			finally
			{
				if (startedBatch)
					spriteBatch.End();
			}
		}

		public static void DrawKnotDirect(NPC npc, SpriteBatch spriteBatch, Vector2 screenPos)
		{
			if (npc == null || !npc.active)
				return;

			NPC anchor = ResolveKnotAnchor(npc);
			if (anchor == null || !anchor.active)
				return;

			var knotData = anchor.GetGlobalNPC<CrimsonKnotGlobalNPC>();
			if (knotData == null || knotData.CrimsonKnotStacks <= 0)
				return;

			int stacks = knotData.CrimsonKnotStacks;

			string texturePath = stacks >= 6
				? "WeepForTheDeparted/Content/Projectiles/CrimsonKnotRed"
				: "WeepForTheDeparted/Content/Projectiles/CrimsonKnotPurple";

			Texture2D knotTex = ModContent.Request<Texture2D>(texturePath, AssetRequestMode.ImmediateLoad).Value;
			if (knotTex == null)
				return;

			float floatOffset = (float)Math.Sin((Main.GameUpdateCount + npc.whoAmI * 17) * 0.06f) * 4f;
			float halfHeight = Math.Min(npc.height * 0.5f, 90f);
			Vector2 knotWorldPos = npc.Center - new Vector2(0f, halfHeight + 36f + floatOffset);
			Vector2 drawPos = knotWorldPos - screenPos;

			bool isBoss = npc.boss || NPCID.Sets.ShouldBeCountedAsBoss[npc.type] || npc.realLife >= 0;
			if (isBoss)
			{
				drawPos.X = MathHelper.Clamp(drawPos.X, 40f, Main.screenWidth - 40f);
				drawPos.Y = MathHelper.Clamp(drawPos.Y, 48f, Main.screenHeight - 48f);
			}

			Vector2 origin = knotTex.Size() * 0.5f;

			float popScale = 1f;
			if (knotData.PopTimer > 0)
			{
				float popProgress = knotData.PopTimer / (float)MaxPopTimer;
				popScale += (float)Math.Sin(popProgress * MathHelper.Pi) * 0.35f;
			}
			float scale = (62f / knotTex.Width) * popScale;
			if (isBoss)
			{
				scale *= 1.2f;
			}

			var sbState = ChrysosRenderState.SpriteBatchSnapshot.Capture(spriteBatch);
			spriteBatch.End();

			Effect knotShader = ShaderLoader.CrimsonKnotShader;
			if (knotShader != null)
			{
				knotShader.Parameters["uTime"]?.SetValue(Main.GlobalTimeWrappedHourly);
				knotShader.Parameters["uTexSize"]?.SetValue(new Vector2(knotTex.Width, knotTex.Height));
				knotShader.Parameters["uEdgeSharpness"]?.SetValue(0.40f);
				knotShader.Parameters["uSheenIntensity"]?.SetValue(0.20f);

				spriteBatch.Begin(SpriteSortMode.Immediate, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, knotShader, sbState.TransformMatrix);
			}
			else
			{
				spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, DepthStencilState.None, RasterizerState.CullNone, null, sbState.TransformMatrix);
			}

			spriteBatch.Draw(knotTex, drawPos, null, Color.White, 0f, origin, scale, SpriteEffects.None, 0f);

			spriteBatch.End();
			sbState.Restore(spriteBatch);

			string stackStr = stacks.ToString();
			DynamicSpriteFont font = FontAssets.MouseText.Value;
			if (font != null)
			{
				Vector2 textSize = font.MeasureString(stackStr);
				Vector2 numOffset = new Vector2(25f, 22f);
				Vector2 textDrawPos = drawPos + numOffset - textSize * 0.5f;

				float progress = MathHelper.Clamp((stacks - 1f) / 8f, 0f, 1f);
				Color numberColor = Color.Lerp(new Color(200, 115, 255), new Color(255, 30, 45), progress);

				Utils.DrawBorderStringFourWay(spriteBatch, font, stackStr, textDrawPos.X, textDrawPos.Y, numberColor, Color.Black, Vector2.Zero, 1.0f);
			}
		}
	}
}
