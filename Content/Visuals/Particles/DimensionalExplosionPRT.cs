using System;
using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;

namespace WeepForTheDeparted.Content.Visuals.Particles
{
	public class DimensionalExplosionPRT : ChrysosParticle, IWeepSpawnSync
	{
		private Color tintColor = Color.White;
		private float rotSpeed;

		public DimensionalExplosionPRT Configure(int lifetime, Color tint)
		{
			Lifetime = lifetime;
			tintColor = tint;
			return this;
		}

		public override void Reset()
		{
			base.Reset();
			tintColor = Color.White;
			rotSpeed = 0f;
		}

		public override void OnSpawn()
		{
			Blend = ChrysosParticleBlend.Additive;
			Layer = ChrysosParticleLayer.Foreground;
			Lifetime = 28;
			rotSpeed = Main.rand.NextFloat(-0.04f, 0.04f);
			tintColor = Color.White;
		}

		void IWeepSpawnSync.SyncSpawnParams()
		{
			tintColor = Color == default ? Color.White : Color;
		}

		public override void Update()
		{
			Velocity *= 0.88f;
			Rotation += rotSpeed;
			base.Update();
		}

		public override void Draw(SpriteBatch sb)
		{
			Texture2D tex = WeepParticleAssetCache.DimensionalExplosion;
			if (tex == null)
				return;

			float progress = ChrysosEasing.QuadOut(Progress);
			float fade = 1f - progress;
			Vector2 drawPos = Position - Main.screenPosition;
			Vector2 origin = tex.Size() * 0.5f;

			// Expanding shockwave scaling
			float curScale = Scale * MathHelper.Lerp(0.4f, 1.35f, progress);

			// Outer blooming veil
			Color veilColor = (tintColor == Color.White ? new Color(255, 45, 80) : tintColor) * (fade * fade);
			sb.Draw(tex, drawPos, null, veilColor * 0.75f, Rotation, origin, curScale * 1.15f, SpriteEffects.None, 0f);

			// Intense white-hot core flash
			Color coreColor = Color.White * (float)Math.Pow(fade, 1.8f);
			sb.Draw(tex, drawPos, null, coreColor, Rotation, origin, curScale, SpriteEffects.None, 0f);
		}
	}
}
