using System.IO;
using System;
using ChrysosLib.Rendering;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using WeepForTheDeparted.Common.Networking;
using Terraria.ModLoader;
using WeepForTheDeparted.Content.Visuals.Particles;

namespace WeepForTheDeparted.Content.Projectiles
{
	public class NaughtDashTrail : WeepProjectile
	{
		public const int TrailLifetime = 22;

		public override string Texture => "ChrysosLib/Assets/Textures/NoiseSoft01";

		private Vector2 startPos;
		private Vector2 endPos;
		private bool initialized = false;

		public override void SetDefaults()
		{
			Projectile.width = 2;
			Projectile.height = 2;
			Projectile.friendly = false;
			Projectile.hostile = false;
			Projectile.tileCollide = false;
			Projectile.ignoreWater = true;
			Projectile.penetrate = -1;
			Projectile.timeLeft = TrailLifetime;
		}

		public void InitTrail(Vector2 start, Vector2 end)
		{
			startPos = start;
			endPos = end;
			Projectile.Center = (start + end) * 0.5f;
			initialized = true;
		}

		internal override void WriteState(BinaryWriter writer)
		{
			writer.WriteVector(startPos);
			writer.WriteVector(endPos);
		}

		internal override void ReadState(BinaryReader reader, bool accepted)
		{
			Vector2 start = reader.ReadFiniteVector(), end = reader.ReadFiniteVector();
			if (accepted)
				InitTrail(start, end);
		}

		public override void AI()
		{
			// Ambient spatial particles along the ribbon
			if (!Main.dedServ && Main.rand.NextBool(2) && initialized)
			{
				float f = Main.rand.NextFloat();
				Vector2 p = Vector2.Lerp(startPos, endPos, f) + Main.rand.NextVector2Circular(8f, 8f);
				Vector2 vel = -Vector2.UnitY * Main.rand.NextFloat(0.5f, 1.5f) + Main.rand.NextVector2Circular(1f, 1f);
				Color col = Main.rand.NextBool() ? new Color(185, 45, 255) : new Color(255, 30, 60);
				WeepParticles.Spawn<VoidSparkPRT>(p, vel, col, 0.75f);
			}
		}

		private static readonly ChrysosTrailPalette VioletTrailPalette = new(
			Hot: new Color(255, 242, 255),
			Bright: new Color(217, 51, 255),
			Deep: new Color(107, 5, 166),
			Dark: new Color(20, 3, 36),
			Burn: new Color(255, 112, 51),
			Glint: new Color(255, 242, 255));

		public override bool PreDraw(ref Color lightColor)
		{
			if (!initialized)
				return false;

			Vector2 diff = endPos - startPos;
			if (diff.LengthSquared() < 64f)
				return false;

			float progress = 1f - (Projectile.timeLeft / (float)TrailLifetime);
			float opacity = MathHelper.Clamp(Projectile.timeLeft / (float)TrailLifetime, 0f, 1f);

			SpriteBatch sb = Main.spriteBatch;
			var state = ChrysosRenderState.SpriteBatchSnapshot.Capture(sb);
			sb.End();

			Span<Vector2> spine = stackalloc Vector2[2];
			spine[0] = startPos;
			spine[1] = endPos;

			ChrysosFlowParams flowParams = new()
			{
				HalfWidth = 32f,
				SmoothSubdivisions = 1,
				Opacity = opacity * 0.95f,
				Retract = MathHelper.Clamp(progress * 1.25f, 0f, 1f),
				NoiseTileLength = 260f,
				Seed = Projectile.identity % 10,
				FlowMul = 1.5f,
				TearAmp = 0.45f,
				HeadBoost = 1.0f,
				Flash = MathHelper.Clamp(1f - progress * 3f, 0f, 1f),
				Glint = 0f,
				Palette = VioletTrailPalette,
				NoiseTexture = ChrysosShaderLoader.NoiseSoft01?.Value
			};

			ChrysosTrailRenderer.DrawFlow(spine, in flowParams);

			state.Restore(sb);
			return false;
		}
	}
}
