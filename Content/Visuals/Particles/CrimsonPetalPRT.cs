using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Content.Visuals.Particles
{
	public class CrimsonPetalPRT : ChrysosParticle, IWeepSpawnSync
	{
		private float flipPhase;
		private float flipRate;
		private float spin;
		private float driftDir;
		private float fallSpeed;
		private Color initialColor;

		public CrimsonPetalPRT Configure(int lifetime, Color color, float fall = 0.55f)
		{
			Lifetime = lifetime;
			initialColor = color;
			Color = color;
			fallSpeed = fall;
			return this;
		}

		public override void Reset()
		{
			base.Reset();
			flipPhase = 0f;
			flipRate = 0f;
			spin = 0f;
			driftDir = 0f;
			fallSpeed = 0.55f;
			initialColor = default;
		}

		public override void OnSpawn()
		{
			Blend = ChrysosParticleBlend.AlphaBlend;
			Layer = ChrysosParticleLayer.Foreground;
			Lifetime = Main.rand.Next(90, 160);

			flipPhase = Main.rand.NextFloat(MathHelper.TwoPi);
			flipRate = Main.rand.NextFloat(0.08f, 0.16f);
			spin = Main.rand.NextFloat(0.02f, 0.06f) * (Main.rand.NextBool() ? 1f : -1f);
			driftDir = Main.rand.NextBool() ? 1f : -1f;
			fallSpeed = Main.rand.NextFloat(0.4f, 0.8f);
			initialColor = default;
		}

		void IWeepSpawnSync.SyncSpawnParams()
		{
			initialColor = Color == default ? new Color(245, 30, 55, 230) : Color;
			Color = initialColor;
		}

		public override void Update()
		{
			flipPhase += flipRate;

			// Air resistance damping initial burst, horizontal breeze drifting
			Velocity *= 0.94f;
			Velocity.X += driftDir * 0.045f + (float)Math.Sin(flipPhase * 0.7f) * 0.035f;
			Velocity.Y = Math.Min(Velocity.Y + 0.015f, fallSpeed);
			Rotation += spin;
			base.Update();

			float fade = MathHelper.Clamp((Progress - 0.65f) / 0.35f, 0f, 1f);
			Color baseCol = initialColor == default ? new Color(245, 30, 55, 230) : initialColor;
			Color = Color.Lerp(baseCol, Color.Transparent, ChrysosEasing.QuadIn(fade));
		}

		public override void EmitLight() { }

		public override void Draw(SpriteBatch sb)
		{
			Texture2D tex = WeepParticleAssetCache.DriftingPetal;
			if (tex == null)
				return;

			Vector2 origin = tex.Size() * 0.5f;
			Vector2 pos = Position - Main.screenPosition;

			float flip = Math.Abs((float)Math.Cos(flipPhase));
			float speedStretch = 1f + MathHelper.Clamp(Velocity.Length() / 6f, 0f, 0.45f);
			Vector2 drawScale = new Vector2(0.40f * flip, 0.52f * speedStretch) * Scale;

			sb.Draw(tex, pos, null, Color, Rotation, origin, drawScale, SpriteEffects.None, 0f);

			// Glistening translucent highlight when petal faces camera
			float facing = MathHelper.Clamp(flip * 1.3f - 0.3f, 0f, 1f);
			if (facing > 0.05f)
			{
				Color highlight = new Color(255, 220, 230) * (Color.A / 255f * facing * 0.55f);
				sb.Draw(tex, pos, null, highlight, Rotation, origin, drawScale * new Vector2(0.6f, 0.75f), SpriteEffects.None, 0f);
			}
		}
	}
}
