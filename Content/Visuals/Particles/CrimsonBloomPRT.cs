using ChrysosLib;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Content.Shaders;

namespace WeepForTheDeparted.Content.Visuals.Particles
{
	public class CrimsonBloomPRT : ChrysosParticle, IWeepSpawnSync
	{
		private Color bloomColor = new Color(255, 30, 50);

		public CrimsonBloomPRT Configure(int lifetime, Color color)
		{
			Lifetime = lifetime;
			bloomColor = color;
			return this;
		}

		public override void Reset()
		{
			base.Reset();
			bloomColor = new Color(255, 30, 50);
		}

		public override void OnSpawn()
		{
			Blend = ChrysosParticleBlend.AlphaBlend;
			Layer = ChrysosParticleLayer.Foreground;
			Lifetime = 36;
			bloomColor = new Color(255, 30, 50);
		}

		void IWeepSpawnSync.SyncSpawnParams()
		{
			if (Color != default && Color != Color.White)
				bloomColor = Color;
		}

		public override void Update()
		{
			Velocity *= 0.90f;
			base.Update();
		}

		public override void Draw(SpriteBatch sb)
		{
			Texture2D tex = WeepParticleAssetCache.CrimsonFlowerBloom;
			if (tex == null)
				return;

			float t = Progress;
			float progress = ChrysosEasing.QuadOut(t);
			float curScale = Scale * MathHelper.Lerp(0.35f, 1.25f, progress);
			Vector2 origin = tex.Size() * 0.5f;
			Vector2 drawPos = Position - Main.screenPosition;
			float alpha = 1f - MathHelper.Clamp((t - 0.45f) / 0.55f, 0f, 1f);

			Effect shader = ShaderLoader.FlowerBloomShader;
			if (shader != null)
			{
				var snap = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
				sb.End();
				shader.Parameters["uTime"]?.SetValue((float)Main.timeForVisualEffects * 0.05f);
				shader.Parameters["uProgress"]?.SetValue(t);
				shader.Parameters["uBloomColor"]?.SetValue(new Vector3(bloomColor.R / 255f, bloomColor.G / 255f, bloomColor.B / 255f));
				sb.Begin(
					SpriteSortMode.Immediate,
					snap.BlendState,
					SamplerState.LinearClamp,
					DepthStencilState.None,
					RasterizerState.CullNone,
					shader,
					snap.TransformMatrix);
				sb.Draw(tex, drawPos, null, Color.White * alpha, Rotation + progress * 0.25f, origin, curScale, SpriteEffects.None, 0f);
				sb.End();
				snap.Restore(sb);
				return;
			}

			sb.Draw(tex, drawPos, null, bloomColor * alpha, Rotation + progress * 0.25f, origin, curScale, SpriteEffects.None, 0f);
		}
	}
}
