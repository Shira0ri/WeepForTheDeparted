using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using WeepForTheDeparted.Common.Networking;
using WeepForTheDeparted.Common.Visuals;

namespace WeepForTheDeparted.Content.Projectiles
{
	public partial class NaughtHeldSwing : WeepProjectile
	{
		private const int SmearCapacity = 8;
		private const int SmearLifeFrames = 3;
		private const float SmearTrailSpanRad = 0.85f;
		private const float SmearStepRad = 0.025f;
		private const int SmearMaxCopies = 36;

		// Measured on NaughtBlade.png (180x180): grip beneath guard -> blade tip
		private static readonly Vector2 BladeHiltUV = new(0.28f, 0.77f);
		private static readonly Vector2 BladeTipUV = new(0.944f, 0.039f);

		private struct BladeSmear
		{
			public float RotTo;
			public float SweepRad;
			public float DepthTo;
			public float DepthFrom;
			public float Scale;
			public bool FlipVertically;
			public int Life;
			public float Strength;
		}

		private readonly BladeSmear[] smears = new BladeSmear[SmearCapacity];
		private int smearHead;
		private static Texture2D cachedBladeTex;

		internal bool NeedsFarBladeDraw => (bladeOpacity > 0.01f && 1f - NearWeight(bladeDepth) > 0.02f) || AnySmearAlive();

		private static Texture2D GetBladeTexture()
		{
			if (cachedBladeTex == null || cachedBladeTex.IsDisposed)
				cachedBladeTex = ModContent.Request<Texture2D>("WeepForTheDeparted/Content/Items/Weapons/NaughtBlade", AssetRequestMode.ImmediateLoad).Value;
			return cachedBladeTex;
		}

		private static float GetTexBladeLength(Texture2D tex)
		{
			Vector2 size = tex.Size();
			Vector2 hilt = new(size.X * BladeHiltUV.X, size.Y * BladeHiltUV.Y);
			Vector2 tip = new(size.X * BladeTipUV.X, size.Y * BladeTipUV.Y);
			return MathF.Max((tip - hilt).Length(), 1f);
		}

		private void DecaySmears()
		{
			for (int i = 0; i < smears.Length; i++)
			{
				if (smears[i].Life > 0)
					smears[i].Life--;
			}
		}

		private bool AnySmearAlive()
		{
			for (int i = 0; i < smears.Length; i++)
			{
				if (smears[i].Life > 0)
					return true;
			}
			return false;
		}

		private void PushSmearSample(float prevDepth)
		{
			if (Main.dedServ || bladeOpacity <= 0.05f)
				return;

			float delta = MathHelper.WrapAngle(bladeRotation - bladePrevRotation);
			float absDelta = MathF.Abs(delta);
			if (absDelta < 0.09f)
				return;

			float span = MathF.Min(absDelta, SmearTrailSpanRad);
			float tailT = 1f - span / absDelta;
			smears[smearHead] = new BladeSmear
			{
				RotTo = bladeRotation,
				SweepRad = MathF.Sign(delta) * span,
				DepthTo = bladeDepth,
				DepthFrom = MathHelper.Lerp(prevDepth, bladeDepth, tailT),
				Scale = bladeScale * DepthScale(bladeDepth),
				FlipVertically = bladeFlipVertically,
				Life = SmearLifeFrames,
				Strength = MathHelper.Clamp((absDelta - 0.06f) / 0.42f, 0f, 1f) * bladeOpacity
			};
			smearHead = (smearHead + 1) % SmearCapacity;
		}

		public override bool PreDraw(ref Color lightColor) => false;

		internal void DrawArcLayers(GraphicsDevice device, Effect fx, bool farPass)
		{
			for (int i = 0; i < ActiveSlashes.Count; i++)
			{
				ActiveSlash a = ActiveSlashes[i];
				float lt = ComboAge - a.BirthAge;
				if (lt < 0f || lt >= a.Def.Life)
					continue;
				if (farPass && a.Def.FarDim <= 0f)
					continue;

				float depthPass = farPass ? -1f : (a.Def.FarDim > 0f ? 1f : 0f);
				NaughtSlashArcRenderer.DrawTwoLayers(device, fx, in a.Def, CenterOf(a), lt, depthPass);
			}
		}

		internal void DrawBladeLayer(SpriteBatch sb, bool nearSide)
		{
			Texture2D tex = GetBladeTexture();
			if (tex == null)
				return;

			DrawSmears(sb, tex, nearSide);

			if (bladeOpacity <= 0.01f)
				return;

			float sideW = nearSide ? NearWeight(bladeDepth) : 1f - NearWeight(bladeDepth);
			if (sideW <= 0.02f)
				return;

			Color lightColor = Lighting.GetColor((int)(Owner.Center.X / 16f), (int)(Owner.Center.Y / 16f));
			float drawScale = bladeScale * DepthScale(bladeDepth) * (1f + bladeScalePulse);
			float speedAlpha = bladeLanding ? 1f : 1f - 0.50f * bladeSpeedFade;

			if (nearSide)
			{
				Color shadow = new Color(18, 4, 24, 190) * (bladeOpacity * sideW * speedAlpha * 0.62f);
				DrawBladeSprite(sb, tex, bladeRotation, drawScale * 1.02f, shadow, bladeFlipVertically, new Vector2(bladeFacing, 1f));

				Color body = Color.Lerp(lightColor, Color.White, 0.24f) * (bladeOpacity * sideW * speedAlpha);
				DrawBladeSprite(sb, tex, bladeRotation, drawScale, body, bladeFlipVertically);

				if (IsFinisher && bladeInBurst)
				{
					Color glow = new Color(210, 60, 255, 0) * (0.45f * sideW);
					DrawBladeSprite(sb, tex, bladeRotation, drawScale * 1.04f, glow, bladeFlipVertically);
				}
			}
			else
			{
				float alpha = bladeOpacity * sideW * DepthDim(bladeDepth) * speedAlpha;
				Color body = Color.Lerp(lightColor, Color.White, 0.12f) * alpha;
				DrawBladeSprite(sb, tex, bladeRotation, drawScale, body, bladeFlipVertically);
			}
		}

		private void DrawSmears(SpriteBatch sb, Texture2D tex, bool nearSide)
		{
			for (int i = 0; i < SmearCapacity; i++)
			{
				BladeSmear s = smears[(smearHead + i) % SmearCapacity];
				if (s.Life <= 0)
					continue;

				float ageT = 1f - s.Life / (float)SmearLifeFrames;
				float ageFade = 1f - ageT;
				float span = MathF.Abs(s.SweepRad);
				int copies = Math.Clamp((int)MathF.Ceiling(span / SmearStepRad), 2, SmearMaxCopies);
				float tailCut = ageT * 0.65f;
				Color tint = Color.Lerp(new Color(195, 50, 255, 0), new Color(240, 35, 110, 0), ageT);

				for (int k = 0; k < copies; k++)
				{
					float t = k / (float)(copies - 1);
					if (t < tailCut)
						continue;

					float depth = MathHelper.Lerp(s.DepthFrom, s.DepthTo, t);
					float sideW = nearSide ? NearWeight(depth) : 1f - NearWeight(depth);
					float headW = MathHelper.Lerp(0.22f, 1f, (t - tailCut) / MathF.Max(1f - tailCut, 0.01f));
					float alpha = 0.16f * s.Strength * ageFade * headW * sideW;
					if (alpha <= 0.004f)
						continue;

					Color c = tint * alpha;
					if (!nearSide)
						c *= DepthDim(depth);

					float rot = s.RotTo - s.SweepRad * (1f - t);
					DrawBladeSprite(sb, tex, rot, s.Scale, c, s.FlipVertically);
				}
			}
		}

		private void DrawBladeSprite(SpriteBatch sb, Texture2D tex, float rotation, float scale,
			Color color, bool flipVertically, Vector2 posOffset = default)
		{
			Vector2 size = tex.Size();
			Vector2 origin = new(size.X * BladeHiltUV.X, size.Y * BladeHiltUV.Y);
			Vector2 tip = new(size.X * BladeTipUV.X, size.Y * BladeTipUV.Y);
			SpriteEffects effect = SpriteEffects.None;
			if (flipVertically)
			{
				effect = SpriteEffects.FlipVertically;
				origin.Y = size.Y - origin.Y;
				tip.Y = size.Y - tip.Y;
			}
			float textureAxis = (tip - origin).ToRotation();
			sb.Draw(tex, bladeHandWorld + posOffset - Main.screenPosition, null, color,
				rotation - textureAxis, origin, scale, effect, 0f);
		}
	}
}
